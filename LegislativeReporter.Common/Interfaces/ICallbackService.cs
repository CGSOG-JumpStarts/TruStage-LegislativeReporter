using LegislativeReporter.Common.Models;

namespace LegislativeReporter.Common.Interfaces;

public interface ICallbackService
{
    Task SendStatusAsync(string callbackUrl, string researchId, string status, string message);
    Task SendCompletionAsync(string callbackUrl, string researchId, ContentAggregationResult result);
    
    // Sequential versions for ordered callbacks
    Task SendStatusSequentialAsync(string callbackUrl, string researchId, string status, string message);
    Task SendCompletionSequentialAsync(string callbackUrl, string researchId, ContentAggregationResult result);
    
    // Final completion with comprehensive report data
    Task SendReportCompletionSequentialAsync(string callbackUrl, string researchId, LegislativeReport report);
}