using System.Globalization;
using Npgsql;

namespace OazaBot.Features.Newsletter;

public sealed record NewsletterSubscriber(string UserId, DateTime ConsentAt, string Source, bool Paused);
public sealed record NewsletterHistory(int Number, string Slug, int Pending, int Sent, int Uncertain);
public sealed record NewsletterDelivery(Guid IssueId, string UserId, int Number, string Slug);

/// <summary>Installation-private data, separate from guild membership and guild exports.
/// One bot process. Reserving a delivery before calling Discord prevents automatic duplicate sends.</summary>
public sealed class NewsletterStore(NewsletterOptions options)
{
    private readonly SemaphoreSlim schemaGate = new(1, 1);
    private volatile bool initialized;
    private const int SubscriberLimit = 100;

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken ct)
    {
        if (!options.Configured)
            throw new InvalidOperationException("Newsletter storage is not configured.");
        var db = new NpgsqlConnection(options.Connection);
        try
        {
            await db.OpenAsync(ct);
            if (!initialized)
            {
                await schemaGate.WaitAsync(ct);
                try
                {
                    if (!initialized)
                    {
                        await using var schema = new NpgsqlCommand("""
                            CREATE TABLE IF NOT EXISTS oazabot_newsletter_subscribers_v1 (
                                user_id text PRIMARY KEY, consent_at timestamptz NOT NULL,
                                consent_source text NOT NULL, paused boolean NOT NULL DEFAULT false
                            );
                            CREATE TABLE IF NOT EXISTS oazabot_newsletter_invites_v1 (
                                code_hash text PRIMARY KEY, target_id text,
                                expires_at timestamptz NOT NULL
                            );
                            CREATE TABLE IF NOT EXISTS oazabot_newsletter_issues_v1 (
                                id uuid PRIMARY KEY, number integer NOT NULL,
                                slug text NOT NULL, queued_at timestamptz NOT NULL
                            );
                            CREATE TABLE IF NOT EXISTS oazabot_newsletter_deliveries_v1 (
                                issue_id uuid NOT NULL REFERENCES oazabot_newsletter_issues_v1(id),
                                user_id text NOT NULL REFERENCES oazabot_newsletter_subscribers_v1(user_id) ON DELETE CASCADE,
                                state text NOT NULL CHECK (state IN ('pending','reserved','sent','uncertain','unavailable')),
                                updated_at timestamptz NOT NULL,
                                PRIMARY KEY(issue_id,user_id)
                            );
                            """, db);
                        await schema.ExecuteNonQueryAsync(ct);
                        initialized = true;
                    }
                }
                finally { schemaGate.Release(); }
            }
            return db;
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    private static NpgsqlCommand Command(NpgsqlConnection db, NpgsqlTransaction? tx, string sql,
        params (string Name, object Value)[] parameters)
    {
        var cmd = new NpgsqlCommand(sql, db, tx);
        foreach (var (name, value) in parameters)
            cmd.Parameters.AddWithValue(name, value);
        return cmd;
    }

    private static string Key(ulong id) => id.ToString(CultureInfo.InvariantCulture);

    public async Task<string> InviteAsync(ulong? target, CancellationToken ct)
    {
        if (!options.CanEnroll)
            throw new InvalidOperationException("Newsletter disabled.");
        string code = NewsletterCodes.Create();
        await using var db = await OpenAsync(ct);
        await using var cmd = Command(db, null, """
            DELETE FROM oazabot_newsletter_invites_v1 WHERE expires_at <= now();
            INSERT INTO oazabot_newsletter_invites_v1(code_hash,target_id,expires_at)
            VALUES (@hash,NULLIF(@target,''),now()+interval '7 days');
            """, ("hash", NewsletterCodes.Hash(code)), ("target", target.HasValue ? Key(target.Value) : ""));
        await cmd.ExecuteNonQueryAsync(ct);
        return code;
    }

    public async Task<bool> IsInviteAvailableAsync(string code, CancellationToken ct)
    {
        if (!options.CanEnroll || !NewsletterCodes.IsValid(code))
            return false;
        await using var db = await OpenAsync(ct);
        await using var cmd = Command(db, null, """
            SELECT EXISTS (SELECT 1 FROM oazabot_newsletter_invites_v1
            WHERE code_hash=@hash AND expires_at>now())
            """, ("hash", NewsletterCodes.Hash(code)));
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    public async Task<bool> RedeemAsync(string code, ulong user, CancellationToken ct)
    {
        if (!options.CanEnroll || user == 0 || !NewsletterCodes.IsValid(code))
            return false;
        await using var db = await OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await using var consume = Command(db, tx, """
            DELETE FROM oazabot_newsletter_invites_v1 WHERE code_hash=@hash AND expires_at>now()
            AND (target_id IS NULL OR target_id=@user) RETURNING code_hash
            """, ("hash", NewsletterCodes.Hash(code)), ("user", Key(user)));
        if (await consume.ExecuteScalarAsync(ct) is null)
            return false;
        if (!await AddAsync(db, tx, user, "reader-confirmed", ct))
            return false;
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> AddWithConsentAsync(ulong user, CancellationToken ct)
    {
        if (!options.CanEnroll || user == 0)
            return false;
        await using var db = await OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await AddAsync(db, tx, user, "operator-confirmed", ct))
            return false;
        await tx.CommitAsync(ct);
        return true;
    }

    private static async Task<bool> AddAsync(NpgsqlConnection db, NpgsqlTransaction tx, ulong user,
        string source, CancellationToken ct)
    {
        await using var cmd = Command(db, tx, """
            INSERT INTO oazabot_newsletter_subscribers_v1(user_id,consent_at,consent_source)
            SELECT @user,now(),@source
            WHERE (SELECT count(*) FROM oazabot_newsletter_subscribers_v1)<@limit
               OR EXISTS(SELECT 1 FROM oazabot_newsletter_subscribers_v1 WHERE user_id=@user)
            ON CONFLICT (user_id) DO UPDATE SET consent_at=excluded.consent_at,
                consent_source=excluded.consent_source, paused=false
            """, ("user", Key(user)), ("source", source), ("limit", SubscriberLimit));
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task RemoveAsync(ulong user, CancellationToken ct)
    {
        await using var db = await OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var cmd = Command(db, tx, """
            DELETE FROM oazabot_newsletter_invites_v1 WHERE target_id=@user;
            DELETE FROM oazabot_newsletter_subscribers_v1 WHERE user_id=@user;
            """, ("user", Key(user)));
        await cmd.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<bool> IsSubscribedAsync(ulong user, CancellationToken ct)
    {
        await using var db = await OpenAsync(ct);
        await using var cmd = Command(db, null, """
            SELECT EXISTS(SELECT 1 FROM oazabot_newsletter_subscribers_v1 WHERE user_id=@user AND NOT paused)
            """, ("user", Key(user)));
        return await cmd.ExecuteScalarAsync(ct) is true;
    }

    // Only the first accepted request snapshots recipients. A retry or later edit cannot fan out again.
    public async Task<bool> QueueAsync(NewsletterIssue issue, CancellationToken ct)
    {
        if (!options.CanSend || !issue.IsValid)
            throw new ArgumentException("Newsletter not eligible.");
        await using var db = await OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var insert = Command(db, tx, """
            INSERT INTO oazabot_newsletter_issues_v1(id,number,slug,queued_at)
            VALUES (@id,@number,@slug,now()) ON CONFLICT (id) DO NOTHING
            """, ("id", issue.Id), ("number", issue.Number), ("slug", issue.Slug));
        if (await insert.ExecuteNonQueryAsync(ct) == 0)
            return false;
        await using var queue = Command(db, tx, """
            INSERT INTO oazabot_newsletter_deliveries_v1(issue_id,user_id,state,updated_at)
            SELECT @id,user_id,'pending',now() FROM oazabot_newsletter_subscribers_v1 WHERE NOT paused
            """, ("id", issue.Id));
        await queue.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<NewsletterDelivery?> ReserveAsync(CancellationToken ct)
    {
        if (!options.CanSend)
            return null;
        await using var db = await OpenAsync(ct);
        await using var cmd = Command(db, null, """
            WITH next AS (
                SELECT d.issue_id,d.user_id FROM oazabot_newsletter_deliveries_v1 d
                JOIN oazabot_newsletter_issues_v1 i ON i.id=d.issue_id
                JOIN oazabot_newsletter_subscribers_v1 s ON s.user_id=d.user_id
                WHERE d.state='pending' AND NOT s.paused ORDER BY i.queued_at,d.user_id
                LIMIT 1 FOR UPDATE OF d SKIP LOCKED
            )
            UPDATE oazabot_newsletter_deliveries_v1 d SET state='reserved',updated_at=now()
            FROM next,oazabot_newsletter_issues_v1 i
            WHERE d.issue_id=next.issue_id AND d.user_id=next.user_id AND i.id=d.issue_id
            RETURNING d.issue_id,d.user_id,i.number,i.slug
            """);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetString(3)) : null;
    }

    public async Task CompleteAsync(NewsletterDelivery delivery, string state, CancellationToken ct)
    {
        if (state is not ("sent" or "uncertain" or "unavailable"))
            throw new ArgumentException("Invalid outcome.");
        await using var db = await OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var cmd = Command(db, tx, """
            UPDATE oazabot_newsletter_deliveries_v1 SET state=@state,updated_at=now()
            WHERE issue_id=@id AND user_id=@user AND state='reserved'
            """, ("state", state), ("id", delivery.IssueId), ("user", delivery.UserId));
        await cmd.ExecuteNonQueryAsync(ct);
        if (state == "unavailable")
        {
            // A blocked/unavailable DM is not permission to try again next issue.
            await using var pause = Command(db, tx, """
                UPDATE oazabot_newsletter_subscribers_v1 SET paused=true WHERE user_id=@user;
                UPDATE oazabot_newsletter_deliveries_v1 SET state='unavailable',updated_at=now()
                WHERE user_id=@user AND state='pending';
                """, ("user", delivery.UserId));
            await pause.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task<NewsletterSubscriber[]> SubscribersAsync(CancellationToken ct)
    {
        await using var db = await OpenAsync(ct);
        await using var cmd = Command(db, null, """
            SELECT user_id,consent_at,consent_source,paused FROM oazabot_newsletter_subscribers_v1 ORDER BY consent_at
            """);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<NewsletterSubscriber>();
        while (await r.ReadAsync(ct))
            rows.Add(new(r.GetString(0), r.GetDateTime(1), r.GetString(2), r.GetBoolean(3)));
        return rows.ToArray();
    }

    public async Task<NewsletterHistory[]> HistoryAsync(CancellationToken ct)
    {
        await using var db = await OpenAsync(ct);
        await using var cmd = Command(db, null, """
            SELECT i.number,i.slug,count(*) FILTER(WHERE d.state='pending')::int,
                count(*) FILTER(WHERE d.state='sent')::int,
                count(*) FILTER(WHERE d.state IN ('reserved','uncertain','unavailable'))::int
            FROM oazabot_newsletter_issues_v1 i
            LEFT JOIN oazabot_newsletter_deliveries_v1 d ON d.issue_id=i.id
            GROUP BY i.id,i.number,i.slug,i.queued_at ORDER BY i.queued_at DESC LIMIT 50
            """);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<NewsletterHistory>();
        while (await r.ReadAsync(ct))
            rows.Add(new(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4)));
        return rows.ToArray();
    }
}
