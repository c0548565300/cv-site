using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CvSite.API.Dtos;
using Octokit;

namespace CvSite.API.Services
{
    public interface IPortfolioEnricher
    {
        Task<List<RepositoryDto>> EnrichAsync(IReadOnlyList<Repository> repositories, CancellationToken cancellationToken = default);
    }
}
