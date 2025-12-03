using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GitHubService.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Octokit;

namespace CvSite.API.Decorators
{
    public class CachedGitHubService : IGitHubService
    {
        private readonly IGitHubService _inner;
        private readonly IMemoryCache _cache;
        private readonly ILogger<CachedGitHubService> _logger;
        private const string PortfolioCacheKey = "GitHubPortfolio:Service";

        public CachedGitHubService(
            IGitHubService inner,
            IMemoryCache cache,
            ILogger<CachedGitHubService> logger)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<IReadOnlyList<Repository>> GetPortfolioAsync()
        {
            if (_cache.TryGetValue(PortfolioCacheKey, out IReadOnlyList<Repository>? cached) && cached != null)
            {
                _logger.LogDebug("Returning portfolio from CachedGitHubService cache");
                return cached;
            }

            var data = await _inner.GetPortfolioAsync();
            data ??= Array.Empty<Repository>();

            var options = new MemoryCacheEntryOptions()
                .SetSlidingExpiration(TimeSpan.FromMinutes(15))
                .SetAbsoluteExpiration(TimeSpan.FromHours(1));

            _cache.Set(PortfolioCacheKey, data, options);
            _logger.LogInformation("Cached portfolio in CachedGitHubService with {Count} items", data?.Count ?? 0);
            return data;
        }

        public Task<IReadOnlyList<Repository>> SearchRepositoriesAsync(string? name = null, string? language = null, string? username = null)
        {
            // No caching here by default; just forward the call
            return _inner.SearchRepositoriesAsync(name, language, username);
        }
    }
}
