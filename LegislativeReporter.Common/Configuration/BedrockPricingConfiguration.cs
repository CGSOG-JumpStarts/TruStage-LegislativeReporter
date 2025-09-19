namespace LegislativeReporter.Common.Configuration;

public class BedrockPricingConfiguration
{
    public double InputTokensPer1K { get; set; } = 0.000;
    public double OutputTokensPer1K { get; set; } = 0.000;
}

public class BedrockConfiguration
{
    public string ModelId { get; set; } = "";
    public BedrockPricingConfiguration Pricing { get; set; } = new();
}

public class AwsConfiguration
{
    public string Region { get; set; } = "";
    public string AccessKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public BedrockConfiguration Bedrock { get; set; } = new();
}