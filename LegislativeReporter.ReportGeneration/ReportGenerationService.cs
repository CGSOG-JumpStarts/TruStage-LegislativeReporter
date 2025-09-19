using LegislativeReporter.Common.Interfaces;
using LegislativeReporter.Common.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Amazon.BedrockRuntime.Model;
using System.Text.Json;

namespace LegislativeReporter.ReportGeneration
{
    public class ReportGenerationService : IReportGenerationService
    {
        private readonly Kernel _kernel;
        private readonly ILogger<ReportGenerationService> _logger;

        public ReportGenerationService(Kernel kernel, ILogger<ReportGenerationService> logger)
        {
            _kernel = kernel;
            _logger = logger;
            
            // Import semantic plugins from the file system
            var pluginsDirectory = Path.Combine(AppContext.BaseDirectory, "Plugins");
            if (Directory.Exists(pluginsDirectory))
            {
                foreach (var plugin in Directory.EnumerateDirectories(pluginsDirectory))
                {
                    _kernel.ImportPluginFromPromptDirectory(plugin);
                }
            }
        }

        public async Task<LegislativeReport> GenerateAsync(ContentAnalysisResult analysisResult, CancellationToken cancellationToken = default)
        {
            if (analysisResult == null)
            {
                throw new ArgumentNullException(nameof(analysisResult));
            }

            if (string.IsNullOrEmpty(analysisResult.FullText))
            {
                return new LegislativeReport
                {
                    Id = analysisResult.Id,
                    Analysis = analysisResult,
                    Error = "No content available for report generation"
                };
            }

            try
            {
                _logger.LogInformation("Starting report generation for {State} {BillNumber}", 
                    analysisResult.State, analysisResult.BillNumber);

                // Prepare plugin arguments from analysis result
                var reportArgs = new KernelArguments
                {
                    ["currentDate"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                    ["state"] = analysisResult.State,
                    ["billNumber"] = analysisResult.BillNumber,
                    ["session"] = analysisResult.Session,
                    ["title"] = $"{analysisResult.State} {analysisResult.BillNumber} ({analysisResult.Session})",
                    ["BillText"] = analysisResult.FullText,
                    ["summary"] = analysisResult.Summary,
                    ["keyPoints"] = string.Join(", ", analysisResult.KeyPoints),
                    ["sections"] = JsonSerializer.Serialize(analysisResult.ExtractedSections),
                    ["sponsors"] = string.Join(", ", analysisResult.Sponsors),
                    ["committee"] = analysisResult.OriginatingCommittee,
                    ["effectiveDate"] = analysisResult.EffectiveDate,
                    ["agencies"] = string.Join(", ", analysisResult.Agencies),
                    ["regulatedEntities"] = string.Join(", ", analysisResult.RegulatedEntities),
                    ["affectedStatutes"] = string.Join(", ", analysisResult.AffectedStatutes),
                    ["versionInfo"] = $"{analysisResult.BillVersion} - {analysisResult.VersionStatus} ({analysisResult.VersionDate})",
                    ["sourceUrl"] = analysisResult.VersionUrl
                };

                // Explicitly set Bedrock execution settings to override plugin config
                var bedrockSettings = new PromptExecutionSettings
                {
                    ExtensionData = new Dictionary<string, object>
                    {
                        ["max_tokens_to_sample"] = 8000,
                        ["temperature"] = 0.2f,
                        ["top_p"] = 0.9f
                    }
                };
                
                reportArgs.ExecutionSettings = new Dictionary<string, PromptExecutionSettings>
                {
                    [PromptExecutionSettings.DefaultServiceId] = bedrockSettings
                };

                var reportResult = await _kernel.InvokeAsync(
                    "ReportGenerationPlugin", 
                    "GenerateReport", 
                    reportArgs, 
                    cancellationToken);

                // Extract token usage
                var tokenUsage = ExtractTokenUsage(reportResult);
                
                var result = reportResult.ToString();

                if (string.IsNullOrEmpty(result))
                {
                    return new LegislativeReport
                    {
                        Id = analysisResult.Id,
                        Analysis = analysisResult,
                        Error = "Plugin returned empty result"
                    };
                }

                // Create legislative report with the complete markdown document
                var legislativeReport = new LegislativeReport
                {
                    Id = analysisResult.Id,
                    Analysis = analysisResult,  // PRESERVE full analysis data
                    GeneratedAt = DateTime.UtcNow,
                    DetailedAnalysis = result,  // Store the complete markdown report
                    Title = $"{analysisResult.State} {analysisResult.BillNumber} ({analysisResult.Session})",
                    TokenUsage = tokenUsage
                };

                // Extract basic metadata from the report for convenience properties
                ExtractBasicMetadata(result, legislativeReport);

                _logger.LogInformation("Report generation completed for {State} {BillNumber}", 
                    analysisResult.State, analysisResult.BillNumber);

                return legislativeReport;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Report generation failed for {State} {BillNumber}", 
                    analysisResult.State, analysisResult.BillNumber);
                
                return new LegislativeReport
                {
                    Id = analysisResult.Id,
                    Analysis = analysisResult,  // PRESERVE even on error
                    Error = $"Report generation failed: {ex.Message}"
                };
            }
        }

