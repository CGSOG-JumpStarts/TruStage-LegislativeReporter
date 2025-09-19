using LegislativeReporter.Common.Interfaces;
using LegislativeReporter.Common.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Amazon;
using System.Text.Json;

namespace LegislativeReporter.ContentAnalysis
{
    public class ContentAnalysisService : IContentAnalysisService
    {
        private readonly Kernel _kernel;
        private readonly ILogger<ContentAnalysisService> _logger;

        public ContentAnalysisService(Kernel kernel, ILogger<ContentAnalysisService> logger)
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

        public async Task<ContentAnalysisResult> AnalyzeAsync(ContentAggregationResult aggregationResult, CancellationToken cancellationToken = default)
        {
            if (aggregationResult == null)
            {
                throw new ArgumentNullException(nameof(aggregationResult));
            }

            if (string.IsNullOrEmpty(aggregationResult.Content))
            {
                return new ContentAnalysisResult
                {
                    Id = aggregationResult.Id,
                    SourceContent = aggregationResult,
                    Error = "No content available for analysis"
                };
            }

            try
            {
                _logger.LogInformation("Starting legislative analysis for content from {SourceUrl}", aggregationResult.SourceUrl);
                
                // Log input size for debugging
                var inputSize = aggregationResult.Content?.Length ?? 0;
                _logger.LogInformation("Input content length: {Length} chars", inputSize);

                // Use Semantic Kernel plugin for legislative analysis with explicit Bedrock settings
                var analysisArgs = new KernelArguments
                {
                    ["currentDate"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                    ["context"] = aggregationResult.Content
                };

                // Explicitly set Bedrock execution settings to override plugin config
                var bedrockSettings = new PromptExecutionSettings
                {
                    ExtensionData = new Dictionary<string, object>
                    {
                        ["max_tokens_to_sample"] = 8192,
                        ["temperature"] = 0.1f
                    }
                };
                
                analysisArgs.ExecutionSettings = new Dictionary<string, PromptExecutionSettings>
                {
                    [PromptExecutionSettings.DefaultServiceId] = bedrockSettings
                };

                var functionResult = await _kernel.InvokeAsync(
                    "LegislativeAnalysisPlugin", 
                    "AnalyzeLegislation", 
                    analysisArgs, 
                    cancellationToken);

                // Extract and log token usage information
                var tokenUsage = ExtractTokenUsage(functionResult);
                _logger.LogInformation("Analysis token usage - Input: {Input}, Output: {Output}, Total: {Total}", 
                    tokenUsage.InputTokens, tokenUsage.OutputTokens, tokenUsage.TotalTokens);

                // Log all available metadata
                if (functionResult.Metadata != null)
                {
                    foreach (var kvp in functionResult.Metadata)
                    {
                        _logger.LogInformation("Metadata - {Key}: {Value}", kvp.Key, kvp.Value);
                    }
                }

                var result = functionResult.ToString();
                
                // Log response details
                _logger.LogInformation("Plugin response length: {Length} chars", result?.Length ?? 0);

                if (string.IsNullOrEmpty(result))
                {
                    return new ContentAnalysisResult
                    {
                        Id = aggregationResult.Id,
                        SourceContent = aggregationResult,
                        Error = "Plugin returned empty result"
                    };
                }

                // Parse JSON response and map to ContentAnalysisResult
                JsonElement analysisJson;
                try
                {
                    analysisJson = JsonSerializer.Deserialize<JsonElement>(result);
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "JSON parsing failed at line {Line}, position {Position}. Response length: {Length}. Raw response: {Response}", 
                        ex.LineNumber, ex.BytePositionInLine, result.Length, result);
                    
                    return new ContentAnalysisResult
                    {
                        Id = aggregationResult.Id,
                        SourceContent = aggregationResult,
                        Error = $"JSON parsing failed: {ex.Message}. Response was truncated at {result.Length} characters."
                    };
                }
                
                var analysisResult = new ContentAnalysisResult
                {
                    Id = aggregationResult.Id,
                    SourceContent = aggregationResult,  // PRESERVE full text
                    AnalyzedAt = DateTime.UtcNow,
                    TokenUsage = tokenUsage
                };

                // Map plugin JSON fields to model properties
                MapJsonToAnalysisResult(analysisJson, analysisResult);

                _logger.LogInformation("Legislative analysis completed for {State} {BillNumber}", 
                    analysisResult.State, analysisResult.BillNumber);

                return analysisResult;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Legislative analysis failed for content from {SourceUrl}", aggregationResult.SourceUrl);
                
                return new ContentAnalysisResult
                {
                    Id = aggregationResult.Id,
                    SourceContent = aggregationResult,  // PRESERVE even on error
                    Error = $"Analysis failed: {ex.Message}"
                };
            }
        }

