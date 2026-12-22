using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace OazaBot.Features.Newsletter;

public sealed class NewsletterOptions(IConfiguration config)
{
    public bool Enabled => config.GetValue<bool>("Newsletter:Enabled");
    public string Connection => config.GetConnectionString("OazaBot") ?? "";
    public string ClientId => config["Newsletter:DiscordClientId"] ?? "";
    public string ClientSecret => config["Newsletter:DiscordClientSecret"] ?? "";
    public string ApiKey => config["Newsletter:ApiKey"] ?? "";
    public string PublicBaseUrl => (config["Newsletter:PublicBaseUrl"] ?? "").TrimEnd('/');
    public bool Configured => !string.IsNullOrWhiteSpace(Connection)
        && ulong.TryParse(ClientId, out var id) && id != 0
        && !string.IsNullOrWhiteSpace(ClientSecret)
        && Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out var uri)
        && uri.Scheme == "https" && uri.AbsolutePath == "/" && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
    public bool CanEnroll => Enabled && Configured && config.GetValue<bool>("Newsletter:PrivacyAcceptanceVerified");
    public bool CanSend => CanEnroll && ApiKey.Length is >= 32 and <= 512;

    public bool AcceptsKey(string supplied) => CanSend && supplied.Length <= 512 &&
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(ApiKey)),
            SHA256.HashData(Encoding.UTF8.GetBytes(supplied)));
}

public sealed record NewsletterIssue(Guid Id, int Number, string Slug, string Audience)
{
    // One source, one neutral notice. No free-form promotional text or arbitrary URLs.
    public bool IsValid => Id != Guid.Empty && Number > 0 && Audience == "General"
        && Slug is { Length: > 0 and <= 220 }
        && Regex.IsMatch(Slug, @"\A[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant);

    public string Url => "https://konradsiuda.pl/newsletter/" + Uri.EscapeDataString(Slug);
    public string Message => $"📖 Między rozdziałami #{Number} — nowe wydanie.\n{Url}";
}

internal static class NewsletterCodes
{
    internal static string Create() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    internal static bool IsValid(string? code) => code is { Length: 64 } && code.All(Uri.IsHexDigit);
    internal static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.ToLowerInvariant())));
}
