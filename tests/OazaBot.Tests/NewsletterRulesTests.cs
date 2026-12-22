using Microsoft.Extensions.Configuration;
using OazaBot.Features.Newsletter;
using Xunit;

namespace OazaBot.Tests;

public sealed class NewsletterRulesTests
{
    [Fact]
    public void InviteCodesAreOpaqueAndStoredByHash()
    {
        string first = NewsletterCodes.Create();
        string second = NewsletterCodes.Create();
        Assert.True(NewsletterCodes.IsValid(first));
        Assert.NotEqual(first, second);
        Assert.NotEqual(first, NewsletterCodes.Hash(first));
        Assert.Equal(NewsletterCodes.Hash(first), NewsletterCodes.Hash(first.ToUpperInvariant()));
        Assert.False(NewsletterCodes.IsValid("fake"));
    }

    [Theory]
    [InlineData("1-tytul", "General", true)]
    [InlineData("../private", "General", false)]
    [InlineData("https://example.com", "General", false)]
    [InlineData("1-tytul", "Children", false)]
    [InlineData("1-tytul", "Adults", false)]
    public void OnlyGeneralIssuesWithCanonicalSlugsAreAccepted(string slug, string audience, bool expected)
    {
        var issue = new NewsletterIssue(Guid.NewGuid(), 1, slug, audience);
        Assert.Equal(expected, issue.IsValid);
        if (expected)
            Assert.Equal("https://konradsiuda.pl/newsletter/1-tytul", issue.Url);
    }

    [Fact]
    public void DisabledModuleRejectsEvenCorrectKey()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Newsletter:ApiKey"] = new string('a', 48)
        }).Build();
        var options = new NewsletterOptions(config);
        Assert.False(options.CanSend);
        Assert.False(options.AcceptsKey(new string('a', 48)));
    }
}
