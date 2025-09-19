using LegislativeReporter.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Common.Interfaces
{
    public interface IContentAnalysisService
    {
        /// <summary>
        /// Analyzes legislative content to extract key insights, summaries, and structured information
        /// </summary>
        /// <param name="aggregationResult">The content aggregation result containing full bill text</param>
        /// <param name="cancellationToken">Cancellation token for the operation</param>
        /// <returns>Content analysis result with insights while preserving original content</returns>
        Task<ContentAnalysisResult> AnalyzeAsync(ContentAggregationResult aggregationResult, CancellationToken cancellationToken = default);
    }
}
