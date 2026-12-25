namespace TelegramLeadHunter.Config;

public sealed class HunterOptions
{
    public TelegramOptions Telegram { get; set; } = new();
    public AlertBotOptions AlertBot { get; set; } = new();
    public ScopeOptions Scope { get; set; } = new();
    public ScoringOptions Scoring { get; set; } = new();
    public DeduplicationOptions Deduplication { get; set; } = new();
}

public sealed class TelegramOptions
{
    public int ApiId { get; set; }
    public string ApiHash { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string TwoFactorPassword { get; set; } = "";
    public string SessionPath { get; set; } = "telegram.session";
}

public sealed class AlertBotOptions
{
    public string BotToken { get; set; } = "";
    public long AlertChatId { get; set; }
}

public sealed class ScopeOptions
{
    public List<long> AllowedChatIds { get; set; } = [];
    public string? FolderNameHint { get; set; }
}

public sealed class ScoringOptions
{
    public string RulesPath { get; set; } = "Config/rules.json";
}

public sealed class DeduplicationOptions
{
    public int TtlMinutes { get; set; }
}

public sealed class ScoringRules
{
    public Dictionary<string, int> KeywordWeights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> NegativeKeywords { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> IntentKeywords { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int Threshold { get; set; } = 1;
    public int DeduplicationTtlMinutes { get; set; } = 1440;
}
