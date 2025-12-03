using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GitHubService.Models;
using Microsoft.Extensions.Options;
using Octokit;

namespace CvSite.API.Services
{
    public class PortfolioFreshnessChecker : IPortfolioFreshnessChecker
    {
        private readonly IGitHubClient _gitHubClient;
        private readonly IOptions<GitHubSettings> _settings;

        public PortfolioFreshnessChecker(IGitHubClient gitHubClient, IOptions<GitHubSettings> settings)
        {
            _gitHubClient = gitHubClient;
            _settings = settings;
        }

        public async Task<bool> IsCacheStaleAsync(DateTimeOffset cachedLastUpdatedAt, string username, CancellationToken cancellationToken = default)
        {
            // Basic implementation: fetch repos and compare max UpdatedAt
            var latestRepos = await _gitHubClient.Repository.GetAllForUser(username);
            if (latestRepos == null || latestRepos.Count == 0)
            {
                return false;
            }

            var latestUpdatedAt = latestRepos.Max(r => r.UpdatedAt);
            return latestUpdatedAt > cachedLastUpdatedAt;
        }
    }
}
