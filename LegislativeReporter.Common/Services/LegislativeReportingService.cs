using LegislativeReporter.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;



namespace LegislativeReporter.Common.Services
{
    public interface ILegislativeReportingService
    {
        string StartReportGeneration(Models.ResearchRequest request);
    }

    public class LegislativeReportingService : ILegislativeReportingService
    {
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly ILogger<LegislativeReportingService> _logger;

        public LegislativeReportingService(IServiceScopeFactory serviceScopeFactory,
            ILogger<LegislativeReportingService> logger)
        {
            _serviceScopeFactory = serviceScopeFactory;
            _logger = logger;
        }

        public string StartReportGeneration(Models.ResearchRequest request)
        {
            var researchId = request.Id;

            _logger.LogInformation("Starting research generation for request {ResearchId} with query: {Query}", 
                researchId, request.Query);

            // Start background processing
            _ = Task.Run(() => ProcessResearchAsync(researchId, request));

            return researchId;
        }

        private async Task ProcessResearchAsync(string researchId, Models.ResearchRequest request)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var services = scope.ServiceProvider;

            try
            {
                // Get scoped services
                var callbackService = services.GetRequiredService<ICallbackService>();
                var contentAggregationService = services.GetRequiredService<IContentAggregationService>();
                var contentAnalysisService = services.GetRequiredService<IContentAnalysisService>();
                var reportGenerationService = services.GetRequiredService<IReportGenerationService>();

                // Phase 1: Send initial callback
                await callbackService.SendStatusSequentialAsync(request.CallbackUrl, researchId, "started", "Research initiated");

                _logger.LogInformation("Starting research workflow for {ResearchId}", researchId);

                // Phase 2: Content Aggregation
                await callbackService.SendStatusSequentialAsync(request.CallbackUrl, researchId, "aggregating", "Gathering content from sources");
                
                var aggregationResult = await contentAggregationService.SearchAsync(request);
                
                _logger.LogInformation("Content aggregation completed for {ResearchId}. Retrieved content from {URL}", researchId, aggregationResult.SourceUrl);
                
                await callbackService.SendStatusSequentialAsync(
                    request.CallbackUrl,
                    researchId,
                    "aggregated",
                    $"Content aggregation completed for {researchId}. Retrieved content from {aggregationResult.SourceUrl}"
                );
                
                // Phase 3: Content Analysis
                await callbackService.SendStatusSequentialAsync(request.CallbackUrl, researchId, "analyzing", "Analyzing legislative content for comprehensive insights");
                
                var analysisResult = await contentAnalysisService.AnalyzeAsync(aggregationResult);
                
                if (!string.IsNullOrEmpty(analysisResult.Error))
                {
                    throw new InvalidOperationException($"Content analysis failed: {analysisResult.Error}");
                }
                
                _logger.LogInformation("Content analysis completed for {ResearchId}. Analyzed {State} {BillNumber}: {KeyPointsCount} key points, {StatutesCount} statutes affected", 
                    researchId, analysisResult.State, analysisResult.BillNumber, analysisResult.KeyPoints.Count, analysisResult.AffectedStatutes.Count);
                
                await callbackService.SendStatusSequentialAsync(
                    request.CallbackUrl,
                    researchId,
                    "analyzed",
                    $"Analysis completed: {analysisResult.State} {analysisResult.BillNumber} - {analysisResult.KeyPoints.Count} key points identified"
                );

                // Phase 4: Report Generation
                await callbackService.SendStatusSequentialAsync(request.CallbackUrl, researchId, "generating", "Generating comprehensive legislative report");
                
                var finalReport = await reportGenerationService.GenerateAsync(analysisResult);
                
                if (!string.IsNullOrEmpty(finalReport.Error))
                {
                    throw new InvalidOperationException($"Report generation failed: {finalReport.Error}");
                }
                
                _logger.LogInformation("Report generation completed for {ResearchId}. Generated comprehensive report with executive summary", researchId);

                // Phase 5: Send completion callback with final report
                await callbackService.SendStatusSequentialAsync(
                    request.CallbackUrl,
                    researchId,
                    "completed",
                    $"Legislative research completed: {finalReport.Title} - Full report with analysis ready"
                );
                
                // Send final completion with comprehensive report data
                await callbackService.SendReportCompletionSequentialAsync(request.CallbackUrl, researchId, finalReport);

                _logger.LogInformation("Research workflow completed successfully for {ResearchId}", researchId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Research workflow failed for {ResearchId}: {ErrorMessage}", researchId, ex.Message);

                // Send detailed error callback
                try
                {
                    var callbackService = services.GetRequiredService<ICallbackService>();
                    
                    // Determine which stage failed based on exception type and message
                    string failedStage = DetermineFailedStage(ex);
                    
                    await callbackService.SendStatusSequentialAsync(
                        request.CallbackUrl,
                        researchId,
                        "failed",
                        $"Pipeline failed at {failedStage}: {ex.Message}"
                    );
                }
                catch (Exception callbackEx)
                {
                    _logger.LogError(callbackEx, "Failed to send error callback for {ResearchId}", researchId);
                }
            }
        }

        private static string DetermineFailedStage(Exception ex)
        {
            var message = ex.Message.ToLower();
            
            if (message.Contains("aggregation") || message.Contains("search") || message.Contains("content retrieval"))
                return "aggregation";
            else if (message.Contains("analysis") || message.Contains("plugin") || message.Contains("semantic"))
                return "analysis";
            else if (message.Contains("report") || message.Contains("generation") || message.Contains("markdown"))
                return "generation";
            else
                return "processing";
        }
    }
}
