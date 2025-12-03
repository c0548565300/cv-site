using System;
using System.Threading;
using System.Threading.Tasks;

namespace CvSite.API.Services
{
    public interface IPortfolioFreshnessChecker
    {
        Task<bool> IsCacheStaleAsync(DateTimeOffset cachedLastUpdatedAt, string username, CancellationToken cancellationToken = default);
    }
}
