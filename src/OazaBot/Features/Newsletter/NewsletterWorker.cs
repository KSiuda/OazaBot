using Discord;
using Discord.Net;
using Discord.WebSocket;

namespace OazaBot.Features.Newsletter;

public sealed class NewsletterWorker(NewsletterOptions options, NewsletterStore store,
    DiscordSocketClient client, ILogger<NewsletterWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!options.CanSend || client.ConnectionState != ConnectionState.Connected)
                continue;
            try
            {
                var delivery = await store.ReserveAsync(stoppingToken);
                if (delivery is not null)
                    await DeliverAsync(delivery, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception)
            {
                // Do not log recipient IDs, links, or raw provider errors.
                logger.LogWarning("Newsletter worker could not complete its current operation.");
            }
        }
    }

    private async Task DeliverAsync(NewsletterDelivery delivery, CancellationToken ct)
    {
        if (!ulong.TryParse(delivery.UserId, out var userId) || !options.CanSend ||
            !await store.IsSubscribedAsync(userId, ct))
            return;

        string outcome = "uncertain";
        try
        {
            var request = new RequestOptions { CancelToken = ct };
            var user = await client.Rest.GetUserAsync(userId, request);
            if (user is null)
                outcome = "unavailable";
            else
            {
                var issue = new NewsletterIssue(delivery.IssueId, delivery.Number, delivery.Slug, "General");
                if (!issue.IsValid)
                    return;
                // Recheck immediately before the external call. A DM already in flight
                // cannot be recalled if the reader opts out at exactly that moment.
                if (!options.CanSend || !await store.IsSubscribedAsync(userId, ct))
                    return;
                var buttons = new ComponentBuilder()
                    .WithButton("Przeczytaj wydanie", style: ButtonStyle.Link, url: issue.Url)
                    .WithButton("Wypisz się / dane", style: ButtonStyle.Link, url: options.PublicBaseUrl + "/newsletter/preferences");
                await user.SendMessageAsync(issue.Message, allowedMentions: AllowedMentions.None,
                    components: buttons.Build(), options: request);
                outcome = "sent";
            }
        }
        catch (HttpException ex) when (ex.HttpCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound)
        {
            outcome = "unavailable";
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            // Discord does not provide an atomic transaction with PostgreSQL.
            // Never automatically replay an ambiguous external write.
        }
        await store.CompleteAsync(delivery, outcome, ct);
    }
}
