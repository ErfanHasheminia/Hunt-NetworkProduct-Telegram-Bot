using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TelegramLeadHunter.Config;
using TelegramLeadHunter.Services;

var contentRoot = FindProjectDirectory();
var configurationArgs = args.Where(argument => !string.Equals(argument, "--list-chats", StringComparison.OrdinalIgnoreCase)).ToArray();
DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
DotEnv.Load(Path.Combine(contentRoot, ".env"));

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

if (args.Contains("--list-chats", StringComparer.OrdinalIgnoreCase))
{
    using var host = builder.Build();
    var options = host.Services.GetRequiredService<HunterOptions>();
    var logger = host.Services.GetRequiredService<ILogger<TelegramClientFactory>>();
    await ChatListCommand.RunAsync(options, logger, CancellationToken.None);
    return;
}

await builder.Build().RunAsync();

static string FindProjectDirectory()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "TelegramLeadHunter.csproj")))
            return directory.FullName;
    return Directory.GetCurrentDirectory();
}

internal static class DotEnv
{
    public static void Load(string path)
    {
        if (!File.Exists(path))
            return;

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
    }
}
