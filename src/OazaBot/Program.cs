using Microsoft.AspNetCore.DataProtection;
using Discord;
using Discord.WebSocket;
using OazaBot.Infrastructure;
using OazaBot.Infrastructure.ExternalServices.Books;
using OazaBot.Features.AutoThreads;
using OazaBot.Hosting;
using OazaBot.Web.Documentation;
using OazaBot.Web.Operator;
using OazaBot.Features.Newsletter;
using OazaBot.DiscordTransport.Interactions;
using OazaBot.Infrastructure.Persistence;
using OazaBot.Infrastructure.Backups;

if (args.Length > 0 && args[0] == "--restore-backup")
{
    if (args.Length != 2)
        throw new ArgumentException("Usage: OazaBot --restore-backup <private backup file>");
    var restoreConfig = WebApplication.CreateBuilder(Array.Empty<string>()).Configuration;
    if (!ulong.TryParse(restoreConfig["Storage:RestoreGuildId"], out var destination) || destination == 0)
        throw new InvalidOperationException("Set Storage__RestoreGuildId explicitly.");
    var restoreConnection = restoreConfig.GetConnectionString("OazaBot");
    if (string.IsNullOrWhiteSpace(restoreConnection))
        throw new InvalidOperationException("Set ConnectionStrings__OazaBot.");
    await using var input = File.OpenRead(args[1]);
    var backup = await System.Text.Json.JsonSerializer.DeserializeAsync<CommunityBackup>(input) ?? throw new InvalidDataException("Invalid backup file.");
    var ledgerPath = restoreConfig["Storage:ErasureLedgerPath"];
    if (string.IsNullOrWhiteSpace(ledgerPath) || !Path.IsPathFullyQualified(ledgerPath) || !Directory.Exists(ledgerPath))
        throw new InvalidOperationException("Set Storage__ErasureLedgerPath to the intact independent erasure ledger before restore.");
    var ledger = new ErasureLedger(ledgerPath);
    backup = ledger.SanitizeBackup(backup);
    new PostgresCommunityPersistence(restoreConnection, destination, true).Restore(backup);
    Console.WriteLine("Backup restored to empty PostgreSQL guild scope. No bot session started.");
    return;
}
var builder = WebApplication.CreateBuilder(args);
var token = builder.Configuration["Discord:Token"];
if (string.IsNullOrWhiteSpace(token))
    throw new InvalidOperationException("Set Discord__Token or Discord:Token in user secrets.");
if (!ulong.TryParse(builder.Configuration["Discord:GuildId"], out var guildId) || guildId == 0)
    throw new InvalidOperationException("Set Discord__GuildId to the Discord server ID.");
builder.Services.AddSingleton(new BotSettings(token, guildId));
builder.Services.AddSingleton(new DiscordSocketClient(new DiscordSocketConfig
{
    GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMessages,
    MessageCacheSize = 0
}));
builder.Services.AddHttpClient("book-catalog", c => { c.Timeout = TimeSpan.FromSeconds(15); c.MaxResponseContentBufferSize = 4 * 1024 * 1024; c.DefaultRequestHeaders.UserAgent.ParseAdd("OazaBot/0.3"); })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<IBookMetadataProvider, GoogleBooksProvider>();
builder.Services.AddSingleton<IBookMetadataProvider, OpenLibraryProvider>();
builder.Services.AddSingleton<BookCatalog>();
builder.Services.AddSingleton<ContestCatalog>();
builder.Services.AddSingleton<BingoGraphic>();
builder.Services.AddSingleton<GuildRuntimeRegistry>();
builder.Services.AddSingleton<InteractionDispatcher>();
builder.Services.AddSingleton(sp => ErasureLedger.FromConfiguration(builder.Environment.ContentRootPath, builder.Configuration["Storage:ErasureLedgerPath"], builder.Configuration.GetValue<bool>("Storage:ErasureLedgerVerified")));
builder.Services.AddSingleton<BackupDiagnostics>();
builder.Services.AddHostedService<DiscordBotService>();
builder.Services.AddHostedService<StorageBackupService>();
OperatorDashboard.Configure(builder.Services);
NewsletterWeb.Configure(builder.Services, builder.Configuration);
string? privateRoot = null;
try { privateRoot = PrivateStoragePaths.ExistingPrivateRoot(builder.Environment.ContentRootPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
if (privateRoot is not null)
{
    try
    {
        var keys = PrivateStoragePaths.BackupDirectory(builder.Environment.ContentRootPath, Path.Combine(privateRoot, "keys"))!;
        Directory.CreateDirectory(keys);
        builder.Services.AddDataProtection().SetApplicationName("OazaBot").PersistKeysToFileSystem(new DirectoryInfo(keys));
    }
    catch (ArgumentException) { }
    catch (IOException) {/* Default ephemeral/provider-managed keys remain available. */}
    catch (UnauthorizedAccessException) { }
}
var app = builder.Build();
NewsletterWeb.UseSecurity(app);
OperatorDashboard.Map(app);
NewsletterWeb.Map(app);
DocumentationSite.Map(app);
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (DiscordSocketClient client, GuildRuntimeRegistry registry, CancellationToken ct) =>
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(4));
    bool ready = false;
    try
    {
        ready = await registry.ReadyAsync(client, timeout.Token);
    }
    catch (OperationCanceledException) { }
    return ready ? Results.Ok(new
    {
        status = "ready"
    }) : Results.Json(new
    {
        status = "not-ready"
    }, statusCode: 503);
});
// Detailed counters are disabled unless an operator configures a secret.
app.MapGet("/health/metrics", (HttpContext context, InteractionDispatcher dispatcher, IConfiguration config) =>
{
    var secret = config["Monitoring:Key"];
    var supplied = context.Request.Headers["X-Monitoring-Key"].ToString();
    if (string.IsNullOrEmpty(secret) || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(secret), System.Text.Encoding.UTF8.GetBytes(supplied)))
        return Results.NotFound();
    using var process = System.Diagnostics.Process.GetCurrentProcess();
    return Results.Ok(new
    {
        interactions = dispatcher.Snapshot(),
        deferredAck = InteractionTelemetry.Snapshot(),
        memoryBytes = process.WorkingSet64,
        managedBytes = GC.GetTotalMemory(false),
        cpuSeconds = process.TotalProcessorTime.TotalSeconds,
        threads = process.Threads.Count
    });
});
app.Run();
