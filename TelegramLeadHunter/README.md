# TelegramLeadHunter

A local-first, read-only MTProto listener for enterprise server, storage, and networking purchase inquiries. The user account only reads dialog metadata and incoming message updates. Alerts are sent through the Bot API to one configured private chat; no MTProto write operations are used.

## Requirements

- .NET 10 SDK (or change `TargetFramework` to another installed SDK-supported target).
- Telegram API ID and hash from [my.telegram.org](https://my.telegram.org/apps).
- A Telegram bot token and the numeric ID of your private chat with that bot. Open the bot and send `/start` first.

## Setup and run

From the repository root:

```powershell
dotnet restore .\TelegramLeadHunter.slnx
dotnet run --project .\TelegramLeadHunter\TelegramLeadHunter.csproj -- --list-chats
dotnet run --project .\TelegramLeadHunter\TelegramLeadHunter.csproj
```

```bash
dotnet restore ./TelegramLeadHunter.slnx
dotnet run --project ./TelegramLeadHunter/TelegramLeadHunter.csproj -- --list-chats
dotnet run --project ./TelegramLeadHunter/TelegramLeadHunter.csproj
```

The first run asks for the Telegram login code; if 2FA is enabled and no password is configured, it asks for the 2FA password. WTelegramClient saves the authorized session at `SessionPath`, so later starts reuse it. Keep that session file private and do not share it.

The list command authenticates and prints each active group/channel ID and title. Copy the target IDs into `Hunter:Scope:AllowedChatIds` in `appsettings.Local.json` (recommended), then start normally. An empty allowlist intentionally stops the listener.

## Configuration and secrets

Configuration is loaded from `appsettings.json`, optional `appsettings.Local.json`, `.env`, then environment variables (environment overrides file values). Local secrets are excluded by `.gitignore`.

For `.env`, use:

```dotenv
Hunter__Telegram__ApiId=123456
Hunter__Telegram__ApiHash=your_api_hash
Hunter__Telegram__PhoneNumber=+10000000000
Hunter__Telegram__TwoFactorPassword=
Hunter__Telegram__SessionPath=telegram.session
Hunter__AlertBot__BotToken=123456:your_bot_token
Hunter__AlertBot__AlertChatId=123456789
Hunter__Scope__AllowedChatIds__0=1234567890
```

`Telegram:ApiId`, `ApiHash`, and `PhoneNumber`, `AlertBot:BotToken`, and a positive private `AlertChatId` must be set. A positive alert chat ID is required so alerts cannot be configured to a group/channel. Keep `appsettings.json` free of real credentials.

## Scoring and read-only behavior

Edit `Config/rules.json` to adjust positive product terms, intent terms, consumer/noise penalties, score threshold, and cross-chat deduplication TTL. Set `Hunter:Deduplication:TtlMinutes` to a positive number to override the rules file TTL; zero uses the rules value.

The monitor only registers handlers for new message updates and performs dialog reads for list/metadata. It never sends, forwards, replies, edits, reacts to, or joins monitored chats. The only write operation is Bot API `sendMessage` addressed to the configured private `AlertChatId`. Message content is sent as plain text without Markdown parsing.

`FolderNameHint` is reserved for folder-aware filtering; this build scopes strictly by exported `AllowedChatIds`, because Telegram's folder titles are not included in the live message update metadata.
