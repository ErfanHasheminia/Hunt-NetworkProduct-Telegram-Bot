using System.Net.Http.Json;
using System.Text.Json;
using TelegramLeadHunter.Config;

namespace TelegramLeadHunter.Services;

public sealed class AlertBotService(HttpClient httpClient, HunterOptions options)
{
    public async Task SendAsync(string text, CancellationToken cancellationToken)
    {
        var bot = options.AlertBot;
        if (string.IsNullOrWhiteSpace(bot.BotToken) || bot.AlertChatId <= 0)
            throw new InvalidOperationException("Configure a BotToken and positive private AlertChatId before starting the listener.");

        var payload = new
        {
            chat_id = bot.AlertChatId,
            text = text.Length > 3900 ? text[..3900] : text,
            disable_web_page_preview = true
        };
        var url = $"https://api.telegram.org/bot{bot.BotToken}/sendMessage";
        using var response = await httpClient.PostAsJsonAsync(url, payload, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        response.EnsureSuccessStatusCode();

        using var json = JsonDocument.Parse(responseBody);
        if (!json.RootElement.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
            throw new HttpRequestException($"Telegram Bot API rejected the alert: {responseBody}");
    }
}
