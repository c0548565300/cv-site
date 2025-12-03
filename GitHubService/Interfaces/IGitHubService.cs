using System.Collections.Generic;
using System.Threading.Tasks;
using Octokit;

namespace GitHubService.Interfaces
{
    /// <summary>
    /// Defines the contract for GitHub service operations
    /// </summary>
    public interface IGitHubService
    {
        /// <summary>
        /// Gets the portfolio of repositories for the authenticated user
        /// </summary>
        /// <returns>A collection of GitHub repositories</returns>
        /// <exception cref="System.InvalidOperationException">Thrown when GitHub username is not configured</exception>
        /// <exception cref="Octokit.ApiException">Thrown when the GitHub API request fails</exception>
        Task<IReadOnlyList<Repository>> GetPortfolioAsync();

        /// <summary>
        /// Searches for repositories based on the specified criteria
        /// </summary>
        /// <param name="name">Optional repository name to search for</param>
        /// <param name="language">Optional programming language to filter by</param>
        /// <param name="username">Optional username to filter by</param>
        /// <returns>A collection of repositories matching the search criteria</returns>
        /// <exception cref="Octokit.ApiException">Thrown when the GitHub API request fails</exception>
        Task<IReadOnlyList<Repository>> SearchRepositoriesAsync(string? name = null, string? language = null, string? username = null);
    }
}
