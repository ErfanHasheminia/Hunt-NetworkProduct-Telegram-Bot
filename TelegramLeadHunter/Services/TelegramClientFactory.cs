using Microsoft.Extensions.Logging;
using TelegramLeadHunter.Config;
using TL;

namespace TelegramLeadHunter.Services;

public sealed class TelegramClientFactory(HunterOptions options, ILogger<TelegramClientFactory> logger)
{
    public WTelegram.Client Create()
    {
        var telegram = options.Telegram;
        if (telegram.ApiId <= 0 || string.IsNullOrWhiteSpace(telegram.ApiHash) ||
            string.IsNullOrWhiteSpace(telegram.PhoneNumber))
            throw new InvalidOperationException("Hunter:Telegram:ApiId, ApiHash, and PhoneNumber must be configured.");

        var sessionPath = Path.GetFullPath(telegram.SessionPath);
        Directory.CreateDirectory(Path.GetDirectoryName(sessionPath)!);

        WTelegram.Helpers.Log = (level, message) =>
        {
            if (level >= 3)
                logger.LogError("WTelegram: {Message}", message);
            else if (level == 2)
                logger.LogWarning("WTelegram: {Message}", message);
            else
                logger.LogDebug("WTelegram: {Message}", message);
        };

        return new WTelegram.Client(key => key switch
        {
            "api_id" => telegram.ApiId.ToString(),
            "api_hash" => telegram.ApiHash,
            "phone_number" => telegram.PhoneNumber,
            "password" => string.IsNullOrEmpty(telegram.TwoFactorPassword)
                ? Prompt("Telegram 2FA password")
                : telegram.TwoFactorPassword,
            "verification_code" => Prompt("Telegram login code"),
            "session_pathname" => sessionPath,
            _ => null
        });
    }

    public static async Task<User> LoginAsync(WTelegram.Client client)
    {
        return await client.LoginUserIfNeeded();
    }

    private static string Prompt(string label)
    {
        Console.Write($"{label}: ");
        return Console.ReadLine() ?? throw new InvalidOperationException($"{label} was not provided.");
    }
}