        private static void ExtractBasicMetadata(string reportMarkdown, LegislativeReport report)
        {
            if (string.IsNullOrEmpty(reportMarkdown))
                return;

            var lines = reportMarkdown.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var executiveSummaryLines = new List<string>();
            var keyFindingsLines = new List<string>();
            var conclusionLines = new List<string>();
            var currentSection = "";

            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                
                // Detect sections based on markdown headers
                if (trimmedLine.StartsWith("### "))
                {
                    currentSection = trimmedLine.Substring(4).ToLower();
                    continue;
                }
                
                // Extract basic content for convenience properties only
                switch (currentSection)
                {
                    case "executive summary":
                        if (!string.IsNullOrEmpty(trimmedLine) && !trimmedLine.StartsWith("Provide a"))
                            executiveSummaryLines.Add(trimmedLine);
                        break;
                        
                    case "digest (key points)":
                        if (trimmedLine.StartsWith("- ") && !trimmedLine.Contains("[Key Point"))
                            keyFindingsLines.Add(trimmedLine.Substring(2));
                        break;
                        
                    case "conclusion":
                        if (!string.IsNullOrEmpty(trimmedLine) && !trimmedLine.StartsWith("Provide a"))
                            conclusionLines.Add(trimmedLine);
                        break;
                }
            }

            // Set convenience properties for easier access
            if (executiveSummaryLines.Count > 0)
                report.ExecutiveSummary = string.Join("\n\n", executiveSummaryLines);
            
            if (keyFindingsLines.Count > 0)
                report.KeyFindings = keyFindingsLines;
            
            if (conclusionLines.Count > 0)
                report.Conclusion = string.Join("\n\n", conclusionLines);
        }

        private static TokenUsageSummary ExtractTokenUsage(FunctionResult functionResult)
        {
            if (functionResult.Metadata?.ContainsKey("Usage") == true)
            {
                var usage = functionResult.Metadata["Usage"];
                
                if (usage is TokenUsage tokenUsage)
                {
                    var inputTokens = tokenUsage.InputTokens ?? 0;
                    var outputTokens = tokenUsage.OutputTokens ?? 0;
                    return new TokenUsageSummary
                    {
                        InputTokens = inputTokens,
                        OutputTokens = outputTokens,
                        TotalTokens = tokenUsage.TotalTokens ?? 0,
                        EstimatedCost = TokenUsageHelper.GetEstimatedCost(inputTokens, outputTokens)
                    };
                }
            }
            return TokenUsageSummary.Empty;
        }
    }
}
