using LegislativeReporter.Infrastructure.AWS.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Infrastructure.Interfaces
{
    public interface IBedrockClientFactory
    {
        Task<BedrockResponse> InvokeModelAsync(BedrockRequest request, CancellationToken cancellationToken = default);
        Task<decimal> EstimateCostAsync(int inputTokens, int outputTokens);
    }
}
