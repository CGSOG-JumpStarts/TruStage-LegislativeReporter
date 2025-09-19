using System.Collections.Generic;
using System.Dynamic;
using LegislativeReporter.Common.Configuration;

namespace LegislativeReporter.Common.Models;

public class TokenUsageSummary
{
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int TotalTokens { get; set; }
    public double EstimatedCost { get; set; }

    public static TokenUsageSummary Empty => new() { InputTokens = 0, OutputTokens = 0, TotalTokens = 0 };

    public static TokenUsageSummary operator +(TokenUsageSummary a, TokenUsageSummary b)
    {
        return new TokenUsageSummary
        {
            InputTokens = a.InputTokens + b.InputTokens,
            OutputTokens = a.OutputTokens + b.OutputTokens,
            TotalTokens = a.TotalTokens + b.TotalTokens,
            EstimatedCost = TokenUsageHelper.GetEstimatedCost((a.InputTokens + b.InputTokens), (a.OutputTokens + b.OutputTokens))
        };
    }

    
}

public class ContentAggregationTokenUsage
{
    public int TotalCalls { get; set; }
    public Dictionary<string, TokenUsageSummary> Breakdown { get; set; } = new();
    public TokenUsageSummary Aggregated { get; set; } = TokenUsageSummary.Empty;
}

public class PipelineTokenUsage
{
    public ContentAggregationTokenUsage? ContentAggregation { get; set; }
    public TokenUsageSummary? ContentAnalysis { get; set; }
    public TokenUsageSummary? ReportGeneration { get; set; }
    public TokenUsageSummary TotalPipeline { get; set; } = TokenUsageSummary.Empty;
   
}

public class TokenUsageHelper
{
    private static BedrockPricingConfiguration _pricing = new();
    
    public static void Configure(BedrockPricingConfiguration pricing)
    {
        _pricing = pricing ?? new BedrockPricingConfiguration();
    }
    
    public static double GetEstimatedCost(int input, int output)
    {
        double result = 0.0;
        result += (input / 1000.0) * _pricing.InputTokensPer1K;
        result += (output / 1000.0) * _pricing.OutputTokensPer1K;
        return Math.Round(result, 3);
    }

    public static PipelineTokenUsage AggregatePipelineUsage(
        ContentAggregationTokenUsage? contentAggregation,
        TokenUsageSummary? contentAnalysis,
        TokenUsageSummary? reportGeneration)
    {
        var total = TokenUsageSummary.Empty;
        if (contentAggregation != null)
        {
            total += contentAggregation.Aggregated;
        }
        if (contentAnalysis != null)
        {
            total += contentAnalysis;
        }
        if (reportGeneration != null)
        {
            total += reportGeneration;
        }
        return new PipelineTokenUsage
        {
            ContentAggregation = contentAggregation,
            ContentAnalysis = contentAnalysis,
            ReportGeneration = reportGeneration,
            TotalPipeline = total
        };
    }
}