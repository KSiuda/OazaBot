using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using OazaBot.Web.Operator;

namespace OazaBot.Features.Newsletter;

public static class NewsletterWeb
{
    private const string ReaderScheme = "OazaNewsletterReader";
    private const string DiscordScheme = "OazaNewsletterDiscord";
    private const string AdminPath = "/admin/newsletter";
    private const string JoinPath = "/newsletter/join";
    private const string PreferencesPath = "/newsletter/preferences";

    public static void Configure(IServiceCollection services, IConfiguration config)
    {
        var options = new NewsletterOptions(config);
        services.AddSingleton(options);
        services.AddSingleton<NewsletterStore>();
        services.AddHostedService<NewsletterWorker>();
        if (!options.Configured)
            return;
        services.AddAuthentication()
            .AddCookie(ReaderScheme, o =>
            {
                o.Cookie.Name = "__Host-OazaNewsletterReader";
                o.Cookie.Path = "/";
                o.Cookie.HttpOnly = true;
                o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.ExpireTimeSpan = TimeSpan.FromMinutes(15);
                o.SlidingExpiration = false;
            })
            .AddOAuth(DiscordScheme, o =>
            {
                o.SignInScheme = ReaderScheme;
                o.ClientId = options.ClientId;
                o.ClientSecret = options.ClientSecret;
                o.CallbackPath = "/newsletter/discord-callback";
                o.AuthorizationEndpoint = "https://discord.com/oauth2/authorize";
                o.TokenEndpoint = "https://discord.com/api/oauth2/token";
                o.UserInformationEndpoint = "https://discord.com/api/users/@me";
                o.Scope.Add("identify");
                o.UsePkce = true;
                o.SaveTokens = false;
                o.Events.OnCreatingTicket = async context =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
                    using var response = await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
                    response.EnsureSuccessStatusCode();
                    using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync(context.HttpContext.RequestAborted));
                    if (!ulong.TryParse(payload.RootElement.GetProperty("id").GetString(), out var id) || id == 0)
                        throw new InvalidOperationException("Discord identity unavailable.");
                    context.Identity!.AddClaim(new Claim(ClaimTypes.NameIdentifier, id.ToString(CultureInfo.InvariantCulture)));
                };
                o.Events.OnRemoteFailure = context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode = 400;
                    return context.Response.WriteAsync("Nie udało się potwierdzić konta Discord. Otwórz zaproszenie ponownie.");
                };
            });
    }

    // Must run before authentication, including the remote OAuth callback.
    public static void UseSecurity(WebApplication app)
    {
        var options = app.Services.GetRequiredService<NewsletterOptions>();
        if (!options.Configured)
            return;

        app.Use(async (c, next) =>
        {
            if (c.Request.Path.StartsWithSegments("/newsletter") || c.Request.Path.StartsWithSegments("/api/private/newsletter"))
            {
                if (!c.Request.IsHttps ||
                    !Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var origin) ||
                    !string.Equals(c.Request.Host.Value, origin.Authority, StringComparison.OrdinalIgnoreCase))
                {
                    c.Response.StatusCode = 404;
                    return;
                }
                c.Response.Headers.CacheControl = "no-store";
                c.Response.Headers["Referrer-Policy"] = "no-referrer";
                c.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                c.Response.Headers["X-Content-Type-Options"] = "nosniff";
                c.Response.Headers["Content-Security-Policy"] = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
            }
            await next(c);
        });
    }

    public static void Map(WebApplication app)
    {
        var options = app.Services.GetRequiredService<NewsletterOptions>();
        if (!options.Configured)
            return;
        var operatorOnly = new AuthorizeAttribute { AuthenticationSchemes = OperatorDashboard.Scheme };
        app.MapGet(AdminPath, async (HttpContext c, IAntiforgery csrf, NewsletterStore store) =>
            await DashboardAsync(c, csrf, store, options))
            .RequireAuthorization(operatorOnly).RequireRateLimiting("operator-read");

        app.MapPost(AdminPath, async (HttpContext c, IAntiforgery csrf, NewsletterStore store, IConfiguration config) =>
        {
            if (!await ValidFormAsync(c, csrf))
                return Results.BadRequest();
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            if (!OperatorDashboard.Verify(OperatorDashboard.Hash(config), form["password"].ToString()))
                return Results.BadRequest("Nieprawidłowe potwierdzenie operatora.");
            string action = form["action"].ToString();
            string raw = form["user"].ToString().Trim();
            ulong? user = ulong.TryParse(raw, out var id) && id != 0 ? id : null;
            if (raw.Length != 0 && user is null)
                return Results.BadRequest("Nieprawidłowe Discord ID.");
            if (action == "remove" && user is ulong remove)
            {
                await store.RemoveAsync(remove, c.RequestAborted);
                return Results.Redirect(AdminPath);
            }
            if (!options.CanEnroll)
                return Results.BadRequest("Moduł wyłączony.");
            if (action == "invite")
            {
                string code = await store.InviteAsync(user, c.RequestAborted);
                string link = options.PublicBaseUrl + JoinPath + "?code=" + code;
                return OperatorDashboard.Html("Zaproszenie", "<h1>Jednorazowy link</h1><p>Skopiuj i przekaż wybranej osobie prywatnie. Ważny przez siedem dni.</p><p><code>" +
                    E(link) + "</code></p><p>Link nie zapisuje użytkownika bez potwierdzenia po zalogowaniu do Discorda.</p><a href=\"" + AdminPath + "\">Wstecz</a>");
            }
            if (action == "add" && user is ulong add && form["consent"] == "1")
            {
                if (!await store.AddWithConsentAsync(add, c.RequestAborted))
                    return Results.BadRequest("Nie zapisano subskrypcji (limit lub wyłączony moduł).");
                return Results.Redirect(AdminPath);
            }
            return Results.BadRequest("Nieprawidłowa operacja.");
        }).RequireAuthorization(operatorOnly).RequireRateLimiting("operator-write");

        app.MapGet(JoinPath, async (HttpContext c, IAntiforgery csrf, NewsletterStore store, string? code) =>
        {
            if (!NewsletterCodes.IsValid(code) || !await store.IsInviteAvailableAsync(code!, c.RequestAborted))
                return Results.NotFound("Zaproszenie niedostępne.");
            var user = await IdentityAsync(c);
            if (user is null)
                return Login(JoinPath + "?code=" + Uri.EscapeDataString(code!));
            return Page("Potwierdzenie subskrypcji",
                "<h1>Między rozdziałami — powiadomienia Discord</h1><p>Dobrowolne, niepromocyjne powiadomienia o opublikowanych wydaniach. OazaBot zapisze ID Twojego konta Discord, datę i sposób wyrażenia zgody oraz stan dostarczenia. Możesz w każdej chwili zrezygnować i usunąć te dane.</p>" +
                "<p><a href=\"/privacy\">Polityka prywatności</a></p><form method=\"post\" action=\"" + JoinPath + "\">" + OperatorDashboard.Token(c, csrf) +
                "<input type=\"hidden\" name=\"code\" value=\"" + E(code) + "\"><label><input type=\"checkbox\" name=\"consent\" value=\"1\" required> Chcę otrzymywać te powiadomienia w prywatnych wiadomościach Discord.</label><p><button>Potwierdzam subskrypcję</button></p></form>");
        }).RequireRateLimiting("newsletter-public");

        app.MapPost(JoinPath, async (HttpContext c, IAntiforgery csrf, NewsletterStore store) =>
        {
            var user = await IdentityAsync(c);
            if (user is null || !await ValidFormAsync(c, csrf))
                return Results.BadRequest();
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            if (form["consent"] != "1" || !await store.RedeemAsync(form["code"].ToString(), user.Value, c.RequestAborted))
                return Results.BadRequest("Zaproszenie nieważne, przypisane do innej osoby lub limit zapisów został osiągnięty.");
            return Results.Redirect(PreferencesPath);
        }).RequireRateLimiting("newsletter-public");

        app.MapGet(PreferencesPath, async (HttpContext c, IAntiforgery csrf, NewsletterStore store) =>
        {
            var user = await IdentityAsync(c);
            if (user is null)
                return Login(PreferencesPath);
            bool active = await store.IsSubscribedAsync(user.Value, c.RequestAborted);
            return Page("Subskrypcja Discord", "<h1>Między rozdziałami</h1><p>" +
                (active ? "Subskrypcja aktywna." : "Brak aktywnej subskrypcji lub dostarczanie jest wstrzymane.") +
                "</p><p>Usunięcie wypisuje konto i usuwa jego rekord zgody, przypisane zaproszenia i osobistą historię dostarczeń. Nie usuwa wiadomości już dostarczonych w Discordzie.</p><form method=\"post\" action=\"" + PreferencesPath + "\">" +
                OperatorDashboard.Token(c, csrf) + "<button>Wypisz się i usuń dane newslettera</button></form><p><a href=\"/privacy\">Polityka prywatności</a></p>");
        }).RequireRateLimiting("newsletter-public");

        app.MapPost(PreferencesPath, async (HttpContext c, IAntiforgery csrf, NewsletterStore store) =>
        {
            var user = await IdentityAsync(c);
            if (user is null || !await ValidFormAsync(c, csrf))
                return Results.BadRequest();
            await store.RemoveAsync(user.Value, c.RequestAborted);
            await c.SignOutAsync(ReaderScheme);
            return Page("Usunięto", "<h1>Subskrypcja usunięta</h1><p>Nie będziesz otrzymywać kolejnych powiadomień.</p>");
        }).RequireRateLimiting("newsletter-public");

        app.MapPost("/api/private/newsletter/issues", async (HttpContext c, NewsletterStore store) =>
        {
            if (!options.AcceptsKey(c.Request.Headers["X-Newsletter-Key"].ToString()))
                return Results.NotFound();
            if (!c.Request.HasJsonContentType() || c.Request.ContentLength is > 4096)
                return Results.BadRequest();
            if (c.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = 4096;
            NewsletterIssue? issue;
            try
            {
                issue = await c.Request.ReadFromJsonAsync<NewsletterIssue>(c.RequestAborted);
            }
            catch (JsonException) { return Results.BadRequest(); }
            if (issue is null || !issue.IsValid)
                return Results.BadRequest();
            bool accepted = await store.QueueAsync(issue, c.RequestAborted);
            return Results.Ok(new
            {
                status = accepted ? "queued" : "already-queued"
            });
        }).RequireRateLimiting("newsletter-api");
    }

    private static async Task<IResult> DashboardAsync(HttpContext c, IAntiforgery csrf, NewsletterStore store, NewsletterOptions options)
    {
        string Form(string action, string body, string label) =>
            "<form method=\"post\" action=\"" + AdminPath + "\">" + OperatorDashboard.Token(c, csrf) +
            "<input type=\"hidden\" name=\"action\" value=\"" + E(action) + "\">" + body +
            "<label>Hasło operatora</label><input name=\"password\" type=\"password\" required maxlength=\"256\" autocomplete=\"current-password\"><button>" + E(label) + "</button></form>";
        var html = new StringBuilder("<h1>Newsletter prywatny</h1><p>Wyłącznie dobrowolne, niepromocyjne powiadomienia. Limit 100 aktywnych subskrypcji. " +
            (options.CanEnroll ? "Moduł włączony." : "Moduł wyłączony — nadal można usuwać dane.") + "</p>");
        if (options.CanEnroll)
        {
            html.Append("<section><h2>Jednorazowe zaproszenie</h2>").Append(Form("invite",
                "<label>Discord ID (opcjonalnie, przypisanie do odbiorcy)</label><input name=\"user\" maxlength=\"20\">", "Wygeneruj link")).Append("</section>");
            html.Append("<section><h2>Dodaj po uzyskaniu zgody</h2>").Append(Form("add",
                "<label>Discord ID</label><input name=\"user\" required maxlength=\"20\"><label><input style=\"width:auto\" type=\"checkbox\" name=\"consent\" value=\"1\" required> Mam wyraźną zgodę tej osoby na powiadomienia Discord.</label>", "Zapisz subskrypcję")).Append("</section>");
        }
        var subscribers = await store.SubscribersAsync(c.RequestAborted);
        html.Append("<section><h2>Subskrybenci (").Append(subscribers.Length).Append(")</h2>");
        foreach (var sub in subscribers)
            html.Append("<details><summary>").Append(E(sub.UserId)).Append(" · ").Append(E(sub.ConsentAt.ToString("yyyy-MM-dd HH:mm 'UTC'")))
                .Append(" · ").Append(E(sub.Source)).Append(sub.Paused ? " · wstrzymana (DM niedostępne)" : " · aktywna").Append("</summary>")
                .Append(Form("remove", "<input type=\"hidden\" name=\"user\" value=\"" + E(sub.UserId) + "\">", "Usuń subskrypcję i dane")).Append("</details>");
        html.Append("</section><section><h2>Historia wydań</h2><p>Niepotwierdzone obejmują rezerwacje po awarii i niedostępne DM. Nie są ponawiane automatycznie. Usuwanie subskrypcji usuwa jej osobiste rekordy, więc liczniki mogą się zmienić.</p>");
        foreach (var issue in await store.HistoryAsync(c.RequestAborted))
            html.Append("<p>#").Append(issue.Number).Append(" · ").Append(E(issue.Slug)).Append(" · oczekuje: ").Append(issue.Pending)
                .Append(" · dostarczono: ").Append(issue.Sent).Append(" · niepotwierdzone/niedostępne: ").Append(issue.Uncertain).Append("</p>");
        return OperatorDashboard.Html("Newsletter", html.Append("</section><a href=\"/admin\">Wstecz</a>").ToString());
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
    private static IResult Page(string title, string body) => Results.Content(
        "<!doctype html><html lang=\"pl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>" +
        E(title) + "</title></head><body><main>" + body + "</main></body></html>", "text/html; charset=utf-8");
    private static IResult Login(string returnUrl) => Results.Challenge(
        new AuthenticationProperties { RedirectUri = returnUrl }, [DiscordScheme]);
    private static async Task<ulong?> IdentityAsync(HttpContext c)
    {
        var result = await c.AuthenticateAsync(ReaderScheme);
        if (!result.Succeeded || !ulong.TryParse(result.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) || id == 0)
            return null;
        c.User = result.Principal!;
        return id;
    }

    private static async Task<bool> ValidFormAsync(HttpContext c, IAntiforgery csrf)
    {
        if (!c.Request.HasFormContentType || c.Request.ContentLength is > 4096)
            return false;
        if (c.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = 4096;
        c.Features.Set<Microsoft.AspNetCore.Http.Features.IFormFeature>(new Microsoft.AspNetCore.Http.Features.FormFeature(c.Request,
            new Microsoft.AspNetCore.Http.Features.FormOptions
            {
                ValueCountLimit = 8,
                ValueLengthLimit = 1024,
                KeyLengthLimit = 128,
                MultipartBodyLengthLimit = 4096,
                BufferBodyLengthLimit = 4096
            }));
        try
        {
            await csrf.ValidateRequestAsync(c);
            return true;
        }
        catch (AntiforgeryValidationException) { return false; }
    }
}
