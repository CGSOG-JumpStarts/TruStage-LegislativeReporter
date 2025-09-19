using LegislativeReporter.Infrastructure.Tavily.Models;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;
using System.Text.Json;

namespace LegislativeReporter.Infrastructure.Tavily.Clients
{
    public class TavilyHttpClient
    {
        private readonly HttpClient _httpClient;
        private readonly TavilyOptions _options;
        private readonly JsonSerializerOptions _jsonOptions;

        public TavilyHttpClient(HttpClient httpClient, IOptions<TavilyOptions> options)
        {
            _httpClient = httpClient;
            _options = options.Value;
            _jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            // Add authentication header
            if (!string.IsNullOrEmpty(_options.ApiKey))
            {
                _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_options.ApiKey}");
            }
        }

        public async Task<TavilySearchResponse> SearchAsync(string query, List<string>? includeDomains, CancellationToken cancellationToken = default)
        {
            var request = new
            {
                query = query,
                max_results = _options.MaxResults,
                search_depth = "advanced",
                include_answer = "advanced",
                include_raw_content = "text",
                chunks_per_source = 5,
                include_domains = includeDomains
            };

            var response = await _httpClient.PostAsJsonAsync(
                $"{_options.BaseUrl}/search",
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<TavilySearchResponse>(_jsonOptions, cancellationToken)
                ?? throw new InvalidOperationException("Failed to deserialize Tavily response");
            return result;
        }
    }
}
