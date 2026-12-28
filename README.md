# Telegram Lead Hunter

Telegram Lead Hunter is a local .NET 10 worker that monitors selected Telegram groups and channels for purchase inquiries and sends matching leads to a private Telegram chat.

It uses the **Telegram MTProto API** to read incoming messages and the **Telegram Bot API** to deliver alerts. The listener does not post, forward, edit, react, join, or otherwise modify Telegram chats.

> [!IMPORTANT]
> Keep API credentials, bot tokens, phone numbers, and the generated Telegram session private. This application should only be used in chats and with accounts you are authorized to monitor.

## Features

- Monitors only explicitly allowed chat IDs
- Scans new messages with configurable product, intent, and noise keywords
- Supports Persian and English text normalization
- Sends plain-text alerts to one private chat
- Deduplicates repeated or reposted messages
- Automatically reconnects after Telegram or network interruptions
- Honors Telegram flood-wait limits
- Includes a chat-list command for discovering target IDs
- Keeps credentials out of source control through `.env`, local JSON, and environment variables

## Alert format

Each alert contains:

- Lead score
- Source chat title
- Sender name or username
- Matched keywords
- Message text
- Public message link when available

Messages are limited to 1,800 characters in alerts and Bot API payloads are limited to 3,900 characters.

## How it works

