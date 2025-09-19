using System;
using System.Collections.Generic;

namespace LegislativeReporter.Common.Models
{
    public class LegislativeReport
    {
        public string Id { get; set; } = string.Empty;
        
        // PRESERVE: Complete analysis data (which includes full text via SourceContent)
        public ContentAnalysisResult Analysis { get; set; } = new();
        
        // ADD: Report-specific data
        public string Title { get; set; } = string.Empty;
        public string ExecutiveSummary { get; set; } = string.Empty;
        public string DetailedAnalysis { get; set; } = string.Empty;
        public List<string> KeyFindings { get; set; } = new();
        public List<string> Recommendations { get; set; } = new();
        public List<string> PotentialImpacts { get; set; } = new();
        public string Conclusion { get; set; } = string.Empty;
        public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
        public Dictionary<string, object> ReportMetadata { get; set; } = new();
        public string? Error { get; set; }
        
        // Token usage tracking
        public TokenUsageSummary? TokenUsage { get; set; }
        
        // CONVENIENCE: Direct access to full text and analysis
        public string FullText => Analysis?.FullText ?? string.Empty;
        public string BillSummary => Analysis?.Summary ?? string.Empty;
        public List<string> KeyPoints => Analysis?.KeyPoints ?? new List<string>();
    }
}