using Microsoft.Extensions.Logging;
using TelegramLeadHunter.Config;
using TL;

namespace TelegramLeadHunter.Services;

public static class ChatListCommand
{
    public static async Task RunAsync(HunterOptions options, ILogger<TelegramClientFactory> logger, CancellationToken cancellationToken)
    {
        var factory = new TelegramClientFactory(options, logger);
        using var client = factory.Create();
        await TelegramClientFactory.LoginAsync(client);
        cancellationToken.ThrowIfCancellationRequested();

        var dialogs = await client.Messages_GetAllDialogs();

        Console.WriteLine("ChatId\tTitle\tUsername");
        foreach (var chat in dialogs.chats.Values.Where(chat => chat.IsActive).OrderBy(chat => chat.Title))
        {
            var username = chat is Channel channel ? channel.username : "";
            Console.WriteLine($"{chat.ID}\t{chat.Title}\t{username}");
        }
        logger.LogInformation("Listed {ChatCount} active groups and channels.", dialogs.chats.Count);
    }
}
