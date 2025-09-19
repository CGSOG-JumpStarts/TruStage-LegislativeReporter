using System.Text.Json.Serialization;

namespace LegislativeReporter.Common.Models;

public class VerificationResult
{
    [JsonPropertyName("is_bill")]
    public bool IsBill { get; set; }

    [JsonPropertyName("is_landing_page")]
    public bool IsLandingPage { get; set; }
    
    [JsonPropertyName("session_year")]
    public string? SessionYear { get; set; }
    
    [JsonPropertyName("is_current_session")]
    public bool IsCurrentSession { get; set; }

    [JsonPropertyName("is_latest_version")]
    public bool IsLatestVersion { get; set; }

    [JsonPropertyName("further_review")]
    public bool FurtherReview { get; set; }

    [JsonPropertyName("version_name")]
    public string VersionName { get; set; } = string.Empty;

    [JsonPropertyName("confidence_score")]
    public double ConfidenceScore { get; set; }
}


