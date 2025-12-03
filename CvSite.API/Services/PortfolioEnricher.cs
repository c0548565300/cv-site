using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using CvSite.API.Dtos;
using GitHubService.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using CvSite.API.Options;
using Octokit;

namespace CvSite.API.Services
{
    public class PortfolioEnricher : IPortfolioEnricher
    {
        private readonly IGitHubClient _gitHubClient;
        private readonly IOptions<GitHubSettings> _settings;
        private readonly IMapper _mapper;
        private readonly ILogger<PortfolioEnricher> _logger;
        private readonly int _maxConcurrency;

        public PortfolioEnricher(
            IGitHubClient gitHubClient,
            IOptions<GitHubSettings> settings,
            IMapper mapper,
            ILogger<PortfolioEnricher> logger,
            IOptions<EnrichmentOptions> options = null)
        {
            _gitHubClient = gitHubClient ?? throw new ArgumentNullException(nameof(gitHubClient));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _maxConcurrency = options?.Value?.MaxDegreeOfParallelism > 0 ? options.Value.MaxDegreeOfParallelism : 4;
        }

        public async Task<List<RepositoryDto>> EnrichAsync(IReadOnlyList<Repository> repositories, CancellationToken cancellationToken = default)
        {
            var result = new List<RepositoryDto>(repositories.Count);
            var owner = _settings.Value.Username;
            using var throttler = new System.Threading.SemaphoreSlim(_maxConcurrency);
            var tasks = new List<Task>();

            foreach (var repo in repositories)
            {
                await throttler.WaitAsync(cancellationToken).ConfigureAwait(false);
                tasks.Add(Task.Run(async () =>
                {
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var dto = _mapper.Map<RepositoryDto>(repo);

                        // Languages
                        var langs = await _gitHubClient.Repository.GetAllLanguages(owner, repo.Name).ConfigureAwait(false);
                        if (langs != null)
                        {
                            foreach (var lang in langs)
                            {
                                dto.Languages[lang.Name] = lang.NumberOfBytes;
                            }
                        }

                        // Latest commit
                        var commits = await _gitHubClient.Repository.Commit.GetAll(owner, repo.Name).ConfigureAwait(false);
                        var latest = commits != null ? commits.OrderByDescending(c => c.Commit?.Author?.Date).FirstOrDefault() : null;
                        if (latest != null)
                        {
                            dto.LatestCommit = new CommitDto
                            {
                                Sha = latest.Sha,
                                Message = latest.Commit?.Message ?? string.Empty,
                                Date = latest.Commit?.Author?.Date,
                                AuthorName = latest.Commit?.Author?.Name,
                                AuthorEmail = latest.Commit?.Author?.Email
                            };
                        }

                        // Pull requests count (all states)
                        var prRequest = new PullRequestRequest
                        {
                            State = ItemStateFilter.All
                        };
                        var prs = await _gitHubClient.PullRequest.GetAllForRepository(owner, repo.Name, prRequest).ConfigureAwait(false);
                        dto.PullRequestCount = prs?.Count ?? 0;

                        lock (result)
                        {
                            result.Add(dto);
                        }
                    }
                    catch (RateLimitExceededException ex)
                    {
                        _logger.LogWarning(ex, "Rate limit hit while enriching repo {Repo}", repo.Name);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to enrich repo {Repo}", repo.Name);
                    }
                    finally
                    {
                        throttler.Release();
                    }
                }, cancellationToken));
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
            return result;
        }
    }
}
