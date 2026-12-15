using Microsoft.Extensions.Configuration;
using Npgsql;
using OazaBot.Features.Newsletter;
using Xunit;

[Collection("PostgreSQL schema")]
public sealed class PostgresNewsletterTests
{
    [Fact]
    [Trait("Category", "PostgreSQL")]
    public async Task InviteConsentQueueReservationPauseAndDeletionAreDurable()
    {
        string connection = TestEnvironment.RequirePostgres();
        string schema = "newsletter_test_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(connection);
        await admin.OpenAsync();
        await using var create = new NpgsqlCommand($"CREATE SCHEMA {schema}", admin);
        await create.ExecuteNonQueryAsync();
        try
        {
            var isolated = new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema };
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:OazaBot"] = isolated.ConnectionString,
                ["Newsletter:Enabled"] = "true",
                ["Newsletter:PrivacyAcceptanceVerified"] = "true",
                ["Newsletter:DiscordClientId"] = "123",
                ["Newsletter:DiscordClientSecret"] = "synthetic",
                ["Newsletter:PublicBaseUrl"] = "https://bot.example.test",
                ["Newsletter:ApiKey"] = new string('a', 48)
            }).Build();
            var options = new NewsletterOptions(config);
            var store = new NewsletterStore(options);
            string code = await store.InviteAsync(100, default);
            Assert.True(await store.IsInviteAvailableAsync(code, default));
            Assert.False(await store.RedeemAsync(code, 101, default));
            Assert.True(await store.RedeemAsync(code, 100, default));
            Assert.False(await store.RedeemAsync(code, 100, default));
            Assert.True(await store.IsSubscribedAsync(100, default));
            Assert.True(await store.AddWithConsentAsync(101, default));

            var issue = new NewsletterIssue(Guid.NewGuid(), 1, "1-test", "General");
            Assert.True(await store.QueueAsync(issue, default));
            Assert.False(await store.QueueAsync(issue, default));
            var first = await store.ReserveAsync(default);
            Assert.NotNull(first);
            Assert.Equal("100", first.UserId);
            var restarted = new NewsletterStore(options);
            var second = await restarted.ReserveAsync(default);
            Assert.NotNull(second);
            Assert.Equal("101", second.UserId);
            Assert.Null(await restarted.ReserveAsync(default));
            await restarted.CompleteAsync(second, "unavailable", default);
            Assert.False(await restarted.IsSubscribedAsync(101, default));

            var nextIssue = new NewsletterIssue(Guid.NewGuid(), 2, "2-test", "General");
            Assert.True(await restarted.QueueAsync(nextIssue, default));
            var next = await restarted.ReserveAsync(default);
            Assert.NotNull(next);
            Assert.Equal("100", next.UserId);
            Assert.Null(await restarted.ReserveAsync(default));
            await restarted.RemoveAsync(100, default);
            Assert.False(await restarted.IsSubscribedAsync(100, default));
            Assert.Equal("101", Assert.Single(await restarted.SubscribersAsync(default)).UserId);
            Assert.True(await restarted.AddWithConsentAsync(101, default));
            Assert.True(await restarted.IsSubscribedAsync(101, default));
        }
        finally
        {
            await using var drop = new NpgsqlCommand($"DROP SCHEMA {schema} CASCADE", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }
}
