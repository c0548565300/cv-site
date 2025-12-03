using System;
using GitHubService.Interfaces;
using GitHubService.Models;
using GitHubService.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Octokit;

namespace GitHubService.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddGitHubService(this IServiceCollection services, IConfiguration configuration)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (configuration == null)
            {
                throw new ArgumentNullException(nameof(configuration));
            }

            // Register GitHub settings
            services.Configure<GitHubSettings>(configuration.GetSection("GitHub"));
            services.AddOptions<GitHubSettings>()
                .Bind(configuration.GetSection("GitHub"))
                .Validate(s => !string.IsNullOrWhiteSpace(s.Username), "GitHub:Username is required");
            services.PostConfigure<GitHubSettings>(opts =>
            {
                if (string.IsNullOrWhiteSpace(opts.Token))
                {
                    // No token provided: API requests may be rate-limited.
                    // We log later when resolving the service/client if needed.
                }
            });
            
            // Register GitHub client as a singleton
            services.AddSingleton<IGitHubClient>(provider =>
            {
                var settings = provider.GetRequiredService<IOptions<GitHubSettings>>().Value;
                var client = new GitHubClient(new ProductHeaderValue("CvSite"));
                
                if (!string.IsNullOrEmpty(settings.Token))
                {
                    client.Credentials = new Credentials(settings.Token);
                }
                
                return client;
            });
            
            // Register GitHub service
            services.AddScoped<IGitHubService, Services.GitHubService>();

            return services;
        }
    }
}
