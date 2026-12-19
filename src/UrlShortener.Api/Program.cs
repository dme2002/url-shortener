using System.Threading.RateLimiting;
using UrlShortener.Api.Endpoints;
using UrlShortener.Application;
using UrlShortener.Application.Common;
using UrlShortener.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ShortenerOptions>(builder.Configuration.GetSection(ShortenerOptions.SectionName));

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();

// Límite por IP solo para crear links; las redirecciones no se limitan aquí
// (en producción eso lo haría el WAF/CDN)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.CreateLink, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRateLimiter();

await app.Services.InitializeDatabaseAsync();

app.MapHealthChecks("/health");
app.MapShortUrlEndpoints();

app.Run();

// Para pruebas de integración con WebApplicationFactory más adelante
public partial class Program { }
