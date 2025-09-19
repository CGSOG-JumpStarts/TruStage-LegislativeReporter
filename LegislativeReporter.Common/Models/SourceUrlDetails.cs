using System.Text.Json;

namespace LegislativeReporter.Common.Models;

public class SourceUrlDetails
{
    public string Name { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public Dictionary<string, string> UrlPatterns { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
    public JsonElement? UrlBuilderConfig { get; set; }
}
