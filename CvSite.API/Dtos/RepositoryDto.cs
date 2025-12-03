using System;
using System.Collections.Generic;

namespace CvSite.API.Dtos
{
    public class RepositoryDto
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string HtmlUrl { get; set; } = string.Empty;
        public string? Language { get; set; }
        public int StargazersCount { get; set; }
        public int ForksCount { get; set; }
        public int OpenIssuesCount { get; set; }
        public DateTimeOffset? PushedAt { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
        public string? Homepage { get; set; }
        public Dictionary<string, long> Languages { get; set; } = new Dictionary<string, long>();
        public int PullRequestCount { get; set; }
        public CommitDto? LatestCommit { get; set; }
    }

    public class CommitDto
    {
        public string Sha { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTimeOffset? Date { get; set; }
        public string? AuthorName { get; set; }
        public string? AuthorEmail { get; set; }
    }
}
