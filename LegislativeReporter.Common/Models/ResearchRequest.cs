using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace LegislativeReporter.Common.Models
{
    public record ResearchRequest
    {
        public string Id { get; init; } = Guid.NewGuid().ToString();
        public string Query { get; init; } = string.Empty;
        public ResearchInputType InputType { get; init; }
        public string? SourceUrl { get; init; }
        public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
        public Dictionary<string, object> Metadata { get; init; } = new();
        public List<string> GroundingURLs { get; init; } = new();
        [JsonPropertyName("callbackUrl")]
        public string CallbackUrl { get; init; } = string.Empty;
    }

    public enum ResearchInputType
    {
        TextQuery,
        Url,
        BillIdentifier,
        Other
    }
}
