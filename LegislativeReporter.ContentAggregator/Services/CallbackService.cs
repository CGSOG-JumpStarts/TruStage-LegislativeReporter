using LegislativeReporter.Common.Interfaces;
using LegislativeReporter.Common.Models;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;

namespace LegislativeReporter.ContentAggregator.Services;

public class CallbackService : ICallbackService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CallbackService> _logger;

    public CallbackService(IHttpClientFactory httpClientFactory, ILogger<CallbackService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public Task SendStatusAsync(string callbackUrl, string researchId, string status, string message)
    {
        if (string.IsNullOrEmpty(callbackUrl))
            return Task.CompletedTask;

        _ = Task.Run(async () =>
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(10);

                var payload = new
                {
                    researchId,
                    status,
                    message,
                    timestamp = DateTime.UtcNow
                };

                await client.PostAsJsonAsync(callbackUrl, payload);
                _logger.LogDebug("Status callback sent: {Status} to {CallbackUrl} for research {ResearchId}", 
                    status, callbackUrl, researchId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Status callback failed to {CallbackUrl} for research {ResearchId}", 
                    callbackUrl, researchId);
            }
        });

        return Task.CompletedTask;
    }

    public Task SendCompletionAsync(string callbackUrl, string researchId, ContentAggregationResult result)
    {
        if (string.IsNullOrEmpty(callbackUrl))
            return Task.CompletedTask;

        _ = Task.Run(async () =>
        {
            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(10);

                var payload = new
                {
                    researchId,
                    status = result.Error != null ? "error" : "completed",
                    result,
                    timestamp = DateTime.UtcNow
                };

                await client.PostAsJsonAsync(callbackUrl, payload);
                _logger.LogDebug("Completion callback sent to {CallbackUrl} for research {ResearchId}", 
                    callbackUrl, researchId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Completion callback failed to {CallbackUrl} for research {ResearchId}", 
                    callbackUrl, researchId);
            }
        });

        return Task.CompletedTask;
    }

    public async Task SendStatusSequentialAsync(string callbackUrl, string researchId, string status, string message)
    {
        if (string.IsNullOrEmpty(callbackUrl))
            return;

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            var payload = new
            {
                researchId,
                status,
                message,
                timestamp = DateTime.UtcNow
            };

            await client.PostAsJsonAsync(callbackUrl, payload);
            _logger.LogDebug("Sequential status callback sent: {Status} to {CallbackUrl} for research {ResearchId}", 
                status, callbackUrl, researchId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sequential status callback failed to {CallbackUrl} for research {ResearchId}", 
                callbackUrl, researchId);
        }
    }

    public async Task SendCompletionSequentialAsync(string callbackUrl, string researchId, ContentAggregationResult result)
    {
        if (string.IsNullOrEmpty(callbackUrl))
            return;

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            var payload = new
            {
                researchId,
                status = result.Error != null ? "error" : "completed",
                result,
                timestamp = DateTime.UtcNow
            };

            await client.PostAsJsonAsync(callbackUrl, payload);
            _logger.LogDebug("Sequential completion callback sent to {CallbackUrl} for research {ResearchId}", 
                callbackUrl, researchId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sequential completion callback failed to {CallbackUrl} for research {ResearchId}", 
                callbackUrl, researchId);
        }
    }

    public async Task SendReportCompletionSequentialAsync(string callbackUrl, string researchId, LegislativeReport report)
    {
        if (string.IsNullOrEmpty(callbackUrl))
            return;

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            var payload = new
            {
                researchId,
                status = report.Error != null ? "error" : "completed",
                message = "Legislative research completed successfully",
                timestamp = DateTime.UtcNow,
                data = new
                {
                    report.Id,
                    report.Title,
                    report.ExecutiveSummary,
                    KeyFindings = report.KeyFindings,
                    BillSummary = report.BillSummary,
                    State = report.Analysis?.State,
                    BillNumber = report.Analysis?.BillNumber,
                    Session = report.Analysis?.Session,
                    FullText = report.FullText,
                    DetailedReport = report.DetailedAnalysis,
                    GeneratedAt = report.GeneratedAt,
                    TotalKeyPoints = report.KeyPoints.Count,
                    AffectedStatutes = report.Analysis?.AffectedStatutes,
                    Sponsors = report.Analysis?.Sponsors
                },
                tokenUsage = new
                {
                    contentAggregation = report.Analysis?.SourceContent?.TokenUsage?.Aggregated,
                    contentAnalysis = report.Analysis?.TokenUsage,
                    reportGeneration = report.TokenUsage,
                    totalPipeline = new
                    {
                        inputTokens = (report.Analysis?.SourceContent?.TokenUsage?.Aggregated.InputTokens ?? 0) + 
                                      (report.Analysis?.TokenUsage?.InputTokens ?? 0) + 
                                      (report.TokenUsage?.InputTokens ?? 0),
                        outputTokens = (report.Analysis?.SourceContent?.TokenUsage?.Aggregated.OutputTokens ?? 0) + 
                                       (report.Analysis?.TokenUsage?.OutputTokens ?? 0) + 
                                       (report.TokenUsage?.OutputTokens ?? 0),
                        totalTokens = (report.Analysis?.SourceContent?.TokenUsage?.Aggregated.TotalTokens ?? 0) + 
                                      (report.Analysis?.TokenUsage?.TotalTokens ?? 0) + 
                                      (report.TokenUsage?.TotalTokens ?? 0),
                        estimatedTotalCost = TokenUsageHelper.GetEstimatedCost(
                            (report.Analysis?.SourceContent?.TokenUsage?.Aggregated.InputTokens ?? 0) + 
                            (report.Analysis?.TokenUsage?.InputTokens ?? 0) + 
                            (report.TokenUsage?.InputTokens ?? 0),
                            (report.Analysis?.SourceContent?.TokenUsage?.Aggregated.OutputTokens ?? 0) + 
                            (report.Analysis?.TokenUsage?.OutputTokens ?? 0) + 
                            (report.TokenUsage?.OutputTokens ?? 0))
                    }
                }
            };

            await client.PostAsJsonAsync(callbackUrl, payload);
            _logger.LogDebug("Report completion callback sent to {CallbackUrl} for research {ResearchId}", 
                callbackUrl, researchId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Report completion callback failed to {CallbackUrl} for research {ResearchId}", 
                callbackUrl, researchId);
        }
    }

}