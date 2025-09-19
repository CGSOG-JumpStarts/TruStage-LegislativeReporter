using LegislativeReporter.Common.Models;
using LegislativeReporter.Common.Interfaces;
using LegislativeReporter.ContentAggregator.Plugins;
using LegislativeReporter.ContentAggregator.Utilities;
using LegislativeReporter.Infrastructure.Tavily.Clients;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Amazon.BedrockRuntime.Model;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace LegislativeReporter.ContentAggregator.Services
{
    public class ContentAggregationService : IContentAggregationService
    {
        private readonly ILogger<ContentAggregationService> _logger;
        private readonly Kernel _kernel;
        private readonly TavilyHttpClient _tavilyClient;
        private readonly IHttpClientFactory _httpClientFactory;

        public ContentAggregationService(Kernel kernel, TavilyHttpClient tavilyHttpClient, ILogger<ContentAggregationService> logger, IHttpClientFactory httpClientFactory)
        {
            _kernel = kernel;
            _tavilyClient = tavilyHttpClient;
            _logger = logger;
            _httpClientFactory = httpClientFactory;

            // Import semantic plugins from the file system
            var pluginsDirectory = Path.Combine(AppContext.BaseDirectory, "Plugins");
            foreach (var plugin in Directory.EnumerateDirectories(pluginsDirectory))
            {
                _kernel.ImportPluginFromPromptDirectory(plugin);
            }

            // Import native plugins from code
            _kernel.ImportPluginFromType<LegislativeDataSourcePlugin>();
        }

        public async Task<ContentAggregationResult> SearchAsync(ResearchRequest request, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Starting legislative analysis for query: {Query}", request.Query);

            // Initialize token usage tracking
            var tokenUsage = new ContentAggregationTokenUsage { TotalCalls = 0 };

            var analysisFunction = await _kernel.InvokeAsync(
                _kernel.Plugins["AnalysisPlugin"]["AnalyzeQuery"],
                new() { { "input", request.Query } },
                cancellationToken: cancellationToken
            );
            
            // Capture token usage for query analysis
            var queryAnalysisTokens = ExtractTokenUsage(analysisFunction);
            tokenUsage.Breakdown["queryAnalysis"] = queryAnalysisTokens;
            tokenUsage.Aggregated += queryAnalysisTokens;
            tokenUsage.TotalCalls++;
            
            var analysisResultJson = analysisFunction.ToString();

            if (string.IsNullOrEmpty(analysisResultJson))
            {
                return new ContentAggregationResult { Error = "Analysis agent returned an empty response." };
            }

            var analysisResult = JsonSerializer.Deserialize<QueryAnalysis>(analysisResultJson);

            if (analysisResult is null)
            {
                return new ContentAggregationResult { Error = "Failed to analyze the research query." };
            }

            _logger.LogInformation("Analysis complete. Next step is: {NextStep}", analysisResult.NextStep);

            // Attempt the Direct Hit strategy first
            var directHitResult = await AttemptDirectHitAsync(analysisResult, cancellationToken);
            if (directHitResult is not null)
            {
                _logger.LogInformation("Direct Hit strategy succeeded.");
                directHitResult.TokenUsage = tokenUsage;
                return directHitResult;
            }
            _logger.LogInformation("Direct Hit strategy failed. Falling back to other workflows.");

            ContentAggregationResult finalResult;
            if (analysisResult.NextStep == "search")
            {
                finalResult = await PerformSearchWorkflow(analysisResult, cancellationToken);
            }
            else
            {
                finalResult = await PerformDirectRetrievalWorkflow(analysisResult, cancellationToken);
            }

            // Add token usage to final result
            finalResult.TokenUsage = tokenUsage;
            return finalResult;
        }

        private async Task<ContentAggregationResult?> AttemptDirectHitAsync(QueryAnalysis analysis, CancellationToken cancellationToken)
        {
            _logger.LogInformation("Attempting Direct Hit strategy for {Jurisdiction} {BillType}{BillNumber}", analysis.Jurisdiction, analysis.BillType, analysis.BillNumber);

            var sourceDetailsList = await _kernel.InvokeAsync<List<SourceUrlDetails>>(
                _kernel.Plugins["LegislativeDataSourcePlugin"]["GetOfficialDomainsByDetectionText"],
                new() { { "text", analysis.Jurisdiction } },
                cancellationToken: cancellationToken
            );

            var source = sourceDetailsList?.FirstOrDefault();
            if (source is null || !source.UrlPatterns.TryGetValue("overview", out var overviewPattern) || string.IsNullOrEmpty(overviewPattern))
            {
                _logger.LogInformation("No overview URL pattern found for this jurisdiction. Skipping Direct Hit.");
                return null;
            }

            // Get overview URL candidates using UrlBuilder or fallback to legacy method
            var overviewUrlCandidates = await BuildOverviewUrlCandidatesAsync(source, analysis, overviewPattern, cancellationToken);
            
            var httpClient = _httpClientFactory.CreateClient("ContentScraping");

            // Try each overview URL candidate
            foreach (var overviewUrl in overviewUrlCandidates)
            {
                _logger.LogInformation("Attempting overview URL: {Url}", overviewUrl);

                var overviewHtml = await ContentParser.GetTextContentAsync(overviewUrl, httpClient, returnRawHtml: true, cancellationToken);

                if (string.IsNullOrEmpty(overviewHtml))
                {
                    _logger.LogWarning("Failed to download overview page content from {Url}", overviewUrl);
                    continue; // Try next URL candidate
                }

                var linkFinderFunction = _kernel.Plugins["LinkFinderPlugin"]["FindLatestVersionLink"];
                var linkResultJson = await _kernel.InvokeAsync<string>(
                    linkFinderFunction,
                    new() { { "input", overviewHtml } },
                    cancellationToken: cancellationToken
                );

                if (string.IsNullOrEmpty(linkResultJson)) continue;

                var linkResult = JsonSerializer.Deserialize<LinkFinderResult>(linkResultJson);
                if (linkResult is null || string.IsNullOrEmpty(linkResult.Url))
                {
                    _logger.LogInformation("Link finder agent could not identify a definitive latest version link for {Url}", overviewUrl);
                    continue; // Try next URL candidate
                }

                var absoluteUrl = new Uri(new Uri(overviewUrl), linkResult.Url).ToString();
                _logger.LogInformation("Found potential latest version link via Direct Hit: {Url}", absoluteUrl);

                var content = await ContentParser.GetTextContentAsync(absoluteUrl, httpClient, cancellationToken: cancellationToken);
                if (string.IsNullOrEmpty(content))
                {
                    _logger.LogWarning("Failed to retrieve content from latest version URL: {Url}", absoluteUrl);
                    continue;
                }

                var verification = await VerifyContentAsync(content, analysis, cancellationToken);
                if (verification is not null && verification.IsBill)
                {
                    _logger.LogInformation("Successfully verified bill content from overview URL: {OverviewUrl}", overviewUrl);
                    return new ContentAggregationResult
                    {
                        Content = content,
                        SourceUrl = absoluteUrl,
                        Version = verification.VersionName
                    };
                }
            }

            return null; // All URL candidates failed
        }

        private async Task<string[]> BuildOverviewUrlCandidatesAsync(SourceUrlDetails source, QueryAnalysis analysis, string fallbackPattern, CancellationToken cancellationToken)
        {
            // Check if UrlBuilder is configured for this source
            if (source.UrlBuilderConfig.HasValue)
            {
                try
                {
                    var urlBuilderConfig = source.UrlBuilderConfig.Value;
                    
                    if (urlBuilderConfig.TryGetProperty("prompt", out var promptElement))
                    {
                        var prompt = promptElement.GetString();
                        if (!string.IsNullOrEmpty(prompt))
                        {
                            _logger.LogInformation("Using UrlBuilder plugin for URL construction");

                            // Prepare metadata as JSON string
                            var metadataJson = JsonSerializer.Serialize(source.Metadata);

                            // Invoke the UrlBuilder plugin
                            var urlCandidatesJson = await _kernel.InvokeAsync<string>(
                                _kernel.Plugins["UrlBuilderPlugin"]["BuildUrl"],
                                new()
                                {
                                    { "instructions", prompt },
                                    { "jurisdiction", analysis.Jurisdiction },
                                    { "billType", analysis.BillType },
                                    { "billNumber", analysis.BillNumber },
                                    { "fullBill", $"{analysis.BillType}{analysis.BillNumber}" },
                                    { "metadata", metadataJson }
                                },
                                cancellationToken: cancellationToken
                            );

                            if (!string.IsNullOrEmpty(urlCandidatesJson))
                            {
                                // Parse the JSON array of URL candidates
                                var urlCandidates = JsonSerializer.Deserialize<string[]>(urlCandidatesJson);
                                if (urlCandidates is not null && urlCandidates.Length > 0)
                                {
                                    _logger.LogInformation("UrlBuilder plugin returned {Count} URL candidates", urlCandidates.Length);
                                    
                                    // Validate URLs and ensure they're complete
                                    var validUrls = new List<string>();
                                    foreach (var url in urlCandidates)
                                    {
                                        if (Uri.IsWellFormedUriString(url, UriKind.Absolute))
                                        {
                                            validUrls.Add(url);
                                        }
                                        else if (!string.IsNullOrEmpty(url) && url.StartsWith("/"))
                                        {
                                            // Relative URL, make it absolute
                                            var absoluteUrl = new Uri(new Uri(source.BaseUrl), url).ToString();
                                            validUrls.Add(absoluteUrl);
                                        }
                                        else
                                        {
                                            _logger.LogWarning("Invalid URL candidate from UrlBuilder: {Url}", url);
                                        }
                                    }

                                    if (validUrls.Count > 0)
                                    {
                                        return validUrls.ToArray();
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "UrlBuilder plugin failed, falling back to legacy method");
                }
            }

            // Fallback to legacy string replacement method
            _logger.LogInformation("Using legacy string replacement for URL construction");
            var legacyUrl = fallbackPattern
                .Replace("{fullBill}", $"{analysis.BillType}{analysis.BillNumber}")
                .Replace("{billType}", analysis.BillType)
                .Replace("{billNumber}", analysis.BillNumber);

            return new[] { legacyUrl };
        }

        private async Task<ContentAggregationResult> PerformSearchWorkflow(QueryAnalysis analysis, CancellationToken cancellationToken)
        {
            var currentQuery = analysis.Query;
            var results = new ContentAggregationResult();

            for (int attempt = 1; attempt <= 3; attempt++)
            {
               ////// _logger.LogInformation("Performing search workflow for: \\"{ Query}\\". Attempt {AttemptNumber} of 3.", currentQuery, attempt);

            var sourceDetails = await _kernel.InvokeAsync<List<SourceUrlDetails>>(
                _kernel.Plugins["LegislativeDataSourcePlugin"]["GetOfficialDomainsByDetectionText"],
                new() { { "text", analysis.Jurisdiction } },
                cancellationToken: cancellationToken
            );

            var domains = new List<string>();
            if (sourceDetails is not null && sourceDetails.Count > 0)
            {
                domains = sourceDetails.Select(s => new Uri(s.BaseUrl).Host).Distinct().ToList();
                _logger.LogInformation("Restricting search to {Count} official domains.", domains.Count);
            }

            var searchResponse = await _tavilyClient.SearchAsync(currentQuery, domains, cancellationToken);

            if (searchResponse?.Results is null || searchResponse.Results.Count == 0)
            {
                _logger.LogWarning("Tavily search returned no results for this attempt.");
            }
            else
            {
                _logger.LogInformation("Tavily search returned {Count} results. Verifying content...", searchResponse.Results.Count);
                var verifiedMatches = new List<SearchResult>();

                foreach (var result in searchResponse.Results)
                {
                    if (string.IsNullOrEmpty(result.Content)) continue;

                    var verification = await VerifyContentAsync(result.Content, analysis, cancellationToken);

                    if (verification is not null && verification.ConfidenceScore > 0.8 && verification.IsCurrentSession)
                    {
                        if (verification.IsBill)
                        {
                            _logger.LogInformation("Found high-confidence bill match at {Url} with version {Version}", result.Url, verification.VersionName);
                            verifiedMatches.Add(new SearchResult
                            {
                                Title = result.Title,
                                Content = result.Content,
                                Url = result.Url,
                                RelevanceScore = (float)result.Score,
                                VerifiedVersion = verification.VersionName,
                                IsLatestVerifiedVersion = verification.IsLatestVersion
                            });
                        }
                        else if (verification.IsLandingPage)
                        {
                            _logger.LogInformation("Identified a landing page. Performing deep scrape of {Url}", result.Url);
                            await ProcessLandingPageAsync(result.Content, result.Url, analysis, verifiedMatches, cancellationToken);
                        }
                    }
                }
                results.SearchResults.AddRange(verifiedMatches);
            }

            if (results.SearchResults.Count > 0)
            {
                _logger.LogInformation("Found {Count} potential matches in this attempt.", results.SearchResults.Count);
                break;
            }

            if (attempt < 3)
            {
                _logger.LogInformation("No definitive results found. Refining query for next attempt.");
                var refinementFunction = _kernel.Plugins["QueryPlugin"]["SuggestRefinement"];
                var refinedQuery = await _kernel.InvokeAsync<string>(
                    refinementFunction,
                    new() { { "input", currentQuery } },
                    cancellationToken: cancellationToken
                );
                if (!string.IsNullOrEmpty(refinedQuery))
                {
                    currentQuery = refinedQuery.Trim();
                }
            }
        }

              if (results.SearchResults.Count > 1)
              {
                  _logger.LogInformation("Synthesizing {Count} high-confidence matches to find the latest version.", results.SearchResults.Count);
                  var synthesisFunction = _kernel.Plugins["SynthesisPlugin"]["FindLatestVersion"];
        var synthesisInput = JsonSerializer.Serialize(results.SearchResults);

        var synthesisResultJson = await _kernel.InvokeAsync<string>(
            synthesisFunction,
            new() { { "input", synthesisInput } },
            cancellationToken: cancellationToken
        );

                  if (!string.IsNullOrEmpty(synthesisResultJson))
                  {
                      var synthesisResult = JsonSerializer.Deserialize<SynthesisResult>(synthesisResultJson);
                      if (synthesisResult is not null && !string.IsNullOrEmpty(synthesisResult.LatestUrl))
                      {
                          results.SearchResults.RemoveAll(r => r.Url != synthesisResult.LatestUrl);
                          _logger.LogInformation("Synthesis complete. Latest version identified at: {Url}", synthesisResult.LatestUrl);
                      }
}
              }

              return results.SearchResults.Count > 0 ? results : new ContentAggregationResult { Error = "Could not find a high-confidence match after 3 attempts." };
          }

        private async Task ProcessLandingPageAsync(string pageHtml, string baseUrl, QueryAnalysis analysis, List<SearchResult> foundResults, CancellationToken cancellationToken)
            {
                var doc = new HtmlAgilityPack.HtmlDocument();
                doc.LoadHtml(pageHtml);
            var links = new List<string>();
            try
            {
                 links = doc.DocumentNode.SelectNodes("//a[@href]")
                    .Select(a => a.GetAttributeValue("href", string.Empty))
                    .Where(href => !string.IsNullOrEmpty(href) && (href.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || href.EndsWith(".html", StringComparison.OrdinalIgnoreCase)))
                    .ToList();
            }
            catch (Exception e)
            {
                _logger.LogInformation("Error loading html to parser. {ex}", e.Message);
               
            } 

                foreach (var link in links)
                {
                    var absoluteUrl = new Uri(new Uri(baseUrl), link).ToString();
                    _logger.LogInformation("Scraping linked document: {Url}", absoluteUrl);

                    var httpClient = _httpClientFactory.CreateClient("ContentScraping");
                    var content = await ContentParser.GetTextContentAsync(absoluteUrl, httpClient, cancellationToken: cancellationToken);

                    if (string.IsNullOrEmpty(content))
                    {
                        _logger.LogWarning("Failed to retrieve content from landing page link: {Url}", absoluteUrl);
                        continue;
                    }

                    var verification = await VerifyContentAsync(content, analysis, cancellationToken);
                    if (verification is not null && verification.IsBill && verification.IsCurrentSession && verification.ConfidenceScore > 0.9) // Higher threshold for deep scrapes
                    {
                        _logger.LogInformation("Found high-confidence match from landing page link at {Url} with version {Version}", absoluteUrl, verification.VersionName);
                        foundResults.Add(new SearchResult
                        {
                            Title = $"Scraped from {baseUrl}",
                            Content = content,
                            Url = absoluteUrl,
                            RelevanceScore = (float)verification.ConfidenceScore, // Use confidence as relevance
                            VerifiedVersion = verification.VersionName,
                            IsLatestVerifiedVersion = verification.IsLatestVersion
                        });
                    }
                }
}

        private record SynthesisResult([property: JsonPropertyName("latest_url")] string LatestUrl);
        private record LinkFinderResult([property: JsonPropertyName("url")] string? Url);

        private async Task<ContentAggregationResult> PerformDirectRetrievalWorkflow(QueryAnalysis analysis, CancellationToken cancellationToken)
{
    if (string.IsNullOrEmpty(analysis.Url))
    {
        return new ContentAggregationResult { Error = "No URL provided for direct retrieval." };
    }

    _logger.LogInformation("Performing direct retrieval from: {Url}", analysis.Url);

    var httpClient = _httpClientFactory.CreateClient("ContentScraping");
    var content = await ContentParser.GetTextContentAsync(analysis.Url, httpClient, cancellationToken: cancellationToken);

    if (string.IsNullOrEmpty(content))
    {
        return new ContentAggregationResult { Error = "Failed to retrieve or parse content from the URL." };
    }

    var verification = await VerifyContentAsync(content, analysis, cancellationToken);

    if (verification is not null && (verification.IsBill || verification.IsLandingPage))
    {
        _logger.LogInformation("Successfully retrieved and verified content from {Url}", analysis.Url);
        return new ContentAggregationResult
        {
            Content = content,
            SourceUrl = analysis.Url,
            Version = verification.VersionName
        };
    }

    return new ContentAggregationResult { Error = "Could not verify the content from the provided URL." };
}

        private async Task<VerificationResult?> VerifyContentAsync(string content, QueryAnalysis analysis, CancellationToken cancellationToken)
{
    _logger.LogInformation("Verifying content for bill: {BillId}", analysis.BillNumber);

    var verifierFunction = _kernel.Plugins["VerificationPlugin"]["VerifyContent"];
    var arguments = new KernelArguments
              {
                  { "jurisdiction", analysis.Jurisdiction },
                  { "bill_id", $"{analysis.BillType}{analysis.BillNumber}" },
                  { "content", content },
                  { "today", DateTime.UtcNow.ToString("MM-dd-yyyy") }
              };

    var verificationJson = await _kernel.InvokeAsync<string>(
        verifierFunction,
        arguments,
        cancellationToken: cancellationToken
    );

    if (string.IsNullOrEmpty(verificationJson))
    {
        _logger.LogWarning("Verification agent returned an empty response.");
        return null;
    }

    return JsonSerializer.Deserialize<VerificationResult>(verificationJson);
}

        private static TokenUsageSummary ExtractTokenUsage(FunctionResult functionResult)
        {
            if (functionResult.Metadata?.ContainsKey("Usage") == true)
            {
                var usage = functionResult.Metadata["Usage"];
                if (usage is TokenUsage tokenUsage)
                {
                    return new TokenUsageSummary
                    {
                        InputTokens = tokenUsage.InputTokens ?? 0,
                        OutputTokens = tokenUsage.OutputTokens ?? 0,
                        TotalTokens = tokenUsage.TotalTokens ?? 0
                    };
                }
            }
            return TokenUsageSummary.Empty;
        }
      }
  }