using Microsoft.AspNetCore.Mvc;
using LegislativeReporter.Infrastructure.Tavily.Clients;
using LegislativeReporter.Infrastructure.Tavily.Models;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;

namespace LegislativeReporter.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TestController : ControllerBase
{
    private readonly TavilyHttpClient _tavilyClient;
    private readonly Kernel _kernel;
    private readonly ILogger<TestController> _logger;
    private readonly IConfiguration _configuration;

    public TestController(
        TavilyHttpClient tavilyClient,
        Kernel kernel,
        ILogger<TestController> logger,
        IConfiguration configuration)
    {
        _tavilyClient = tavilyClient;
        _kernel = kernel;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpGet("tavily")]
    public async Task<IActionResult> TestTavily()
    {
        try
        {
            // Test Tavily API with a simple search
            var response = await _tavilyClient.SearchAsync("AWS Lambda", null);

            return Ok(new {
                status = "success",
                message = "Tavily API connection successful",
                query = response.Query,
                answer = response.Answer,
                resultCount = response.Results?.Count ?? 0,
                responseTime = response.ResponseTime,
                firstResult = response.Results?.FirstOrDefault()?.Title ?? "No results"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Tavily test failed");
            return StatusCode(500, new {
                status = "error",
                error = ex.Message,
                message = "Tavily API test failed"
            });
        }
    }

    [HttpPost("tavily-search")]
    public async Task<IActionResult> TavilySearch([FromBody] TavilyTestRequest request)
    {
        try
        {
            var response = await _tavilyClient.SearchAsync(
                request.Query ?? "test search",
                request.IncludeDomains);

            return Ok(new {
                status = "success",
                query = response.Query,
                answer = response.Answer,
                responseTime = response.ResponseTime,
                resultCount = response.Results?.Count ?? 0,
                results = response.Results?.Take(3).Select(r => new {
                    title = r.Title,
                    url = r.Url,
                    content = r.Content?.Length > 200 ? r.Content[..200] + "..." : r.Content,
                    score = r.Score
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Tavily search failed");
            return StatusCode(500, new {
                status = "error",
                error = ex.Message
            });
        }
    }

    [HttpGet("simple-bedrock")]
    public async Task<IActionResult> SimpleBedrock()
    {
        try
        {
            var chatService = _kernel.GetRequiredService<IChatCompletionService>();
            var result = await chatService.GetChatMessageContentAsync("Say hello in a friendly way.");

            return Ok(new {
                status = "success",
                response = result.Content,
                model = "Claude 3.5 Sonnet"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bedrock test failed");
            return StatusCode(500, new {
                status = "error",
                error = ex.Message
            });
        }
    }

    [HttpPost("bedrock")]
    public async Task<IActionResult> TestBedrock([FromBody] BedrockTestRequest request)
    {
        try
        {
            var chatService = _kernel.GetRequiredService<IChatCompletionService>();
            var result = await chatService.GetChatMessageContentAsync(request.Prompt ?? "Hello, how are you?");

            return Ok(new {
                status = "success",
                response = result.Content,
                model = "Claude 3.5 Sonnet",
                prompt = request.Prompt ?? "Hello, how are you?"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bedrock test failed");
            return StatusCode(500, new {
                status = "error",
                error = ex.Message
            });
        }
    }

    [HttpGet("config")]
    public IActionResult TestConfiguration()
    {
        try
        {
            // Read from both configuration and environment variables
            var awsRegion = _configuration["AWS:Region"] ?? Environment.GetEnvironmentVariable("AWS_REGION") ?? "Not set";
            var bedrockModel = _configuration["AWS:Bedrock:ModelId"] ?? Environment.GetEnvironmentVariable("AWS_BEDROCK_MODEL_ID") ?? "Not set";
            var tavilyApiKey = _configuration["Tavily:ApiKey"] ?? Environment.GetEnvironmentVariable("TAVILY_API_KEY");
            
            return Ok(new
            {
                status = "healthy",
                timestamp = DateTime.UtcNow,
                environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown",
                isLambda = Environment.GetEnvironmentVariable("AWS_LAMBDA_FUNCTION_NAME") != null,
                configuration = new
                {
                    awsRegion = awsRegion,
                    bedrockModel = bedrockModel,
                    tavilyApiKey = !string.IsNullOrEmpty(tavilyApiKey) ? "Set" : "Not set"
                },
                services = new
                {
                    tavilyClient = _tavilyClient != null ? "Injected" : "Not injected",
                    kernel = _kernel != null ? "Injected" : "Not injected"
                },
                configSources = new
                {
                    awsRegionSource = !string.IsNullOrEmpty(_configuration["AWS:Region"]) ? "appsettings" : 
                                     !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AWS_REGION")) ? "environment" : "none",
                    bedrockModelSource = !string.IsNullOrEmpty(_configuration["AWS:Bedrock:ModelId"]) ? "appsettings" : 
                                        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AWS_BEDROCK_MODEL_ID")) ? "environment" : "none",
                    tavilyApiKeySource = !string.IsNullOrEmpty(_configuration["Tavily:ApiKey"]) ? "appsettings" : 
                                        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TAVILY_API_KEY")) ? "environment" : "none"
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Configuration test failed");
            return StatusCode(500, new {
                status = "error",
                error = ex.Message
            });
        }
    }
}

public class TavilyTestRequest
{
    public string? Query { get; set; }
    public List<string>? IncludeDomains { get; set; }
}

public class BedrockTestRequest
{
    public string? Prompt { get; set; }
}
