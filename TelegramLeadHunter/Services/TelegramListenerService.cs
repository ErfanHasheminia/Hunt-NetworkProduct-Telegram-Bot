using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TelegramLeadHunter.Config;
using TL;

namespace TelegramLeadHunter.Services;

public sealed class TelegramListenerService(
    TelegramClientFactory clientFactory,
    LeadScoringService scoring,
    DeduplicationService deduplication,
    AlertBotService alertBot,
    HunterOptions options,
    ILogger<TelegramListenerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Scope.AllowedChatIds.Count == 0)
            throw new InvalidOperationException("Set Hunter:Scope:AllowedChatIds using --list-chats output before monitoring.");
        if (options.AlertBot.AlertChatId <= 0 || string.IsNullOrWhiteSpace(options.AlertBot.BotToken))
            throw new InvalidOperationException("A BotToken and positive private AlertChatId are required.");

        var retry = TimeSpan.FromSeconds(5);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var client = clientFactory.Create();
                await TelegramClientFactory.LoginAsync(client);
                WTelegram.UpdateManager? manager = null;
                manager = client.WithUpdateManager(update => HandleUpdateAsync(update, manager, stoppingToken));
                var disconnected = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
                client.OnOther += other =>
                {
                    if (other is ReactorError reactorError)
                    {
                        logger.LogError(reactorError.Exception, "WTelegram connection reactor failed.");
                        disconnected.TrySetResult(reactorError.Exception);
                    }
                    return Task.CompletedTask;
                };

                var dialogs = await client.Messages_GetAllDialogs();
                await manager.LoadDialogs(dialogs, fullLoadNewChans: false);
                logger.LogInformation("Monitoring {Count} allowed chats as {Account}.",
                    options.Scope.AllowedChatIds.Count, client.User?.username ?? client.User?.first_name ?? "Telegram user");

                var shutdown = Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
                if (await Task.WhenAny(disconnected.Task, shutdown) == disconnected.Task)
                    throw new IOException("Telegram connection reactor failed.", await disconnected.Task);
                await shutdown;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                var wait = FloodWait(ex) ?? retry;
                logger.LogError(ex, "Telegram listener disconnected; reconnecting in {Delay}.", wait);
                try
                {
                    await Task.Delay(wait, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                retry = TimeSpan.FromSeconds(Math.Min(retry.TotalSeconds * 2, 60));
            }
        }
    }

    private async Task HandleUpdateAsync(Update update, WTelegram.UpdateManager? manager, CancellationToken cancellationToken)
    {
        var messageBase = update switch
        {
            UpdateNewChannelMessage channelMessage => channelMessage.message,
            UpdateNewMessage newMessage => newMessage.message,
            _ => null
        };
        if (messageBase is not Message message)
            return;

        var chatId = LeadScoringService.ChatId(message.peer_id);
        if (chatId is null || !scoring.IsInScope(chatId.Value) || string.IsNullOrWhiteSpace(message.message))
            return;

        var result = scoring.Score(message.message);
        if (!scoring.MeetsThreshold(result) ||
            deduplication.IsDuplicate(message.message))
            return;

        var chatTitle = LeadScoringService.ChatTitle(manager, message.peer_id);
        var sender = SenderName(manager, message);
        var link = MessageLink(manager, message);
        var body = message.message.Length > 1800 ? message.message[..1800] + "…" : message.message;
        var alert = $"Lead score: {result.Score}\nChat: {chatTitle}\nSender: {sender}\n" +
                    $"Matched: {string.Join(", ", result.MatchedKeywords)}\nMessage: {body}\nLink: {link}";
        await alertBot.SendAsync(alert, cancellationToken);
        deduplication.TryAdd(message.message, TimeSpan.FromMinutes(scoring.EffectiveDeduplicationTtlMinutes));
        logger.LogInformation("Sent lead alert from chat {ChatId}, message {MessageId}, score {Score}.",
            chatId, message.id, result.Score);
    }

    private static string SenderName(WTelegram.UpdateManager? manager, Message message)
    {
        if (message.from_id is PeerUser peer && manager?.Users.TryGetValue(peer.user_id, out var user) == true)
        {
            var name = $"{user.first_name} {user.last_name}".Trim();
            return string.IsNullOrWhiteSpace(user.username) ? name : $"{name} (@{user.username})";
        }
        return string.IsNullOrWhiteSpace(message.post_author) ? "Unknown sender" : message.post_author;
    }

    private static string MessageLink(WTelegram.UpdateManager? manager, Message message)
    {
        if (message.peer_id is PeerChannel peer && manager?.Chats.TryGetValue(peer.channel_id, out var chat) == true)
        {
            if (chat is Channel channel && !string.IsNullOrWhiteSpace(channel.username))
                return $"https://t.me/{channel.username}/{message.id}";
            return $"https://t.me/c/{peer.channel_id}/{message.id}";
        }
        return "unavailable";
    }

    private static TimeSpan? FloodWait(Exception exception)
    {
        var match = Regex.Match(exception.Message, @"FLOOD_WAIT_(\d+)", RegexOptions.IgnoreCase);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var seconds))
            return null;
        return TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 900));
    }
}
