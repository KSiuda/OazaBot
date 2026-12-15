using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Discord.WebSocket;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using OazaBot.Hosting;
using OazaBot.Infrastructure;
using OazaBot.DiscordTransport.Interactions;
using OazaBot.Infrastructure.Backups;

namespace OazaBot.Web.Operator;

public static class OperatorDashboard
{
    internal const string Scheme = "OazaOperator";
    private const string Root = "/admin";
    private static readonly DateTimeOffset Started = DateTimeOffset.UtcNow;
    internal static string? Hash(IConfiguration c)
    {
        var raw = c["Dashboard:PasswordHash"];
        return raw is { Length: 64 } && raw.All(Uri.IsHexDigit) ? raw.ToUpperInvariant() : null;
    }
    public static bool Verify(string? configured, string password)
    {
        if (configured is not { Length: 64 } || !configured.All(Uri.IsHexDigit) || password.Length is < 24 or > 256)
            return false;
        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(configured), SHA256.HashData(Encoding.UTF8.GetBytes(password)));
    }
    private static string Stamp(string hash) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash)));
    public static void Configure(IServiceCollection services)
    {
        services.AddAuthentication().AddCookie(Scheme, o =>
        {
            o.Cookie.Name = "__Host-OazaOperator";
            o.Cookie.Path = "/";
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.LoginPath = Root + "/login";
            o.ExpireTimeSpan = TimeSpan.FromHours(2);
            o.SlidingExpiration = false;
            o.Events.OnValidatePrincipal = async ctx =>
            {
                var hash = Hash(ctx.HttpContext.RequestServices.GetRequiredService<IConfiguration>());
                if (hash is null || ctx.Principal?.FindFirst("stamp")?.Value != Stamp(hash))
                {
                    ctx.RejectPrincipal();
                    await ctx.HttpContext.SignOutAsync(Scheme);
                }
            };
        });
        services.AddAuthorization();
        services.AddAntiforgery(o => { o.Cookie.Name = "__Host-OazaOperatorCsrf"; o.Cookie.Path = "/"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Strict; });
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy<string>("operator-login", LoginPartition);
            options.AddPolicy<string>("newsletter-public", LoginPartition);
            options.AddFixedWindowLimiter("newsletter-api", limiter =>
            {
                limiter.PermitLimit = 12;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
            options.AddFixedWindowLimiter("operator-read", limiter =>
            {
                limiter.PermitLimit = 30;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
            options.AddFixedWindowLimiter("operator-write", limiter =>
            {
                limiter.PermitLimit = 8;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
        });
    }

    internal static RateLimitPartition<string> LoginPartition(HttpContext context)
    {
        // Use the server-observed address, not client-supplied forwarding headers.
        var address = context.Connection.RemoteIpAddress;
        if (address?.IsIPv4MappedToIPv6 == true)
            address = address.MapToIPv4();

        return RateLimitPartition.GetFixedWindowLimiter(address?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 8,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    }

    internal static string E(object? value) => WebUtility.HtmlEncode(value?.ToString() ?? "—");
    internal static IResult Html(string title, string body) => Results.Content("""
        <!doctype html><html lang="pl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>OazaBot — TITLE</title><style>
        :root{color-scheme:dark;--bg:#10191a;--panel:#192827;--ink:#eef3ec;--muted:#a9bdb3;--accent:#e5c27b}
        *{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 system-ui,sans-serif}
        main{max-width:1080px;margin:0 auto;padding:32px 20px}header{display:flex;justify-content:space-between;align-items:center;gap:12px;flex-wrap:wrap}
        h1{font-size:clamp(1.7rem,4vw,2.4rem);margin:.3em 0}h2{font-size:1.15rem;color:var(--accent);margin-top:0}p,.muted{color:var(--muted)}
        .grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:16px;margin:20px 0}
        section{background:var(--panel);border:1px solid #344640;border-radius:14px;padding:20px;margin:14px 0}
        .grid section{margin:0}strong.big{font-size:1.8rem;display:block;color:var(--accent)}
        dl{display:grid;grid-template-columns:1fr auto;gap:8px;margin:0}dt{color:var(--muted)}dd{margin:0;text-align:right;font-variant-numeric:tabular-nums}
        button,a.button{background:var(--accent);color:#15201d;border:0;border-radius:8px;padding:10px 16px;font-weight:650;cursor:pointer;text-decoration:none}
        input{width:100%;padding:12px;background:#10191a;color:var(--ink);border:1px solid #647970;border-radius:8px;margin:8px 0 16px;font:inherit}
        .login{max-width:440px;margin:10vh auto}.error{color:#ffb0a5}footer{font-size:.85rem;color:var(--muted);margin-top:28px}
        </style></head><body><main>BODY<footer>OazaBot · prywatny panel operatora · panel prywatny</footer></main></body></html>
        """.Replace("TITLE", E(title)).Replace("BODY", body), "text/html; charset=utf-8");
    internal static string Token(HttpContext c, IAntiforgery csrf)
    {
        var t = csrf.GetAndStoreTokens(c);
        return "<input type=\"hidden\" name=\"" + E(t.FormFieldName) + "\" value=\"" + E(t.RequestToken) + "\">";
    }
    private static IResult LoginPage(HttpContext c, IAntiforgery csrf, bool failed = false) => Html("Logowanie",
        "<section class=\"login\"><h1>🌴 OazaBot</h1><p>Panel operatora</p>" + (failed ? "<p class=\"error\">Nieprawidłowe dane logowania.</p>" : "") +
        "<form method=\"post\" action=\"/admin/login\">" + Token(c, csrf) + "<label for=\"password\">Hasło operatora</label><input id=\"password\" type=\"password\" name=\"password\" autocomplete=\"current-password\" required maxlength=\"256\"><button type=\"submit\">Zaloguj</button></form></section>");
    public static void Map(WebApplication app)
    {
        app.Use(async (c, next) =>
        {
            if (c.Request.Path.StartsWithSegments(Root))
            {
                c.Response.Headers.CacheControl = "no-store";
                c.Response.Headers["X-Content-Type-Options"] = "nosniff";
                c.Response.Headers["Referrer-Policy"] = "no-referrer";
                c.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
                if (Hash(c.RequestServices.GetRequiredService<IConfiguration>()) is null || !c.Request.IsHttps)
                {
                    c.Response.StatusCode = 404;
                    return;
                }
            }
            await next(c);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();
        app.MapGet(Root + "/login", (HttpContext c, IAntiforgery csrf) => LoginPage(c, csrf));
        app.MapPost(Root + "/login", async (HttpContext c, IAntiforgery csrf, IConfiguration config) =>
        {
            if (!c.Request.HasFormContentType || c.Request.ContentLength is > 4096)
                return Results.BadRequest();
            if (c.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = 4096;
            c.Features.Set<Microsoft.AspNetCore.Http.Features.IFormFeature>(new Microsoft.AspNetCore.Http.Features.FormFeature(c.Request, new Microsoft.AspNetCore.Http.Features.FormOptions { ValueCountLimit = 4, ValueLengthLimit = 1024, KeyLengthLimit = 128, MultipartBodyLengthLimit = 4096, BufferBodyLengthLimit = 4096 }));
            try
            {
                await csrf.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            var hash = Hash(config);
            if (hash is null || !Verify(hash, form["password"].ToString()))
                return LoginPage(c, csrf, true);
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "operator"), new Claim("stamp", Stamp(hash))], Scheme);
            await c.SignInAsync(Scheme, new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = false });
            return Results.Redirect(Root);
        }).RequireRateLimiting("operator-login");
        app.MapPost(Root + "/logout", async (HttpContext c, IAntiforgery csrf) =>
        {
            try
            {
                await csrf.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
            await c.SignOutAsync(Scheme);
            return Results.Redirect(Root + "/login");
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme });
        app.MapGet(Root + "/servers", (HttpContext c, IAntiforgery csrf, GuildRuntimeRegistry registry, DiscordSocketClient client) =>
        {
            var body = new StringBuilder("<h1>Serwery Discord</h1><p>Autoryzuj zaproszony serwer bez zmiany zmiennych i restartu. Dezaktywacja zatrzymuje moduły, ale zachowuje dane, kopie i prywatność. Opuszczenie wymaga dezaktywacji i zakończenia operacji.</p>");
            body.Append("<p>Aktywne (konfiguracja): ").Append(E(registry.ConfiguredCount)).Append(" / ").Append(GuildEnrollmentRules.MaxActive).Append(" · zachowane zakresy: ").Append(E(registry.All.Count)).Append(" / ").Append(GuildEnrollmentRules.MaxRetained).Append("</p>");
            if (!registry.DynamicEnabled || !registry.Initialized)
                body.Append("<p>Zarządzanie wymaga gotowego PostgreSQL.</p>");
            if (client.ConnectionState != Discord.ConnectionState.Connected)
                body.Append("<p>Discord niedostępny — lista zaproszeń może być niepełna.</p>");
            else if (client.CurrentUser is { } bot)
                body.Append("<p><a class=\"button\" href=\"https://discord.com/oauth2/authorize?client_id=").Append(E(bot.Id)).Append("&amp;scope=bot%20applications.commands&amp;permissions=0&amp;integration_type=0\">Zaproś OazaBota</a></p><p>Link nie nadaje uprawnień Administrator; skonfiguruj potrzebne uprawnienia kanałowe na Discordzie.</p>");
            string Action(ulong id, string action, string label) => "<form method=\"post\" action=\"/admin/servers\">" + Token(c, csrf) +
                "<input type=\"hidden\" name=\"guild\" value=\"" + E(id) + "\"><input type=\"hidden\" name=\"action\" value=\"" + E(action) + "\">" +
                "<label>Wpisz " + E(action) + "</label><input name=\"confirm\" required maxlength=\"12\"><label>Hasło operatora</label><input name=\"password\" type=\"password\" required maxlength=\"256\" autocomplete=\"current-password\"><button type=\"submit\">" + E(label) + "</button></form>";
            var joined = client.Guilds.ToDictionary(x => x.Id);
            var retained = registry.All.ToDictionary(x => x.Settings.GuildId);
            foreach (var id in retained.Keys.Concat(joined.Keys).Distinct().OrderBy(x => x == registry.PrimaryId ? 0 : 1).ThenBy(x => x))
            {
                retained.TryGetValue(id, out var g);
                joined.TryGetValue(id, out var guild);
                string status = g is null ? "Oczekuje na autoryzację" : g.Lifecycle.Desired ?
                    guild is null ? "Aktywny w konfiguracji — brak serwera" : g.Lifecycle.Accepting && g.State.CommandsRegistered ? "Aktywny" : "Uruchamianie / synchronizacja" :
                    g.Lifecycle.Stopped ? "Nieaktywny" : "Zatrzymywanie — operacje w toku";
                body.Append("<section><h2>").Append(E(guild?.Name ?? "Serwer niedostępny")).Append("</h2><p>ID: ").Append(E(id)).Append(" · ").Append(E(status)).Append("</p>");
                if (id == registry.PrimaryId)
                    body.Append("<p>Główny serwer — chroniony przed dezaktywacją i opuszczeniem.</p>");
                else if (registry.DynamicEnabled && registry.Initialized)
                {
                    if (g?.Lifecycle.Desired == true)
                        body.Append(Action(id, "DEZAKTYWUJ", "Dezaktywuj"));
                    else if (guild is not null && client.ConnectionState == Discord.ConnectionState.Connected)
                    {
                        body.Append(Action(id, "AKTYWUJ", "Aktywuj"));
                        if (g is null || g.Lifecycle.Stopped)
                            body.Append("<details><summary>Opuść serwer</summary>").Append(Action(id, "OPUSC", "Opuść serwer (zachowaj dane)")).Append("</details>");
                    }
                }
                if (g is not null && guild is null)
                    body.Append("<p>Zachowane dane są nadal objęte kopiami i obsługą żądań prywatności.</p>");
                body.Append("</section>");
            }
            return Html("Serwery Discord", body.Append("<p><a class=\"button\" href=\"/admin\">Wstecz</a></p>").ToString());
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-read");
        app.MapPost(Root + "/servers", async (HttpContext c, IAntiforgery csrf, GuildRuntimeRegistry registry, IConfiguration config) =>
        {
            if (!c.Request.HasFormContentType || c.Request.ContentLength is > 4096)
                return Results.BadRequest();
            if (c.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = 4096;
            c.Features.Set<Microsoft.AspNetCore.Http.Features.IFormFeature>(new Microsoft.AspNetCore.Http.Features.FormFeature(c.Request, new Microsoft.AspNetCore.Http.Features.FormOptions { ValueCountLimit = 5, ValueLengthLimit = 256, KeyLengthLimit = 128, MultipartBodyLengthLimit = 4096, BufferBodyLengthLimit = 4096 }));
            try
            {
                await csrf.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            var action = form["action"].ToString();
            if (form["confirm"].ToString() != action || !Verify(Hash(config), form["password"].ToString()) || !ulong.TryParse(form["guild"], out var id) || id == 0)
                return Results.BadRequest("Nieprawidłowe potwierdzenie.");
            try
            {
                switch (action)
                {
                    case "AKTYWUJ":
                        await registry.SetEnabledAsync(id, true, CancellationToken.None);
                        break;
                    case "DEZAKTYWUJ":
                        await registry.SetEnabledAsync(id, false, CancellationToken.None);
                        break;
                    case "OPUSC":
                        await registry.LeaveAsync(id, CancellationToken.None);
                        break;
                    default:
                        return Results.BadRequest("Nieznana operacja.");
                }
                return Results.Redirect(Root + "/servers");
            }
            catch (ArgumentException e) { return Html("Nie wykonano", "<p>" + E(e.Message) + "</p><a href=\"/admin/servers\">Wstecz</a>"); }
            catch (Exception) { return Results.Problem("Nie potwierdzono operacji. Sprawdź stan serwera oraz logi operatora przed ponowieniem."); }
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-write");
        app.MapGet(Root + "/privacy", (HttpContext c, IAntiforgery csrf, GuildRuntimeRegistry registry, DiscordSocketClient client) =>
        {
            var options = string.Concat(registry.All.Where(g => g.Erasure.Enabled).Select(g => "<option value=\"" + E(g.Settings.GuildId) + "\">" + E(client.GetGuild(g.Settings.GuildId)?.Name ?? g.Settings.GuildId.ToString()) + " (" + E(g.Settings.GuildId) + ")</option>"));
            var categories = string.Concat(PrivacyFeature.Categories.Select(x => "<p><label><input style=\"width:auto\" type=\"checkbox\" name=\"categories\" value=\"" + (int)x.Flag + "\"> " + E(x.Label) + "</label></p>"));
            if (options.Length == 0)
                return Html("Zarządzanie danymi", "<h1>Zarządzanie danymi</h1><p>Usuwanie niedostępne: brak gotowego serwera lub rejestru usunięć.</p><a class=\"button\" href=\"/admin\">Wstecz</a>");
            return Html("Zarządzanie danymi", "<h1>Zarządzanie danymi</h1><p>Operacja nieodwracalna. Dotyczy wyłącznie wybranego serwera i dokładnego ID użytkownika, także byłego członka. Nie pokazujemy jego prywatnych danych.</p><section><form method=\"post\" action=\"/admin/privacy\">" + Token(c, csrf) + "<label>Serwer</label><p><select name=\"guild\" required><option value=\"\">Wybierz serwer</option>" + options + "</select></p><label>ID użytkownika</label><input name=\"owner\" required maxlength=\"20\"><label>Powtórz ID użytkownika</label><input name=\"repeat\" required maxlength=\"20\"><p><label><input style=\"width:auto\" type=\"checkbox\" name=\"all\" value=\"1\"> Wszystkie dane</label></p><p>Albo wybierz kategorie (nie zaznaczaj obu opcji):</p>" + categories + "<p>Usunięcie biblioteczki usuwa też wpisy bingo. Pełne usunięcie anuluje przypomnienia grupowe. Zachowujemy minimalny rejestr usunięć oraz zbiorcze wyniki klubu.</p><label>Wpisz USUŃ</label><input name=\"confirm\" required maxlength=\"4\"><label>Hasło operatora</label><input type=\"password\" name=\"password\" required maxlength=\"256\" autocomplete=\"current-password\"><button type=\"submit\">Usuń dane</button></form></section><a class=\"button\" href=\"/admin\">Wstecz</a>");
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-read");
        app.MapPost(Root + "/privacy", async (HttpContext c, IAntiforgery csrf, GuildRuntimeRegistry registry, IConfiguration config) =>
        {
            if (!c.Request.HasFormContentType || c.Request.ContentLength is > 4096)
                return Results.BadRequest();
            if (c.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = 4096;
            c.Features.Set<Microsoft.AspNetCore.Http.Features.IFormFeature>(new Microsoft.AspNetCore.Http.Features.FormFeature(c.Request, new Microsoft.AspNetCore.Http.Features.FormOptions { ValueCountLimit = 20, ValueLengthLimit = 1024, KeyLengthLimit = 128, MultipartBodyLengthLimit = 4096, BufferBodyLengthLimit = 4096 }));
            try
            {
                await csrf.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            if (!Verify(Hash(config), form["password"].ToString()) || form["confirm"].ToString() != "USUŃ" || form["owner"].ToString() != form["repeat"].ToString() || !ulong.TryParse(form["owner"], out var owner) || owner == 0 || !ulong.TryParse(form["guild"], out var guild) || registry.FindRetained(guild) is not { } g)
                return Results.BadRequest("Nieprawidłowe potwierdzenie lub serwer.");
            try
            {
                if (form["all"] == "1" && form["categories"].Count != 0)
                    throw new ArgumentException("Wybierz wszystkie dane albo kategorie, nie oba warianty.");
                var categories = form["all"] == "1" ? PersonalDataCategories.All : PrivacyFeature.ParseCategories(form["categories"].Select(x => x ?? ""));
                PersonalDataRules.Validate(owner, categories);
                await g.Erasure.EraseAsync(owner, categories, false, CancellationToken.None);
                return Html("Usunięto dane", "<h1>Usunięto dane</h1><p>Operacja zakończona dla serwera " + E(guild) + " i użytkownika " + E(owner) + ".</p><a class=\"button\" href=\"/admin/privacy\">Wstecz</a>");
            }
            catch (ArgumentException e) { return Html("Nie wykonano", "<p>" + E(e.Message) + "</p><a href=\"/admin/privacy\">Wstecz</a>"); }
            catch (Exception) { return Results.Problem("Nie potwierdzono zakończenia usunięcia. Ponów operację lub sprawdź stan magazynu."); }
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-write");
        app.MapGet(Root + "/integrations", (HttpContext c, IAntiforgery csrf, GuildRuntimeRegistry registry, DiscordSocketClient client) =>
        {
            var body = new StringBuilder("<h1>Integracje z serwerem</h1><p>Powiąż bota z istniejącymi kanałami, forami i rolami. Sama konfiguracja niczego nie publikuje ani nie zmienia na Discordzie. Weryfikacja obejmuje podstawowe uprawnienia do kanału.</p>");
            foreach (var g in registry.All.Where(x => x.Lifecycle.Accepting))
            {
                var guild = client.GetGuild(g.Settings.GuildId);
                if (guild is null)
                {
                    body.Append("<section><p>Serwer niedostępny.</p></section>");
                    continue;
                }
                var settings = g.Store.ReadIntegrations();
                body.Append("<h2>").Append(E(guild.Name)).Append("</h2><div class=\"grid\">");
                foreach (var definition in ServerIntegrationRules.Definitions)
                {
                    var id = settings.Get(definition.Slot);
                    var status = ServerIntegrationService.Inspect(guild, definition.Slot, id);
                    body.Append("<section><h2>").Append(E(definition.Label)).Append("</h2><p>").Append(E(status.Description)).Append("</p><form method=\"post\" action=\"/admin/integrations\">").Append(Token(c, csrf))
                        .Append("<input type=\"hidden\" name=\"guild\" value=\"").Append(E(guild.Id)).Append("\"><input type=\"hidden\" name=\"slot\" value=\"").Append(E(definition.Slot)).Append("\"><label>Powiązanie <select name=\"target\" required style=\"max-width:100%\">");
                    body.Append("<option value=\"0\"").Append(id == 0 ? " selected" : "").Append(">Nie skonfigurowano</option>");
                    if (id != 0 && !status.Exists)
                        body.Append("<option selected disabled>Nieprawidłowe ID: ").Append(E(id)).Append("</option>");
                    foreach (var option in ServerIntegrationService.Options(guild, definition.Slot))
                        body.Append("<option value=\"").Append(E(option.Id)).Append("\"").Append(option.Id == id ? " selected" : "").Append(">").Append(E(option.Name)).Append(" (").Append(E(option.Id)).Append(")</option>");
                    body.Append("</select></label><p><button type=\"submit\">Zapisz</button></p></form></section>");
                }
                body.Append("</div><h2>Opcjonalne funkcje</h2><div class=\"grid\">");
                foreach (var option in ClubOptions.Definitions)
                {
                    var value = settings.Club.Value(option.Option);
                    var status = FeatureDependencies.OptionStatus(g.Store.ReadAccess(), settings, option.Option, (slot, id) => ServerIntegrationService.Inspect(guild, slot, id).Ready);
                    body.Append("<section><h2>").Append(E(option.Label)).Append("</h2><p>").Append(E(status)).Append("</p><p>Wymagania: ").Append(E(FeatureDependencies.RequirementText(option.Option))).Append("</p><form method=\"post\" action=\"/admin/integrations\">").Append(Token(c, csrf))
                        .Append("<input type=\"hidden\" name=\"guild\" value=\"").Append(E(guild.Id)).Append("\"><input type=\"hidden\" name=\"slot\" value=\"option:").Append(E(option.Option)).Append("\">");
                    if (option.Numeric)
                        body.Append("<input type=\"number\" name=\"target\" min=\"0\" max=\"").Append(option.Maximum).Append("\" required value=\"").Append(E(value)).Append("\">");
                    else
                        body.Append("<select name=\"target\"><option value=\"1\"").Append(value == "1" ? " selected" : "").Append(">Włączone</option><option value=\"0\"").Append(value == "0" ? " selected" : "").Append(">Wyłączone</option></select>");
                    body.Append("<p><button type=\"submit\">Zapisz</button></p></form></section>");
                }
                body.Append("</div>");
            }
            return Html("Integracje", body.Append("<p><a class=\"button\" href=\"/admin\">Wstecz</a></p>").ToString());
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-read");
        app.MapPost(Root + "/integrations", async (HttpContext c, IAntiforgery csrf, GuildRuntimeRegistry registry, DiscordSocketClient client) =>
        {
            if (!c.Request.HasFormContentType || c.Request.ContentLength is > 4096)
                return Results.BadRequest();
            if (c.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
                limit.MaxRequestBodySize = 4096;
            c.Features.Set<Microsoft.AspNetCore.Http.Features.IFormFeature>(new Microsoft.AspNetCore.Http.Features.FormFeature(c.Request, new Microsoft.AspNetCore.Http.Features.FormOptions { ValueCountLimit = 5, ValueLengthLimit = 256, KeyLengthLimit = 128, MultipartBodyLengthLimit = 4096, BufferBodyLengthLimit = 4096 }));
            try
            {
                await csrf.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException) { return Results.BadRequest(); }
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            if (!ulong.TryParse(form["guild"], out var id) || registry.Find(id) is not { } g || client.GetGuild(id) is not { } guild)
                return Results.BadRequest("Nieprawidłowy serwer.");
            using var lease = g.Lifecycle.TryEnter();
            if (lease is null)
                return Results.BadRequest("Serwer nieaktywny.");
            try
            {
                var key = form["slot"].ToString();
                if (key.StartsWith("option:", StringComparison.Ordinal))
                {
                    if (!ClubOptions.TryOption(key[7..], out var option))
                        return Results.BadRequest("Nieprawidłowa opcja.");
                    await ClubOptions.ChangeAsync(g.Store, 0, option, form["target"].ToString());
                    return Results.Redirect(Root + "/integrations");
                }
                if (!ServerIntegrationRules.TrySlot(key, out var slot) || !ulong.TryParse(form["target"], out var target))
                    return Results.BadRequest("Nieprawidłowe powiązanie.");
                // Operator authentication is independent of Discord identity; actor 0 denotes the system operator.
                await ServerIntegrationService.SetAsync(g.Store, guild, slot, target, 0);
                return Results.Redirect(Root + "/integrations");
            }
            catch (ArgumentException e) { return Html("Nie zapisano", "<p>" + E(e.Message) + "</p><a class=\"button\" href=\"/admin/integrations\">Wstecz</a>"); }
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-write");
        app.MapGet(Root, async (HttpContext c, IAntiforgery csrf, DiscordSocketClient client, GuildRuntimeRegistry registry, InteractionDispatcher dispatcher, IConfiguration config, BackupDiagnostics backups) =>
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            bool ready = false;
            try
            {
                ready = await registry.ReadyAsync(client, timeout.Token);
            }
            catch (OperationCanceledException) { }
            using var process = Process.GetCurrentProcess();
            var metrics = JsonSerializer.SerializeToElement(dispatcher.Snapshot());
            var ack = JsonSerializer.SerializeToElement(InteractionTelemetry.Snapshot());
            string M(JsonElement j, string key) => j.TryGetProperty(key, out var v) ? E(v) : "—";
            string D(string name, object? v) => "<dt>" + E(name) + "</dt><dd>" + E(v) + "</dd>";
            string Card(string name, string value) => "<section><h2>" + E(name) + "</h2><strong class=\"big\">" + E(value) + "</strong></section>";
            var body = new StringBuilder("<header><div><h1>🌴 OazaBot</h1><p>Stan aplikacji · " + E(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")) + "</p></div><form method=\"post\" action=\"/admin/logout\">" + Token(c, csrf) + "<button>Wyloguj</button></form></header>");
            body.Append("<a class=\"button\" href=\"/admin\">Odśwież</a> <a class=\"button\" href=\"/admin/privacy\">Zarządzanie danymi</a> <a class=\"button\" href=\"/admin/integrations\">Integracje z serwerem</a> <a class=\"button\" href=\"/admin/servers\">Serwery Discord</a><div class=\"grid\">");
            if (c.RequestServices.GetRequiredService<OazaBot.Features.Newsletter.NewsletterOptions>().Configured)
                body.Append("<section><h2>Newsletter prywatny</h2><a class=\"button\" href=\"/admin/newsletter\">Zarządzaj subskrypcjami</a></section>");
            body.Append(Card("Gotowość", ready ? "Gotowy" : "Niegotowy")).Append(Card("Discord", client.ConnectionState.ToString())).Append(Card("Serwery", $"{registry.All.Count(g => g.Lifecycle.Accepting)}/{registry.ConfiguredCount}")).Append(Card("RAM", (process.WorkingSet64 / 1048576) + " MiB")).Append("</div>");
            body.Append("<section><h2>Proces i interakcje</h2><dl>").Append(D("Czas od uruchomienia", (DateTimeOffset.UtcNow - Started).ToString(@"d\.hh\:mm\:ss"))).Append(D("Magazyn", config["Storage:Provider"] ?? "Json")).Append(D("CPU łącznie (s)", Math.Round(process.TotalProcessorTime.TotalSeconds, 1))).Append(D("Aktywne", M(metrics, "active"))).Append(D("Przyjęte", M(metrics, "accepted"))).Append(D("Odrzucone", M(metrics, "rejected"))).Append(D("Błędy dispatchera", M(metrics, "failed"))).Append(D("ACK p95 (ms)", M(ack, "p95Ms"))).Append(D("ACK p99 (ms)", M(ack, "p99Ms"))).Append(D("Próbki ACK", M(ack, "samples"))).Append("</dl><p>Liczniki od restartu; nie obejmują wszystkich błędów biznesowych.</p></section>");
            body.Append("<section><h2>Magazyn i kopie</h2><dl>").Append(D("Inicjalizacja", registry.Initialized ? "gotowa" : "oczekuje / ponawia")).Append(D("Kopie lokalne", backups.Mode)).Append("</dl><p>Stan lokalnych plików nie potwierdza odtworzenia ani kopii dostawcy hostingu.</p></section>");
            var retained = registry.All.ToArray();
            var erasureReady = retained.Length > 0 && retained.All(g => g.Erasure.Enabled);
            body.Append("<section><h2>Prywatność i gotowość operacyjna</h2><dl>")
                .Append(D("Rejestr usunięć — nowe żądania", erasureReady ? "włączone" : "niedostępne / brak gotowego zakresu"))
                .Append(D("Zakresy z włączonym usuwaniem", $"{retained.Count(g => g.Erasure.Enabled)}/{retained.Length}"))
                .Append(D("Kopie logiczne — tryb", backups.Mode))
                .Append("</dl><p>Włączony rejestr oznacza konfigurację operatora, nie dowód bezpiecznego odtworzenia. Szyfrowanie dysku PostgreSQL, plików i kopii oraz retencję logów dostawcy należy zweryfikować poza aplikacją. HTTPS nie potwierdza szyfrowania danych w spoczynku.</p><p><a href=\"/admin/privacy\">Obsługa żądań</a> · <a href=\"/docs/technical\">Procedura techniczna</a> · <a href=\"/privacy\">Publiczna polityka</a></p></section>");
            foreach (var g in registry.All)
            {
                var x = g.Store.OperatorCounts();
                var guild = client.GetGuild(g.Settings.GuildId);
                var backup = backups.For(g.Settings.GuildId);
                body.Append("<section><h2>").Append(E(guild?.Name ?? "Serwer niedostępny")).Append("</h2><dl>").Append(D("ID serwera", g.Settings.GuildId)).Append(D("Komendy zarejestrowane", g.State.CommandsRegistered ? "tak" : "nie")).Append(D("Kanały z autowątkami", g.Channels.List().Length)).Append(D("Przypomnienia", x.Reminders)).Append(D("Wstrzymane", x.Paused)).Append(D("Zaległe", x.Due)).Append(D("Oczekujące DM klubu", x.ClubPending)).Append(D("Profile", x.Profiles)).Append(D("Buddy Read", x.BuddyGroups)).Append(D("Plansze bingo", x.BingoBoards)).Append(D("Wyzwania", x.Challenges)).Append(D("Pytanie dnia", x.DailyConfigured ? "ustawione" : "nieustawione")).Append(D("Wyłączone moduły", x.DisabledModules)).Append(D("Wpisy audytu", x.AuditRecords)).Append(D("Ostatnia próba kopii", backup.LastAttempt)).Append(D("Ostatnia zakończona kopia", backup.LastSuccess)).Append(D("Rozmiar kopii (B)", backup.Bytes)).Append(D("Błąd kopii", backup.Error ?? "brak")).Append("</dl></section>");
            }
            body.Append("<p>Panel nie pokazuje prywatnych danych czytelników ani sekretów i nie pozwala modyfikować konfiguracji. Usuwanie danych jest odrębną, zabezpieczoną operacją.</p>");
            return Html("Podgląd", body.ToString());
        }).RequireAuthorization(new Microsoft.AspNetCore.Authorization.AuthorizeAttribute { AuthenticationSchemes = Scheme }).RequireRateLimiting("operator-read");
    }
}
