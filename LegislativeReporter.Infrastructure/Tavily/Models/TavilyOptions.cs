using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Infrastructure.Tavily.Models
{
    public class TavilyOptions
    {
        public string ApiKey { get; set; } = string.Empty;
        public string BaseUrl { get; set; } = "https://api.tavily.com";
        public int MaxResults { get; set; } = 10;
        public int TimeoutSeconds { get; set; } = 30;
    }

    public class TavilySearchResponse
    {
        public List<TavilyResult> Results { get; set; } = new();
        public string? Query { get; set; }
        public string? Answer { get; set; }
        public double ResponseTime { get; set; }
    }

    public class TavilyResult
    {
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? Raw_Content { get; set; }
        public double Score { get; set; }
    }
}
