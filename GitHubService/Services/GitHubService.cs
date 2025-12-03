using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GitHubService.Interfaces;
using GitHubService.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Octokit;

namespace GitHubService.Services
{
    /// <summary>
    /// Service for interacting with GitHub API
    /// </summary>
    public class GitHubService : IGitHubService
    {
        private readonly IGitHubClient _gitHubClient;
        private readonly IOptions<GitHubSettings> _gitHubSettings;
        private readonly ILogger<GitHubService>? _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="GitHubService"/> class.
        /// </summary>
        /// <param name="gitHubClient">GitHub client</param>
        /// <param name="gitHubSettings">GitHub settings</param>
        /// <param name="logger">Logger instance</param>
        public GitHubService(
            IGitHubClient gitHubClient,
            IOptions<GitHubSettings> gitHubSettings,
            ILogger<GitHubService> logger = null)
        {
            _gitHubClient = gitHubClient ?? throw new ArgumentNullException(nameof(gitHubClient));
            _gitHubSettings = gitHubSettings ?? throw new ArgumentNullException(nameof(gitHubSettings));
            _logger = logger;
            
            var settings = _gitHubSettings.Value;
            if (string.IsNullOrEmpty(settings.Username) && string.IsNullOrEmpty(settings.Token))
            {
                _logger?.LogWarning("GitHub username and token are not configured. Some operations may be limited.");
            }
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<Repository>> GetPortfolioAsync()
        {
            var settings = _gitHubSettings.Value;
            if (string.IsNullOrEmpty(settings.Username))
            {
                throw new InvalidOperationException("GitHub username is not configured.");
            }

            _logger?.LogInformation("Fetching repositories for user {Username}", settings.Username);
            
            try
            {
                var repositories = await _gitHubClient.Repository.GetAllForUser(settings.Username);
                _logger?.LogInformation("Found {Count} repositories for user {Username}", repositories.Count, settings.Username);
                
                // For now, just return the repositories without additional details
                // to avoid rate limiting and simplify the implementation
                return repositories;
                
                /*
                // The following code is commented out because it makes too many API calls
                // and would quickly hit GitHub's rate limits
                var repositoriesWithDetails = new List<Repository>();

                foreach (var repo in repositories)
                {
                    try
                    {
                        _logger?.LogDebug("Processing repository: {RepositoryName}", repo.Name);
                        // Get the full repository details
                        var fullRepo = await _gitHubClient.Repository.Get(repo.Id);
                        repositoriesWithDetails.Add(fullRepo);
                    }
                    catch (Exception ex)
                    {
                        _logger?.LogError(ex, "Error processing repository {RepositoryName}", repo.Name);
                        // If we can't get the full details, add the basic repo info
                        repositoriesWithDetails.Add(repo);
                    }
                }

                _logger?.LogInformation("Successfully retrieved details for {Count} repositories", repositoriesWithDetails.Count);
                return repositoriesWithDetails.AsReadOnly();
                */
            }
            catch (RateLimitExceededException ex)
            {
                _logger?.LogError(ex, "GitHub API rate limit exceeded");
                throw new InvalidOperationException("GitHub API rate limit exceeded. Please try again later.", ex);
            }
            catch (AuthorizationException ex)
            {
                _logger?.LogError(ex, "GitHub API authorization failed");
                throw new UnauthorizedAccessException("Failed to authenticate with GitHub. Please check your credentials.", ex);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error fetching repositories for user {Username}", settings.Username);
                throw new InvalidOperationException("An error occurred while fetching repositories from GitHub. Please try again later.", ex);
            }
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<Repository>> SearchRepositoriesAsync(string? name = null, string? language = null, string? username = null)
        {
            if (string.IsNullOrEmpty(name) && string.IsNullOrEmpty(language) && string.IsNullOrEmpty(username))
            {
                throw new ArgumentException("At least one search parameter (name, language, or username) is required");
            }

            // Build the search query
            var searchTerms = new List<string>();
            
            if (!string.IsNullOrEmpty(name))
            {
                searchTerms.Add($"{name} in:name,description,readme");
            }
            
            if (!string.IsNullOrEmpty(username))
            {
                searchTerms.Add($"user:{username}");
            }
            
            if (!string.IsNullOrEmpty(language))
            {
                searchTerms.Add($"language:{language.ToLower()}");
            }
            
            var searchQuery = string.Join(" ", searchTerms);
            var searchRequest = new SearchRepositoriesRequest(searchQuery);

            _logger?.LogInformation("Searching repositories with query: {Query}", searchQuery);

            try
            {
                var searchResult = await _gitHubClient.Search.SearchRepo(searchRequest);
                _logger?.LogInformation("Found {Count} repositories matching the search criteria", searchResult.Items.Count);
                return searchResult.Items;
            }
            catch (RateLimitExceededException ex)
            {
                _logger?.LogError(ex, "GitHub API rate limit exceeded during search");
                throw new InvalidOperationException("GitHub API rate limit exceeded. Please try again later.", ex);
            }
            catch (AuthorizationException ex)
            {
                _logger?.LogError(ex, "GitHub API authorization failed during search");
                throw new UnauthorizedAccessException("Failed to authenticate with GitHub. Please check your credentials.", ex);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error searching repositories");
                throw new InvalidOperationException("An error occurred while searching repositories on GitHub. Please try again later.", ex);
            }
        }

        // This method is no longer needed as we're using the basic repository information
        // to avoid making too many API calls and hitting rate limits
        /*
        private async Task<Repository> GetRepositoryWithDetailsAsync(Repository repo)
        {
            try
            {
                // Get additional repository details
                var languages = await _gitHubClient.Repository.GetAllLanguages(repo.Id);
                var commits = await _gitHubClient.Repository.Commit.GetAll(repo.Id);
                var latestCommit = commits.FirstOrDefault();
                var pullRequests = await _gitHubClient.PullRequest.GetAllForRepository(repo.Id);
                var stargazers = await _gitHubClient.Activity.Starring.GetAllStargazers(repo.Id);

                // Return the repository with the additional details
                // Note: This is a simplified version that just returns the basic repository info
                // In a real application, you would map the additional details to a DTO
                return repo;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error getting details for repository {RepositoryName}", repo.Name);
                // Return the basic repository info if we can't get the details
                return repo;
            }
        }
        */
    }
}
