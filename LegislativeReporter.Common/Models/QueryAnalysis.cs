using System.Text.Json.Serialization;

namespace LegislativeReporter.Common.Models;

public class QueryAnalysis
{
    [JsonPropertyName("query")]
    public string Query { get; set; } = string.Empty;

    [JsonPropertyName("nextStep")]
    public string NextStep { get; set; } = string.Empty;

    [JsonPropertyName("jurisdiction")]
    public string Jurisdiction { get; set; } = string.Empty;

    [JsonPropertyName("billType")]
    public string BillType { get; set; } = string.Empty;

    [JsonPropertyName("billNumber")]
    public string BillNumber { get; set; } = string.Empty;

    [JsonPropertyName("domain")]
    public string Domain { get; set; } = string.Empty;

    [JsonPropertyName("confidence")]
    public double Confidence { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}
