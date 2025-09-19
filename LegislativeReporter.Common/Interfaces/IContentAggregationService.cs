using LegislativeReporter.Common.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Common.Interfaces
{
    public interface IContentAggregationService
    {
        Task<ContentAggregationResult> SearchAsync(ResearchRequest request, CancellationToken cancellationToken = default);
    }
}
