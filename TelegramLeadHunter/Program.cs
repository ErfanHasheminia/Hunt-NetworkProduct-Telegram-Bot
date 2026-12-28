using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TelegramLeadHunter.Config;
using TelegramLeadHunter.Services;

var contentRoot = FindProjectDirectory();
var configurationArgs = args.Where(argument =>
    !string.Equals(argument, "--list-chats", StringComparison.OrdinalIgnoreCase) &&
    !string.Equals(argument, "--check-config", StringComparison.OrdinalIgnoreCase)).ToArray();
var envFileFound = DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
envFileFound |= DotEnv.Load(Path.Combine(contentRoot, ".env"));

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = configurationArgs,
    ContentRootPath = contentRoot
});
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(configurationArgs);
builder.Services.Configure<HunterOptions>(builder.Configuration.GetSection("Hunter"));
builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<HunterOptions>>().Value;
    return options;
});
builder.Services.AddSingleton<TelegramClientFactory>();
builder.Services.AddSingleton<LeadScoringService>();
builder.Services.AddSingleton<DeduplicationService>();
builder.Services.AddHttpClient<AlertBotService>();
builder.Services.AddHostedService<TelegramListenerService>();

using var host = builder.Build();
var options = host.Services.GetRequiredService<HunterOptions>();
var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("StartupConfiguration");
LogConfigurationDiagnostic(logger, options, envFileFound);

if (args.Contains("--check-config", StringComparer.OrdinalIgnoreCase))
    return;

if (args.Contains("--list-chats", StringComparer.OrdinalIgnoreCase))
{
    var chatListLogger = host.Services.GetRequiredService<ILogger<TelegramClientFactory>>();
    await ChatListCommand.RunAsync(options, chatListLogger, CancellationToken.None);
    return;
}

await host.RunAsync();

static void LogConfigurationDiagnostic(ILogger logger, HunterOptions options, bool envFileFound)
{
    var apiHash = options.Telegram.ApiHash;
    var botToken = options.AlertBot.BotToken;
    var alertChatId = options.AlertBot.AlertChatId;

    logger.LogInformation(
        "Configuration loaded: EnvFileFound={EnvFileFound}, ApiId={ApiId}, ApiHash={ApiHash}, " +
        "BotToken={BotToken}, AlertChatId={AlertChatId}.",
        envFileFound,
        options.Telegram.ApiId > 0 ? "set" : "missing",
        string.IsNullOrWhiteSpace(apiHash) ? "len:0" : $"len:{apiHash.Length}",
        string.IsNullOrWhiteSpace(botToken) ? "missing" : "set",
        alertChatId > 0 ? alertChatId : "missing/invalid");
}

static string FindProjectDirectory()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "TelegramLeadHunter.csproj")))
            return directory.FullName;
    return Directory.GetCurrentDirectory();
}

internal static class DotEnv
{
    public static bool Load(string path)
    {
        if (!File.Exists(path))
            return false;

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;

            var separator = line.IndexOf('=');
            if (separator <= 0)
                continue;

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim().Trim('"', '\'');
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, value);
        }

        return true;
    }
}
