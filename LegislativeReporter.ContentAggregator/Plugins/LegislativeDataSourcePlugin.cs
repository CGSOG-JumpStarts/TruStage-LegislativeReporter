using LegislativeReporter.Common.Models;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.SemanticKernel;

namespace LegislativeReporter.ContentAggregator.Plugins;

public class LegislativeDataSourcePlugin
{
    [KernelFunction, Description("Gets the official legislative source URLs for a given state or jurisdiction key (e.g., oregon, california).")]
    public async Task<List<SourceUrlDetails>> GetOfficialDomains(
        [Description("Jurisdiction key (lowercase, e.g., oregon, north_carolina)")] string jurisdictionKey)
    {
        var jsonPath = Path.Combine(AppContext.BaseDirectory, "Configuration", "legislative-sources.json");
        if (!File.Exists(jsonPath)) return [];

        var root = JsonNode.Parse(await File.ReadAllTextAsync(jsonPath));
        if (root?["jurisdictions"]?[jurisdictionKey.ToLower()]?["sources"] is not JsonArray sourcesArray)
            return [];

        return ParseSources(sourcesArray);
    }

    [KernelFunction, Description("Gets official legislative source URLs by matching free-form text against jurisdiction detectionPatterns (name fragments, regexes, abbreviations).")]
    public async Task<List<SourceUrlDetails>> GetOfficialDomainsByDetectionText(
        [Description("Free-form text to evaluate (e.g., 'North Carolina education bill', 'GA HB120', 'federal senate bill').")] string text,
        [Description("If true, return sources for every matching jurisdiction; otherwise only the highest confidence (first) match.")] bool allMatches = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        text = text.Trim();

        var jsonPath = Path.Combine(AppContext.BaseDirectory, "Configuration", "legislative-sources.json");
        if (!File.Exists(jsonPath)) return [];

        var root = JsonNode.Parse(await File.ReadAllTextAsync(jsonPath));
        if (root?["jurisdictions"] is not JsonObject jurisdictionsObj)
            return [];

        var matches = new List<(int score, JsonNode jurisdictionNode)>(); // score = best pattern match rank (lower is better)
        foreach (var kvp in jurisdictionsObj)
        {
            var node = kvp.Value;
            if (node?["detectionPatterns"] is not JsonArray patterns) continue;

            int? bestRank = null;
            int index = 0;
            foreach (var p in patterns)
            {
                var pattern = p?.GetValue<string>();
                if (string.IsNullOrWhiteSpace(pattern))
                {
                    index++;
                    continue;
                }

                if (PatternMatches(text, pattern))
                {
                    bestRank = index; // earlier pattern = higher confidence
                    break;
                }
                index++;
            }

            if (bestRank is not null)
            {
                matches.Add((bestRank.Value, node!));
                if (!allMatches) break; // take first (highest priority by JSON order)
            }
        }

        if (matches.Count == 0) return [];

        // If multiple matches requested, order by score then keep
        var selected = allMatches
            ? matches.OrderBy(m => m.score).Select(m => m.jurisdictionNode)
            : new[] { matches[0].jurisdictionNode };

        // Merge sources
        var aggregate = new Dictionary<string, SourceUrlDetails>(StringComparer.OrdinalIgnoreCase);
        foreach (var jurisdiction in selected)
        {
            if (jurisdiction?["sources"] is not JsonArray sourcesArray) continue;
            foreach (var s in ParseSources(sourcesArray))
            {
                var key = $"{s.Name}|{s.BaseUrl}";
                if (!aggregate.ContainsKey(key))
                    aggregate[key] = s;
            }
        }

        return aggregate.Values.ToList();
    }

    private static List<SourceUrlDetails> ParseSources(JsonArray sourcesArray)
    {
        var list = new List<SourceUrlDetails>();
        foreach (var sourceNode in sourcesArray)
        {
            if (sourceNode is null) continue;

            var detail = new SourceUrlDetails
            {
                Name = sourceNode["name"]?.GetValue<string>() ?? string.Empty,
                BaseUrl = sourceNode["baseUrl"]?.GetValue<string>() ?? string.Empty,
            };

            if (sourceNode["urlPatterns"] is JsonObject patternsObj)
            {
                foreach (var kv in patternsObj)
                {
                    if (kv.Key == "urlBuilder" && kv.Value is not null)
                    {
                        // Convert JsonNode to JsonElement for storage
                        var jsonText = kv.Value.ToJsonString();
                        var urlBuilderElement = JsonSerializer.Deserialize<JsonElement>(jsonText);
                        detail.UrlBuilderConfig = urlBuilderElement;
                    }
                    else
                    {
                        // Store regular string patterns
                        detail.UrlPatterns[kv.Key] = kv.Value?.GetValue<string>() ?? string.Empty;
                    }
                }
            }

            if (sourceNode["metadata"] is JsonObject metadataObj)
            {
                foreach (var kv in metadataObj)
                    detail.Metadata[kv.Key] = kv.Value?.GetValue<object>() ?? string.Empty;
            }

            list.Add(detail);
        }
        return list;
    }

    // Heuristic: treat strings containing regex meta or \b as regex, else do case-insensitive substring check.
    private static bool PatternMatches(string text, string pattern)
    {
        var options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        bool looksRegex = pattern.Contains("\\b", StringComparison.Ordinal)
                          || pattern.IndexOfAny(['^', '$', '.', '*', '+', '?', '(', ')', '[', ']', '{', '}', '|', '\\']) >= 0;

        if (looksRegex)
        {
            try
            {
                return Regex.IsMatch(text, pattern, options);
            }
            catch
            {
                // Fall back to simple contains if malformed
            }
        }

        return text.Contains(pattern, StringComparison.OrdinalIgnoreCase);
    }
}
