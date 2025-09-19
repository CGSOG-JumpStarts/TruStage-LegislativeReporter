using LegislativeReporter.Common.Interfaces;
using LegislativeReporter.Common.Services;
using LegislativeReporter.ContentAggregator.Services;
using LegislativeReporter.ContentAnalysis;
using LegislativeReporter.Infrastructure.Tavily.Clients;
using LegislativeReporter.Infrastructure.Tavily.Models;
using LegislativeReporter.ReportGeneration;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Connectors.Amazon;
using Amazon.BedrockRuntime.Model;
using Polly;
using System.Net;
using LegislativeReporter.Common.Configuration;
using LegislativeReporter.Common.Models;

namespace LegislativeReporter.WebAPI
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Configure services
            ConfigureServices(builder.Services, builder.Configuration);

            var app = builder.Build();

            // Configure pipeline
            ConfigurePipeline(app);

            app.Run();
        }

        public static void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            try
            {
                Console.WriteLine("Starting service configuration...");
                
                // Add controllers and API explorer
                services.AddControllers();
                services.AddEndpointsApiExplorer();
                services.AddSwaggerGen();

                // Add CORS for Lambda
                services.AddCors(options =>
                {
                    options.AddDefaultPolicy(builder =>
                    {
                        builder.AllowAnyOrigin()
                               .AllowAnyMethod()
                               .AllowAnyHeader();
                    });
                });

                // Add AWS services
                services.AddDefaultAWSOptions(configuration.GetAWSOptions());

                // Add Semantic Kernel with Bedrock Connector
                var kernelBuilder = services.AddKernel();
#pragma warning disable SKEXP0070 // Experimental
                kernelBuilder.AddBedrockChatCompletionService(
                    modelId: configuration.GetValue<string>("AWS:Bedrock:ModelId") 
                             ?? Environment.GetEnvironmentVariable("AWS_BEDROCK_MODEL_ID")
                             ?? throw new InvalidOperationException("AWS Bedrock Model ID not configured")
                );
#pragma warning restore SKEXP0070 // Experimental

                // Register custom services
                services.AddScoped<IContentAggregationService, ContentAggregationService>();
                services.AddScoped<IContentAnalysisService, ContentAnalysisService>();
                services.AddScoped<IReportGenerationService, ReportGenerationService>();
                services.AddScoped<ICallbackService, CallbackService>();
                services.AddScoped<ILegislativeReportingService, LegislativeReportingService>();

                // Configure options from configuration and environment variables
                services.Configure<TavilyOptions>(options =>
                {
                    configuration.GetSection("Tavily").Bind(options);
                    // Override with environment variables if present
                    if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TAVILY_API_KEY")))
                    {
                        options.ApiKey = Environment.GetEnvironmentVariable("TAVILY_API_KEY")!;
                    }
                });

                services.Configure<AwsConfiguration>(options =>
                {
                    configuration.GetSection("AWS").Bind(options);
                    // Override with environment variables if present
                    if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AWS_REGION")))
                    {
                        options.Region = Environment.GetEnvironmentVariable("AWS_REGION")!;
                    }
                });

                // Configure TokenUsageHelper with pricing from configuration
                var awsConfig = configuration.GetSection("AWS").Get<AwsConfiguration>();
                if (awsConfig?.Bedrock?.Pricing != null)
                {
                    var pricing = new BedrockPricingConfiguration
                    {
                        InputTokensPer1K = awsConfig.Bedrock.Pricing.InputTokensPer1K,
                        OutputTokensPer1K = awsConfig.Bedrock.Pricing.OutputTokensPer1K
                    };
                    TokenUsageHelper.Configure(pricing);
                }
                else
                {
                    TokenUsageHelper.Configure(new BedrockPricingConfiguration
                    {
                        InputTokensPer1K = 0.003,
                        OutputTokensPer1K = 0.015
                    });
                }

                // Configure TavilyHttpClient with retry policy
                services.AddHttpClient<TavilyHttpClient>(client =>
                {
                    client.DefaultRequestHeaders.Add("User-Agent", "LegislativeReporter/1.0");
                    client.Timeout = TimeSpan.FromSeconds(30);
                })
                .AddPolicyHandler(Policy
                    .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
                    .Or<HttpRequestException>()
                    .WaitAndRetryAsync(
                        retryCount: 3,
                        sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                        onRetry: (outcome, duration, retryCount, context) =>
                        {
                            Console.WriteLine($"Tavily API retry {retryCount} after {duration}");
                        }));

                // Configure default HttpClient for content scraping with retry policy  
                services.AddHttpClient("ContentScraping", client =>
                {
                    client.DefaultRequestHeaders.Add("User-Agent", "LegislativeReporter/1.0");
                    client.Timeout = TimeSpan.FromSeconds(30);
                })
                .AddPolicyHandler(Policy
                    .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
                    .Or<HttpRequestException>()
                    .WaitAndRetryAsync(
                        retryCount: 2,
                        sleepDurationProvider: retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                        onRetry: (outcome, duration, retryCount, context) =>
                        {
                            Console.WriteLine($"Content scraping retry {retryCount} after {duration}");
                        }))
                .AddPolicyHandler(Policy
                    .HandleResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode)
                    .Or<HttpRequestException>()
                    .CircuitBreakerAsync(
                        handledEventsAllowedBeforeBreaking: 3,
                        durationOfBreak: TimeSpan.FromSeconds(60),
                        onBreak: (result, timespan) => Console.WriteLine($"Content scraping circuit opened for {timespan}"),
                        onReset: () => Console.WriteLine("Content scraping circuit closed")));

                Console.WriteLine("Service configuration completed successfully");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Service configuration failed: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                throw;
            }
        }

        public static void ConfigurePipeline(WebApplication app)
        {
            Console.WriteLine("Configuring application pipeline...");
            
            // Enable Swagger for all environments in Lambda
            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Legislative Reporter API v1");
                c.RoutePrefix = "swagger";
            });

            // Don't use HTTPS redirection in Lambda
            if (Environment.GetEnvironmentVariable("AWS_LAMBDA_FUNCTION_NAME") == null)
            {
                app.UseHttpsRedirection();
            }

            app.UseCors();
            app.UseRouting();
            app.UseAuthorization();
            app.MapControllers();

            // Add health check endpoint
            app.MapGet("/health", () =>
            {
                Console.WriteLine("Health endpoint called via modern hosting");
                var response = new
                {
                    status = "healthy",
                    timestamp = DateTime.UtcNow,
                    environment = app.Environment.EnvironmentName,
                    isLambda = Environment.GetEnvironmentVariable("AWS_LAMBDA_FUNCTION_NAME") != null,
                    requestId = Environment.GetEnvironmentVariable("AWS_REQUEST_ID"),
                    version = "2.0.0-fixed"
                };
                Console.WriteLine($"Health endpoint returning: {System.Text.Json.JsonSerializer.Serialize(response)}");
                return response;
            });

            Console.WriteLine("Application pipeline configured successfully");
        }

        // Keep legacy methods for compatibility
        public static void ConfigureWebApplicationPipeline(WebApplication app)
        {
            ConfigurePipeline(app);
        }

        public static void ConfigureLambdaPipeline(IApplicationBuilder app, IWebHostEnvironment env)
        {
            Console.WriteLine("Configuring Lambda pipeline...");
            
            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Legislative Reporter API v1");
                c.RoutePrefix = "swagger";
            });

            app.UseCors();
            app.UseRouting();
            app.UseAuthorization();
            
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                
                endpoints.MapGet("/health", async context =>
                {
                    Console.WriteLine("Health endpoint called via Legacy Lambda");
                    var response = new
                    {
                        status = "healthy",
                        timestamp = DateTime.UtcNow,
                        environment = env.EnvironmentName,
                        isLambda = Environment.GetEnvironmentVariable("AWS_LAMBDA_FUNCTION_NAME") != null,
                        requestId = Environment.GetEnvironmentVariable("AWS_REQUEST_ID"),
                        version = "2.0.0-legacy"
                    };
                    
                    Console.WriteLine($"Health endpoint returning: {System.Text.Json.JsonSerializer.Serialize(response)}");
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(response));
                });
            });

            Console.WriteLine("Lambda pipeline configured successfully");
        }
    }
}