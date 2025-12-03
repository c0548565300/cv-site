using System.Text.Json.Serialization;
using AutoMapper;
using CvSite.API.Mappings;
using GitHubService.Extensions;
using Scrutor;
using CvSite.API.Decorators;
using CvSite.API.Services;
using CvSite.API.Options;
using Microsoft.Extensions.Caching.Memory;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { Title = "CV Site API", Version = "v1" });
});

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

// Add AutoMapper
builder.Services.AddAutoMapper(typeof(MappingProfile).Assembly);

// Add Memory Cache
builder.Services.AddMemoryCache();

// Add GitHub Service
builder.Services.AddGitHubService(builder.Configuration);
// Decorate with caching using Scrutor
builder.Services.Decorate<GitHubService.Interfaces.IGitHubService, CachedGitHubService>();

// Add portfolio enricher
builder.Services.AddScoped<IPortfolioEnricher, PortfolioEnricher>();
builder.Services.AddScoped<IPortfolioFreshnessChecker, PortfolioFreshnessChecker>();

// Bind enrichment options
builder.Services.Configure<EnrichmentOptions>(builder.Configuration.GetSection("Enrichment"));
// Bind cache ttl options
builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection("Cache"));

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "CV Site API v1"));
}

// In Development we only listen on HTTP (per current hosting output), so avoid redirecting to HTTPS
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

app.Run();
