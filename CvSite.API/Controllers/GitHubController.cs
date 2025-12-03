using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using AutoMapper;
using CvSite.API.Dtos;
using CvSite.API.Services;
using GitHubService.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Octokit;
using CvSite.API.Options;

namespace CvSite.API.Controllers
{
    /// <summary>
    /// Controller for handling GitHub related operations
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Produces("application/json")]
    public class GitHubController : ControllerBase
    {
        private readonly IGitHubService _gitHubService;
        private readonly IMapper _mapper;
        private readonly IMemoryCache _cache;
        private readonly ILogger<GitHubController> _logger;
        private readonly IGitHubClient _gitHubClient;
        private readonly IOptions<GitHubService.Models.GitHubSettings> _settings;
        private readonly IPortfolioEnricher _enricher;
        private readonly IPortfolioFreshnessChecker _freshnessChecker;
        private const string PortfolioCacheKey = "GitHubPortfolio";
        private readonly MemoryCacheEntryOptions _cacheOptions;

        private sealed class PortfolioCacheEntry
        {
            public IEnumerable<RepositoryDto> Data { get; set; } = Array.Empty<RepositoryDto>();
            public DateTimeOffset LastUpdatedAt { get; set; }
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="GitHubController"/> class.
        /// </summary>
        /// <param name="gitHubService">GitHub service</param>
        /// <param name="mapper">AutoMapper instance</param>
        /// <param name="cache">Memory cache</param>
        /// <param name="logger">Logger instance</param>
        public GitHubController(
            IGitHubService gitHubService,
            IMapper mapper,
            IMemoryCache cache,
            ILogger<GitHubController> logger,
            IGitHubClient gitHubClient,
            IOptions<GitHubService.Models.GitHubSettings> settings,
            IPortfolioEnricher enricher,
            IPortfolioFreshnessChecker freshnessChecker,
            IOptions<CacheOptions> cacheOptions)
        {
            _gitHubService = gitHubService ?? throw new ArgumentNullException(nameof(gitHubService));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _gitHubClient = gitHubClient ?? throw new ArgumentNullException(nameof(gitHubClient));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _enricher = enricher ?? throw new ArgumentNullException(nameof(enricher));
            _freshnessChecker = freshnessChecker ?? throw new ArgumentNullException(nameof(freshnessChecker));
            
            // Configure cache options
            var cacheCfg = cacheOptions?.Value ?? new CacheOptions();
            _cacheOptions = new MemoryCacheEntryOptions()
                .SetSlidingExpiration(TimeSpan.FromMinutes(cacheCfg.SlidingExpirationMinutes))
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(cacheCfg.AbsoluteExpirationMinutes))
                .SetPriority(CacheItemPriority.Normal)
                .RegisterPostEvictionCallback(OnCacheEntryEvicted);
        }

        /// <summary>
        /// Gets the portfolio of repositories for the configured GitHub user
        /// </summary>
        /// <response code="200">Returns the portfolio repositories</response>
        /// <response code="500">If there is an error fetching the portfolio</response>
        [HttpGet("portfolio")]
        [ProducesResponseType(typeof(IEnumerable<RepositoryDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<IEnumerable<RepositoryDto>>> GetPortfolio(System.Threading.CancellationToken cancellationToken)
        {
            _logger.LogInformation("Fetching GitHub portfolio");
            
            try
            {
                // Try to get the portfolio from cache
                if (_cache.TryGetValue(PortfolioCacheKey, out PortfolioCacheEntry cached) && cached?.Data != null)
                {
                    // Smart refresh: check if there's any newer repo update since cached LastUpdatedAt
                    var usernameForCheck = _settings.Value.Username;
                    var isStale = false;
                    try
                    {
                        isStale = await _freshnessChecker.IsCacheStaleAsync(cached.LastUpdatedAt, usernameForCheck, cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to check latest update timestamp. Returning cached data.");
                        return Ok(cached.Data);
                    }

                    if (!isStale)
                    {
                        _logger.LogInformation("Returning portfolio from cache (no newer updates detected)");
                        return Ok(cached.Data);
                    }
                    _logger.LogInformation("Detected newer data on GitHub than cache. Refreshing…");
                }

                // If not in cache or empty, fetch from GitHub
                _logger.LogInformation("Portfolio not found in cache, fetching from GitHub");
                var repositories = await _gitHubService.GetPortfolioAsync();
                
                if (repositories == null || repositories.Count == 0)
                {
                    _logger.LogWarning("No repositories found for the portfolio");
                    return Ok(Array.Empty<RepositoryDto>());
                }
                
                // Enrich via service
                var resultList = await _enricher.EnrichAsync(repositories, cancellationToken);
                
                // Store in cache
                var maxUpdated = System.Linq.Enumerable.DefaultIfEmpty(repositories, null) != null
                    ? System.Linq.Enumerable.Max(repositories, r => r.UpdatedAt)
                    : DateTimeOffset.UtcNow;

                _cache.Set(PortfolioCacheKey, new PortfolioCacheEntry
                {
                    Data = resultList,
                    LastUpdatedAt = maxUpdated
                }, _cacheOptions);
                _logger.LogInformation("Successfully cached portfolio with {Count} repositories. LastUpdatedAt={LastUpdated}", resultList.Count, maxUpdated);
                
                return Ok(resultList);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching GitHub portfolio");
                return StatusCode(StatusCodes.Status500InternalServerError, "An error occurred while fetching the portfolio");
            }
        }

        /// <summary>
        /// Searches for repositories based on the specified criteria
        /// </summary>
        /// <param name="name">Optional repository name to search for</param>
        /// <param name="language">Optional programming language to filter by</param>
        /// <param name="username">Optional username to filter by</param>
        /// <response code="200">Returns the matching repositories</response>
        /// <response code="400">If the search request is invalid</response>
        /// <response code="500">If there is an error performing the search</response>
        [HttpGet("search")]
        [ProducesResponseType(typeof(IEnumerable<RepositoryDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<IEnumerable<RepositoryDto>>> SearchRepositories(
            [FromQuery] string? name = null,
            [FromQuery] string? language = null,
            [FromQuery] string? username = null,
            System.Threading.CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Searching repositories with parameters - Name: {Name}, Language: {Language}, Username: {Username}", 
                name ?? "Not specified", language ?? "Not specified", username ?? "Not specified");
            
            // Validate at least one search parameter is provided
            if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(language) && string.IsNullOrEmpty(username))
            {
                _logger.LogWarning("Search request with no parameters");
                return BadRequest("At least one search parameter (name, language, or username) is required");
            }

            try
            {
                var repositories = await _gitHubService.SearchRepositoriesAsync(name, language, username);
                
                if (repositories == null || repositories.Count == 0)
                {
                    _logger.LogInformation("No repositories found matching the search criteria");
                    return Ok(Array.Empty<RepositoryDto>());
                }
                
                _logger.LogInformation("Found {Count} repositories matching the search criteria", repositories.Count);
                var result = _mapper.Map<IEnumerable<RepositoryDto>>(repositories);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Invalid search parameters");
                return BadRequest(ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching repositories");
                return StatusCode(StatusCodes.Status500InternalServerError, "An error occurred while searching repositories");
            }
        }

        /// <summary>
        /// Callback method when a cache entry is evicted
        /// </summary>
        private void OnCacheEntryEvicted(object key, object? value, EvictionReason reason, object? state)
        {
            _logger.LogInformation("Cache entry {Key} was evicted. Reason: {Reason}", key, reason);
            
            // You can add additional logic here when cache entries are evicted
            // For example, you might want to log metrics or trigger a refresh
        }
    }
}
