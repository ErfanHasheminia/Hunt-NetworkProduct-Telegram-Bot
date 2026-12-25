using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using TelegramLeadHunter.Config;
using TL;

namespace TelegramLeadHunter.Services;

public sealed record LeadScore(int Score, IReadOnlyList<string> MatchedKeywords);

public sealed class LeadScoringService(HunterOptions options, IHostEnvironment environment)
{
    private readonly ScoringRules _rules = LoadRules(options.Scoring.RulesPath, environment.ContentRootPath);

    public bool IsInScope(long chatId) =>
        options.Scope.AllowedChatIds.Count > 0 && options.Scope.AllowedChatIds.Contains(chatId);

    public LeadScore Score(string message)
    {
        var normalized = Normalize(message);
        var score = 0;
        var matched = new List<string>();
        AddMatches(_rules.KeywordWeights, 1);
        AddMatches(_rules.IntentKeywords, 1);
        AddMatches(_rules.NegativeKeywords, -1);
        return new LeadScore(score, matched);

        void AddMatches(Dictionary<string, int> entries, int sign)
        {
            foreach (var (keyword, weight) in entries)
            {
                if (!normalized.Contains(Normalize(keyword), StringComparison.Ordinal))
                    continue;

                score += sign * weight;
                matched.Add(keyword);
            }
        }
    }

    public bool MeetsThreshold(LeadScore score) => score.Score >= _rules.Threshold;
    public int EffectiveDeduplicationTtlMinutes =>
        options.Deduplication.TtlMinutes > 0 ? options.Deduplication.TtlMinutes : _rules.DeduplicationTtlMinutes;

    public static string Normalize(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormKC)
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Replace('\u200c', ' ')
            .Replace('\u0640', ' ')
            .ToLowerInvariant();
        return string.Join(' ', normalized.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    public static long? ChatId(Peer? peer) => peer switch
    {
        PeerChannel channel => channel.channel_id,
        PeerChat chat => chat.chat_id,
        _ => null
    };

    public static string ChatTitle(WTelegram.UpdateManager? manager, Peer? peer)
    {
        var chat = peer is null ? null : manager?.UserOrChat(peer);
        return chat switch
        {
            ChatBase group => group.Title ?? $"Chat {group.ID}",
            _ => "Unknown chat"
        };
    }

    private static ScoringRules LoadRules(string path, string contentRoot)
    {
        var fullPath = Path.GetFullPath(path, contentRoot);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Scoring rules file not found: {fullPath}", fullPath);

        var rules = JsonSerializer.Deserialize<ScoringRules>(File.ReadAllText(fullPath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (rules is null || rules.Threshold < 0 || rules.DeduplicationTtlMinutes <= 0)
            throw new InvalidDataException($"Scoring rules file has invalid threshold or deduplication TTL: {fullPath}");
        return rules;
    }
}
