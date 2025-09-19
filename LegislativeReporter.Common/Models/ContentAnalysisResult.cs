using System;
using System.Collections.Generic;

namespace LegislativeReporter.Common.Models
{
    public class ContentAnalysisResult
    {
        public string Id { get; set; } = string.Empty;
        
        // PRESERVE: Complete aggregation data including full text
        public ContentAggregationResult SourceContent { get; set; } = new();
        
        // ADD: Analysis-specific data (mapped from LegislativeAnalysisPlugin JSON output)
        public string Summary { get; set; } = string.Empty;                              // From "oneLineSummary"
        public List<string> KeyPoints { get; set; } = new();                             // From "digest" array
        public Dictionary<string, string> ExtractedSections { get; set; } = new();       // From "sections" array
        public List<string> KeyTerms { get; set; } = new();                              // From "definitionsChanged"
        public string LegislativeIntent { get; set; } = string.Empty;                    // Derived from analysis
        public DateTime AnalyzedAt { get; set; } = DateTime.UtcNow;
        
        // ADD: Additional legislative analysis fields from plugin
        public string State { get; set; } = string.Empty;                                // From plugin JSON
        public string Session { get; set; } = string.Empty;                              // From plugin JSON
        public string BillNumber { get; set; } = string.Empty;                           // From plugin JSON
        public string BillVersion { get; set; } = string.Empty;                          // From plugin JSON
        public string VersionStatus { get; set; } = string.Empty;                        // From plugin JSON
        public string VersionDate { get; set; } = string.Empty;                          // From plugin JSON
        public string VersionUrl { get; set; } = string.Empty;                           // From plugin JSON
        public List<string> Sponsors { get; set; } = new();                              // From plugin JSON
        public string OriginatingCommittee { get; set; } = string.Empty;                 // From plugin JSON
        public List<string> AffectedStatutes { get; set; } = new();                      // From plugin JSON
        public string EffectiveDate { get; set; } = string.Empty;                        // From plugin JSON
        public string Applicability { get; set; } = string.Empty;                        // From plugin JSON
        public List<string> Agencies { get; set; } = new();                              // From plugin JSON
        public List<string> RegulatedEntities { get; set; } = new();                     // From plugin JSON
        public string PenaltiesEnforcement { get; set; } = string.Empty;                 // From plugin JSON
        
        // ADD: Readability metrics from plugin
        public int? ReadingTimeMinutes { get; set; }                                     // From plugin JSON
        public double? FleschReadingEase { get; set; }                                   // From plugin JSON
        public double? FleschKincaidGrade { get; set; }                                  // From plugin JSON
        public string ReadabilityNotes { get; set; } = string.Empty;                     // From plugin JSON
        
        // ADD: Quality assurance from plugin
        public List<string> Caveats { get; set; } = new();                               // From plugin JSON
        
        public Dictionary<string, object> AnalysisMetadata { get; set; } = new();
        public string? Error { get; set; }
        
        // Token usage tracking
        public TokenUsageSummary? TokenUsage { get; set; }
        
        // CONVENIENCE: Direct access to full text (from SourceContent.Content)
        public string FullText => SourceContent?.Content ?? string.Empty;
    }
}