using LegislativeReporter.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Common.Interfaces
{
    public interface IReportGenerationService
    {
        /// <summary>
        /// Generates a comprehensive legislative report from analyzed content
        /// </summary>
        /// <param name="analysisResult">The content analysis result containing insights and full text</param>
        /// <param name="cancellationToken">Cancellation token for the operation</param>
        /// <returns>Legislative report with executive summary, analysis, and recommendations</returns>
        Task<LegislativeReport> GenerateAsync(ContentAnalysisResult analysisResult, CancellationToken cancellationToken = default);
    }
}
