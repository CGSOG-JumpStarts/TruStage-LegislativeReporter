using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Common.Models
{
    public record SearchResult
    {
        public string Id { get; init; } = Guid.NewGuid().ToString();
        public string Source { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Background { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string Content { get; init; } = string.Empty;
        public float RelevanceScore { get; set; }
        public string VerifiedVersion { get; set; } = string.Empty;
        public bool IsLatestVerifiedVersion { get; set; }
        public QualityEvaluationResult? QualityEvaluation { get; init; }
        public DateTime RetrievedAt { get; init; } = DateTime.UtcNow;
    }

    public class QualityEvaluationResult
    {
        public float Score { get; set; }
        public string Reasoning { get; set; } = string.Empty;
        public bool IsCurrentSession { get; set; }
        public string ContentType { get; set; } = string.Empty;
    }
}
