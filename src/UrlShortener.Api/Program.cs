using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi.Models;
using UrlShortener.Api.Auth;
using UrlShortener.Api.Commands;
using UrlShortener.Api.Endpoints;
using UrlShortener.Application;
using UrlShortener.Application.Common;
using UrlShortener.Domain.Codes;
using UrlShortener.Infrastructure;

// "codes generate" va primero porque sirve para crear la configuración que el resto exige
if (args is ["codes", "generate"])
{
    var (multiplier, offset) = ShortCodeEncoder.GenerateParameters();
    Console.WriteLine($"CODE_MULTIPLIER={multiplier}");
    Console.WriteLine($"CODE_OFFSET={offset}");
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<ShortenerOptions>()
    .Bind(builder.Configuration.GetSection(ShortenerOptions.SectionName))
    .Validate(
        o => o is { CodeMultiplier: { } multiplier, CodeOffset: { } offset } && ShortCodeEncoder.IsValid(multiplier, offset),
        "Faltan Shortener:CodeMultiplier y Shortener:CodeOffset, o no son válidos. Genera un par con: codes generate")
    .ValidateOnStart();

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition(ApiKeyAuthenticationHandler.SchemeName, new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Name = ApiKeyAuthenticationHandler.HeaderName
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [new OpenApiSecurityScheme
        {
            Reference = new OpenApiReference
            {
                Type = ReferenceType.SecurityScheme,
                Id = ApiKeyAuthenticationHandler.SchemeName
            }
        }] = []
    });
});
builder.Services.AddHealthChecks();

builder.Services
    .AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, null);
builder.Services.AddAuthorization();

// Límite por API key, o por IP si la petición no trae una válida. Las redirecciones no se
// limitan aquí (en producción eso lo haría el WAF/CDN)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.CreateLink, httpContext => PerClientPerMinute(httpContext, 20));
    options.AddPolicy(RateLimitPolicies.Stats, httpContext => PerClientPerMinute(httpContext, 60));

    static RateLimitPartition<string> PerClientPerMinute(HttpContext httpContext, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.Identity is { IsAuthenticated: true }
                ? $"key:{httpContext.User.GetApiKeyId()}"
                : $"ip:{httpContext.Connection.RemoteIpAddress}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
});

// "api-keys ..." administra claves y termina, sin levantar el servidor
var isCommand = args is [ApiKeyCommands.Name, ..];
if (isCommand)
{
    builder.Logging
        .AddFilter((string? _, LogLevel level) => level >= LogLevel.Warning)
        // Un nombre repetido ya se informa con un mensaje claro; sin esto EF imprime además todo el stack trace
        .AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.None);
}

var app = builder.Build();

if (isCommand)
{
    await app.Services.InitializeDatabaseAsync();
    Environment.ExitCode = await ApiKeyCommands.RunAsync(app.Services, args[1..]);
    return;
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// El límite va después de autenticar (para contar por clave) y antes de autorizar
// (para que los intentos sin clave también gasten cupo)
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

await app.Services.InitializeDatabaseAsync();

app.MapHealthChecks("/health");
app.MapShortUrlEndpoints();

app.Run();

// Para pruebas de integración con WebApplicationFactory más adelante
public partial class Program { }
