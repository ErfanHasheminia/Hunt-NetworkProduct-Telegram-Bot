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

        Console.WriteLine("ChatId\tTitle\tType\tCanSendMessage");
        foreach (var chat in dialogs.chats.Values.Where(chat => chat.IsActive).OrderBy(chat => chat.Title))
        {
            Console.WriteLine($"{chat.ID}\t{chat.Title}\t{GetChatType(chat)}\t{GetCanSendMessage(chat)}");
        }
        logger.LogInformation("Listed {ChatCount} active groups and channels.", dialogs.chats.Count);
    }

    private static string GetChatType(ChatBase chat) => chat switch
    {
        Chat => "Group",
        Channel channel when channel.flags.HasFlag(Channel.Flags.broadcast) => "Channel",
        Channel channel when channel.flags.HasFlag(Channel.Flags.megagroup) => "Supergroup",
        _ => "Unknown"
    };

    private static string GetCanSendMessage(ChatBase chat) => chat switch
    {
        Chat group => GetCanSendMessage(group),
        Channel channel when channel.flags.HasFlag(Channel.Flags.broadcast) => GetCanSendToChannel(channel),
        Channel channel when channel.flags.HasFlag(Channel.Flags.megagroup) => GetCanSendToSupergroup(channel),
        _ => "Unknown"
    };

    private static string GetCanSendMessage(Chat group)
    {
        if (group.flags.HasFlag(Chat.Flags.left) || group.flags.HasFlag(Chat.Flags.deactivated))
            return "No";

        if (group.flags.HasFlag(Chat.Flags.has_default_banned_rights) && group.default_banned_rights is null)
            return "Unknown";

        return group.default_banned_rights?.flags.HasFlag(ChatBannedRights.Flags.send_messages) == true
            ? "No"
            : "Yes";
    }

    private static string GetCanSendToChannel(Channel channel) =>
        channel.flags.HasFlag(Channel.Flags.creator) ||
        channel.admin_rights?.flags.HasFlag(ChatAdminRights.Flags.post_messages) == true
            ? "Yes"
            : "No";

    private static string GetCanSendToSupergroup(Channel channel)
    {
        if (channel.flags.HasFlag(Channel.Flags.left))
            return "No";

        if (channel.flags.HasFlag(Channel.Flags.creator) ||
            channel.admin_rights?.flags.HasFlag(ChatAdminRights.Flags.post_messages) == true)
            return "Yes";

        if (channel.flags.HasFlag(Channel.Flags.has_default_banned_rights) && channel.default_banned_rights is null ||
            channel.flags.HasFlag(Channel.Flags.has_banned_rights) && channel.banned_rights is null)
            return "Unknown";

        return channel.default_banned_rights?.flags.HasFlag(ChatBannedRights.Flags.send_messages) == true ||
            channel.banned_rights?.flags.HasFlag(ChatBannedRights.Flags.send_messages) == true
                ? "No"
                : "Yes";
    }
}
