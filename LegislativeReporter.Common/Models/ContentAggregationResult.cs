using System;
using System.Collections.Generic;

namespace LegislativeReporter.Common.Models
{

    public record ContentAggregationResult
    {
        public string Id { get; init; } = Guid.NewGuid().ToString();
        public string? Content { get; set; }
        public string? Error { get; set; }
        public string? SourceUrl { get; set; }
        public string? Version { get; set; }
        public string ExecutiveSummary { get; init; } = string.Empty;
        
        public List<SearchResult> SearchResults { get; init; } = new();
        public ContentAggregationTokenUsage? TokenUsage { get; set; }
    }
}
