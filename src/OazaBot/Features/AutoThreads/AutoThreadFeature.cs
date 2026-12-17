using Discord;
using Discord.Net;
using Discord.WebSocket;
using OazaBot.Infrastructure;
namespace OazaBot.Features.AutoThreads;

public sealed class AutoThreadFeature(ChannelStore store, CommunityStore community, BotSettings settings, ILogger<AutoThreadFeature> logger)
{
    public bool ShouldHandle(SocketMessage message) =>
        message is SocketUserMessage &&
        IsSupportedUserMessage(message.Source, message.Author.IsBot, message.Type) &&
        message.Channel is SocketTextChannel channel && channel.GetType() == typeof(SocketTextChannel) &&
        channel.Guild.Id == settings.GuildId && store.Contains(channel.Id);

    internal static bool IsSupportedUserMessage(MessageSource source, bool isBot, MessageType type) =>
        source == MessageSource.User && !isBot && type is (MessageType.Default or MessageType.Reply);

    public async Task HandleAsync(SocketMessage message)
    {
        if (!ShouldHandle(message) || message.Channel is not SocketTextChannel channel)
            return;
        try
        {
            if (channel.Guild.GetThreadChannel(message.Id) is not null)
                return;
            var config = community.Read(d => d.Threads.GetValueOrDefault(channel.Id) ?? new ThreadSettings());
            var name = CommunityRules.ThreadName(config.Template, message.Author.Username, channel.Name);
            var thread = await channel.CreateThreadAsync(name,
                ThreadType.PublicThread, (ThreadArchiveDuration)config.ArchiveMinutes, message);
            if (!string.IsNullOrWhiteSpace(config.Welcome))
                await thread.SendMessageAsync(CommunityRules.Render(config.Welcome, message.Author.Username, channel.Name),
                    allowedMentions: AllowedMentions.None);
            logger.LogInformation("Created thread for message {MessageId}", message.Id);
        }
        catch (HttpException ex) when ((int?)ex.DiscordCode == 160004)
        {
            logger.LogDebug("Thread already exists for {MessageId}", message.Id);
        }
    }
    public static string ThreadName(string username) => $"Dyskusja – {username}";
}
