using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LegislativeReporter.Infrastructure.AWS.Models
{
    public record BedrockRequest
    {
        public string Prompt { get; init; } = string.Empty;
        public int MaxTokens { get; init; } = 4000;
        public double Temperature { get; init; } = 0.7;
        public int EstimatedInputTokens { get; init; }
    }

    public record BedrockResponse
    {
        public string Content { get; init; } = string.Empty;
        public int InputTokens { get; init; }
        public int OutputTokens { get; init; }
        public TimeSpan Duration { get; init; }
        public string ModelId { get; init; } = string.Empty;
    }

    public class BedrockConfiguration
    {
        public string Region { get; set; } = "us-east-1";
        public string ModelId { get; set; } = "anthropic.claude-3-5-sonnet-20241022-v2:0";
        public decimal CostLimitPerSession { get; set; } = 0.50m;
        public int MaxTokensPerRequest { get; set; } = 4000;
        public double DefaultTemperature { get; set; } = 0.7;
        public string AnthropicVersion { get; set; } = "bedrock-2023-05-31";
    }


    ///////////  CLAUDE  ///////////
    internal class ClaudeResponse
    {
        public ClaudeContent[]? Content { get; set; }
        public ClaudeUsage? Usage { get; set; }
    }

    internal class ClaudeContent
    {
        public string? Text { get; set; }
    }

    internal class ClaudeUsage
    {
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
    }
}