1. The application authenticates a Telegram user account.
2. `TelegramListenerService` loads all available dialogs and listens for new message updates.
3. `LeadScoringService` checks whether the message belongs to an allowed chat and calculates a score.
4. `DeduplicationService` hashes normalized message text and suppresses duplicate alerts for the configured TTL.
5. `AlertBotService` sends an approved alert to the configured private Bot API chat.
6. Flood waits and connection failures trigger a bounded reconnect retry.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A Telegram account with access to the monitored chats
- Telegram API credentials from [my.telegram.org](https://my.telegram.org/apps)
- A Telegram bot created with [@BotFather](https://t.me/BotFather)
- The numeric private chat ID for the bot alert destination

Open the bot in Telegram and send `/start` before running the application.

## Quick start

From the repository root:

```powershell
dotnet restore .\TelegramLeadHunter.slnx
dotnet run --project .\TelegramLeadHunter\TelegramLeadHunter.csproj -- --list-chats
```

The list command authenticates, then prints active groups and channels as tab-separated values:

```text
ChatId  Title  Username
-1001234567890  Example Group
-1009876543210  Example Channel  example_channel
```

Next, create `TelegramLeadHunter/appsettings.Local.json`:

```json
{
  "Hunter": {
    "Telegram": {
      "ApiId": 12345678,
      "ApiHash": "your-api-hash",
      "PhoneNumber": "+10000000000",
      "TwoFactorPassword": "",
      "SessionPath": "telegram.session"
    },
    "AlertBot": {
      "BotToken": "123456789:replace-with-your-bot-token",
      "AlertChatId": 123456789
    },
    "Scope": {
      "AllowedChatIds": [
        -1001234567890,
        -1009876543210
      ],
      "FolderNameHint": ""
    },
    "Scoring": {
      "RulesPath": "Config/rules.json"
    },
    "Deduplication": {
      "TtlMinutes": 0
    }
  }
}
```

Start the listener:

```powershell
dotnet run --project .\TelegramLeadHunter\TelegramLeadHunter.csproj
```

On its first run, enter the Telegram login code when prompted. If 2FA is enabled, enter the 2FA password.

The authorized WTelegram session is saved to `telegram.session` by default. Reusing this file avoids repeated login prompts. It is sensitive authentication state and is ignored by Git.

## Configuration

Configuration sources, in ascending override order, are:

1. `appsettings.json`
2. `appsettings.Local.json`
3. `.env`
4. Operating-system environment variables
5. Command-line arguments

Later sources override earlier sources.

### `.env`

Create `.env` in the repository root or project directory:

```dotenv
Hunter__Telegram__ApiId=12345678
Hunter__Telegram__ApiHash=replace-with-your-api-hash
Hunter__Telegram__PhoneNumber=+10000000000
Hunter__Telegram__TwoFactorPassword=
Hunter__Telegram__SessionPath=telegram.session
Hunter__AlertBot__BotToken=123456789:replace-with-your-bot-token
Hunter__AlertBot__AlertChatId=123456789
Hunter__Scope__AllowedChatIds__0=-1001234567890
Hunter__Scope__AllowedChatIds__1=-1009876543210
```

Use double underscores (`__`) between configuration sections.
The repository includes a minimal [.env.example](./.env.example) containing the required Telegram and alert-bot keys.
Run `dotnet run --project TelegramLeadHunter -- --check-config` to verify that configuration is loaded without starting Telegram or calling the Bot API.

### Configuration keys

| Key | Type | Required | Description |
|---|---:|---:|---|
| `Hunter:Telegram:ApiId` | integer | Yes | Telegram application ID |
| `Hunter:Telegram:ApiHash` | string | Yes | Telegram application hash |
| `Hunter:Telegram:PhoneNumber` | string | Yes | Account phone number in international format |
| `Hunter:Telegram:TwoFactorPassword` | string | No | 2FA password; omitted or empty prompts interactively |
| `Hunter:Telegram:SessionPath` | string | No | WTelegram session file path; defaults to `telegram.session` |
| `Hunter:AlertBot:BotToken` | string | Yes | BotFather bot token |
| `Hunter:AlertBot:AlertChatId` | integer | Yes | Positive numeric private chat ID |
| `Hunter:Scope:AllowedChatIds` | integer array | Yes | Exact chat IDs that may be monitored |
| `Hunter:Scope:FolderNameHint` | string | No | Reserved; not currently used for live filtering |
| `Hunter:Scoring:RulesPath` | string | Yes | Rules JSON path relative to the project content root |
| `Hunter:Deduplication:TtlMinutes` | integer | No | Positive override TTL; zero uses the rules file TTL |

## Scoring rules

Rules are stored in [`TelegramLeadHunter/Config/rules.json`](TelegramLeadHunter/Config/rules.json).

```json
{
  "keywordWeights": {
    "DL380": 5,
    "Cisco": 4
  },
  "negativeKeywords": {
    "laptop": 8,
    "keyboard": 6
  },
  "intentKeywords": {
    "WTB": 4,
    "needed": 3
  },
  "threshold": 5,
  "deduplicationTtlMinutes": 1440
}
```

- Product keywords add to the score.
- Intent keywords add to the score.
- Negative keywords subtract from the score.
- A lead is emitted only when the final score reaches `threshold`.
- Matching is case-insensitive after Unicode normalization.
- Deduplication is based on normalized message text, not chat or sender.
- Default deduplication TTL is 1,440 minutes (24 hours).

Set `Hunter:Deduplication:TtlMinutes` to a positive value to override the rules file. A value of `0` uses `deduplicationTtlMinutes`.

## Discovering private alert chat IDs

For a private chat with a bot:

1. Start the bot and send `/start`.
2. Open `https://api.telegram.org/bot<YOUR_BOT_TOKEN>/getUpdates`.
3. Find `message.chat.id` in the JSON response.
4. Use that positive chat ID for `Hunter:AlertBot:AlertChatId`.

Do not remove the bot token from the URL when opening it publicly; use it only on a trusted machine or browser session.

## Read-only guarantees

The application:

- Uses dialog reads only for chat discovery and update-manager metadata
- Registers handlers for incoming message updates
- Sends alerts only through the configured Bot API private chat
- Does not send messages with the MTProto user account
- Does not join, leave, reply, forward, react, edit, or delete content

Telegram folders are **not** used to filter live updates. `FolderNameHint` is reserved and live monitoring depends entirely on `AllowedChatIds`.

## Running in production

Build a release binary:

```powershell
dotnet publish .\TelegramLeadHunter\TelegramLeadHunter.csproj -c Release -o .\publish
.\publish\TelegramLeadHunter.exe
```

Run it in a service or process manager for unattended operation. Stop the process with Ctrl+C or its normal service-stop mechanism.

For reliable recovery:

- Preserve the session file across restarts
- Preserve local configuration outside the build output
- Use local disk storage for `.env` or `appsettings.Local.json`
- Monitor application logs
- Restrict operating-system access to the session and credential files

## Troubleshooting

### Startup reports that allowed chat IDs are missing

Run `--list-chats`, copy the exact `ChatId` values, and add them to `Hunter:Scope:AllowedChatIds`.

### Startup reports missing Telegram credentials

Configure `ApiId`, `ApiHash`, and `PhoneNumber` through `appsettings.Local.json`, `.env`, or environment variables.

### Startup reports missing or invalid alert configuration

Configure `BotToken` and use a positive numeric private `AlertChatId`. Negative IDs represent groups or channels and are intentionally rejected.

### Login code or 2FA password keeps being requested

Ensure `SessionPath` is writable and preserved between restarts. Remove only the session file if you intentionally want to reauthenticate.

### The listener starts but sends no alerts

- Verify the chat ID is present in `AllowedChatIds`
- Lower or adjust `threshold`
- Check product and intent keyword matches
- Confirm negative keywords are not canceling the score
- Verify `/start` was sent to the alert bot
- Check the log for Bot API or network errors

### Telegram returns a flood wait

This is handled automatically. The application waits for the returned duration, with a maximum configured wait of 15 minutes, and reconnects afterward.

## Repository layout

```text
.
├── NuGet.config
├── TelegramLeadHunter.slnx
└── TelegramLeadHunter/
    ├── Config/
    │   ├── HunterOptions.cs
    │   └── rules.json
    ├── Services/
    │   ├── AlertBotService.cs
    │   ├── ChatListCommand.cs
    │   ├── DeduplicationService.cs
    │   ├── LeadScoringService.cs
    │   ├── TelegramClientFactory.cs
    │   └── TelegramListenerService.cs
    ├── appsettings.Example.json
    ├── appsettings.json
    ├── Program.cs
    └── TelegramLeadHunter.csproj
```