        private static void MapJsonToAnalysisResult(JsonElement analysisJson, ContentAnalysisResult result)
        {
            // Core analysis fields
            if (analysisJson.TryGetProperty("oneLineSummary", out var summary))
                result.Summary = summary.GetString() ?? "";

            if (analysisJson.TryGetProperty("state", out var state))
                result.State = state.GetString() ?? "";

            if (analysisJson.TryGetProperty("session", out var session))
                result.Session = session.GetString() ?? "";

            if (analysisJson.TryGetProperty("billNumber", out var billNumber))
                result.BillNumber = billNumber.GetString() ?? "";

            if (analysisJson.TryGetProperty("billVersion", out var billVersion))
                result.BillVersion = billVersion.GetString() ?? "";

            if (analysisJson.TryGetProperty("versionStatus", out var versionStatus))
                result.VersionStatus = versionStatus.GetString() ?? "";

            if (analysisJson.TryGetProperty("versionDate", out var versionDate))
                result.VersionDate = versionDate.GetString() ?? "";

            if (analysisJson.TryGetProperty("versionUrl", out var versionUrl))
                result.VersionUrl = versionUrl.GetString() ?? "";

            if (analysisJson.TryGetProperty("originatingCommittee", out var committee))
                result.OriginatingCommittee = committee.GetString() ?? "";

            if (analysisJson.TryGetProperty("effectiveDate", out var effectiveDate))
                result.EffectiveDate = effectiveDate.GetString() ?? "";

            if (analysisJson.TryGetProperty("applicability", out var applicability))
                result.Applicability = applicability.GetString() ?? "";

            if (analysisJson.TryGetProperty("penaltiesEnforcement", out var penalties))
                result.PenaltiesEnforcement = penalties.GetString() ?? "";

            // Array fields
            if (analysisJson.TryGetProperty("sponsors", out var sponsors))
            {
                result.Sponsors = sponsors.EnumerateArray()
                    .Select(s => s.GetString() ?? "")
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
            }

            if (analysisJson.TryGetProperty("affectedStatutes", out var statutes))
            {
                result.AffectedStatutes = statutes.EnumerateArray()
                    .Select(s => s.GetString() ?? "")
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
            }

            if (analysisJson.TryGetProperty("agencies", out var agencies))
            {
                result.Agencies = agencies.EnumerateArray()
                    .Select(a => a.GetString() ?? "")
                    .Where(a => !string.IsNullOrEmpty(a))
                    .ToList();
            }

            if (analysisJson.TryGetProperty("regulatedEntities", out var entities))
            {
                result.RegulatedEntities = entities.EnumerateArray()
                    .Select(e => e.GetString() ?? "")
                    .Where(e => !string.IsNullOrEmpty(e))
                    .ToList();
            }

            if (analysisJson.TryGetProperty("definitionsChanged", out var definitions))
            {
                result.KeyTerms = definitions.EnumerateArray()
                    .Select(d => d.GetString() ?? "")
                    .Where(d => !string.IsNullOrEmpty(d))
                    .ToList();
            }

            if (analysisJson.TryGetProperty("caveats", out var caveats))
            {
                result.Caveats = caveats.EnumerateArray()
                    .Select(c => c.GetString() ?? "")
                    .Where(c => !string.IsNullOrEmpty(c))
                    .ToList();
            }

            // Digest (key points)
            if (analysisJson.TryGetProperty("digest", out var digest))
            {
                result.KeyPoints = digest.EnumerateArray()
                    .Select(d => {
                        if (d.TryGetProperty("statement", out var statement))
                            return statement.GetString() ?? "";
                        return "";
                    })
                    .Where(s => !string.IsNullOrEmpty(s))
                    .ToList();
            }

            // Sections
            if (analysisJson.TryGetProperty("sections", out var sections))
            {
                result.ExtractedSections = sections.EnumerateArray()
                    .Where(s => s.TryGetProperty("section", out var sectionNum) && 
                               s.TryGetProperty("topic", out var topic))
                    .ToDictionary(
                        s => s.GetProperty("section").GetString() ?? "",
                        s => s.GetProperty("topic").GetString() ?? ""
                    );
            }

            // Readability metrics
            if (analysisJson.TryGetProperty("readability", out var readability))
            {
                if (readability.TryGetProperty("readingTimeMinutes", out var readingTime) && 
                    readingTime.ValueKind != JsonValueKind.Null && readingTime.ValueKind == JsonValueKind.Number)
                    result.ReadingTimeMinutes = readingTime.GetInt32();

                if (readability.TryGetProperty("fleschReadingEase", out var ease) && 
                    ease.ValueKind != JsonValueKind.Null && ease.ValueKind == JsonValueKind.Number)
                    result.FleschReadingEase = ease.GetDouble();

                if (readability.TryGetProperty("fleschKincaidGrade", out var grade) && 
                    grade.ValueKind != JsonValueKind.Null && grade.ValueKind == JsonValueKind.Number)
                    result.FleschKincaidGrade = grade.GetDouble();

                if (readability.TryGetProperty("notes", out var notes))
                    result.ReadabilityNotes = notes.GetString() ?? "";
            }
        }

        private static TokenUsageSummary ExtractTokenUsage(FunctionResult functionResult)
        {
            if (functionResult.Metadata?.ContainsKey("Usage") == true)
            {
                var usage = functionResult.Metadata["Usage"];
                if (usage is Amazon.BedrockRuntime.Model.TokenUsage tokenUsage)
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
