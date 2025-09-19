using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using System.Net;
using System.Text.Json;
using LegislativeReporter.ContentAggregator.Services;
using LegislativeReporter.Common.Models;

namespace LegislativeReporter.Tests;

public class CallbackServiceTests : IDisposable
{
    private readonly Mock<IHttpClientFactory> _mockHttpClientFactory;
    private readonly Mock<ILogger<CallbackService>> _mockLogger;
    private readonly Mock<HttpMessageHandler> _mockHttpMessageHandler;
    private readonly HttpClient _httpClient;
    private readonly CallbackService _callbackService;

    public CallbackServiceTests()
    {
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockLogger = new Mock<ILogger<CallbackService>>();
        _mockHttpMessageHandler = new Mock<HttpMessageHandler>();

        _httpClient = new HttpClient(_mockHttpMessageHandler.Object);
        _mockHttpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(_httpClient);

        _callbackService = new CallbackService(_mockHttpClientFactory.Object, _mockLogger.Object);
    }

    [Fact]
    public async Task SendStatusAsync_WithValidUrl_SendsPostRequest()
    {
        // Arrange
        var callbackUrl = "https://example.com/callback";
        var researchId = "test-123";
        var status = "started";
        var message = "Test message";

        _mockHttpMessageHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => 
                    req.Method == HttpMethod.Post && 
                    req.RequestUri!.ToString() == callbackUrl),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));

        // Act
        await _callbackService.SendStatusAsync(callbackUrl, researchId, status, message);

        // Allow time for background task to complete
        await Task.Delay(100);

        // Assert
        _mockHttpMessageHandler.Protected().Verify(
            "SendAsync",
            Times.Once(),
            ItExpr.Is<HttpRequestMessage>(req => 
                req.Method == HttpMethod.Post && 
                req.RequestUri!.ToString() == callbackUrl),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task SendStatusAsync_WithEmptyUrl_DoesNothing()
    {
        // Arrange
        var callbackUrl = "";
        var researchId = "test-123";
        var status = "started";
        var message = "Test message";

        // Act
        await _callbackService.SendStatusAsync(callbackUrl, researchId, status, message);

        // Assert
        _mockHttpMessageHandler.Protected().Verify(
            "SendAsync",
            Times.Never(),
            ItExpr.IsAny<HttpRequestMessage>(),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task SendCompletionAsync_WithValidResult_SendsPostRequest()
    {
        // Arrange
        var callbackUrl = "https://example.com/callback";
        var researchId = "test-123";
        var result = new ContentAggregationResult
        {
            Id = researchId,
            Content = "Test bill content",
            SourceUrl = "https://example.com/bill",
            Version = "Enrolled"
        };

        _mockHttpMessageHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(req => 
                    req.Method == HttpMethod.Post && 
                    req.RequestUri!.ToString() == callbackUrl),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));

        // Act
        await _callbackService.SendCompletionAsync(callbackUrl, researchId, result);

        // Allow time for background task to complete
        await Task.Delay(100);

        // Assert
        _mockHttpMessageHandler.Protected().Verify(
            "SendAsync",
            Times.Once(),
            ItExpr.Is<HttpRequestMessage>(req => 
                req.Method == HttpMethod.Post && 
                req.RequestUri!.ToString() == callbackUrl),
            ItExpr.IsAny<CancellationToken>());
    }

    [Fact]
    public async Task SendStatusAsync_WithHttpError_LogsWarning()
    {
        // Arrange
        var callbackUrl = "https://example.com/callback";
        var researchId = "test-123";
        var status = "started";
        var message = "Test message";

        _mockHttpMessageHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Network error"));

        // Act
        await _callbackService.SendStatusAsync(callbackUrl, researchId, status, message);

        // Allow time for background task to complete
        await Task.Delay(100);

        // Assert
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Status callback failed")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendCompletionAsync_WithError_SendsErrorStatus()
    {
        // Arrange
        var callbackUrl = "https://example.com/callback";
        var researchId = "test-123";
        var result = new ContentAggregationResult
        {
            Id = researchId,
            Error = "Test error message",
            Content = "",
            SourceUrl = "",
            Version = ""
        };

        var capturedRequest = new HttpRequestMessage();
        _mockHttpMessageHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .Callback<HttpRequestMessage, CancellationToken>((req, ct) => {
                capturedRequest = req;
            })
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK));

        // Act
        await _callbackService.SendCompletionAsync(callbackUrl, researchId, result);

        // Allow time for background task to complete
        await Task.Delay(100);

        // Assert - verify the payload contains error status
        var content = await capturedRequest.Content!.ReadAsStringAsync();
        var payload = JsonSerializer.Deserialize<JsonElement>(content);
        
        Assert.Equal("error", payload.GetProperty("status").GetString());
        Assert.Equal(researchId, payload.GetProperty("researchId").GetString());
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _httpClient.Dispose();
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}