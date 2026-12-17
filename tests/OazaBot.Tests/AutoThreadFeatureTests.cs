using Discord;
using OazaBot.Features.AutoThreads;
using Xunit;

public sealed class AutoThreadFeatureTests
{
    [Fact]
    public void OnlyDefaultAndReplyMessagesAreSupported()
    {
        var supported = Enum.GetValues<MessageType>()
            .Where(type => AutoThreadFeature.IsSupportedUserMessage(MessageSource.User, false, type))
            .ToArray();

        Assert.Equal(new[] { MessageType.Default, MessageType.Reply }, supported);
    }

    [Theory]
    [InlineData(MessageSource.Bot, false)]
    [InlineData(MessageSource.Webhook, false)]
    [InlineData(MessageSource.System, false)]
    [InlineData(MessageSource.User, true)]
    public void DefaultAndReplyMessagesFromExcludedAuthorsAreIgnored(MessageSource source, bool isBot)
    {
        Assert.False(AutoThreadFeature.IsSupportedUserMessage(source, isBot, MessageType.Default));
        Assert.False(AutoThreadFeature.IsSupportedUserMessage(source, isBot, MessageType.Reply));
    }
}
