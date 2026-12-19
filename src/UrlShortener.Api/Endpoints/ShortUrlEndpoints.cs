using System.Security.Claims;
using UrlShortener.Api.Auth;
using UrlShortener.Application.Common;
using UrlShortener.Application.ShortUrls;

namespace UrlShortener.Api.Endpoints;

public static class RateLimitPolicies
{
    public const string CreateLink = "create-link";
    public const string Stats = "stats";
}

public sealed record CreateShortUrlRequest(string LongUrl, string? Alias, DateTimeOffset? ExpiresAt);

public static class ShortUrlEndpoints
{
    public static IEndpointRouteBuilder MapShortUrlEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/urls", CreateAsync)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.CreateLink)
            .WithName("CreateShortUrl")
            .WithTags("Urls")
            .Produces<CreateShortUrlResult>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapGet("/api/v1/urls/{code}/stats", StatsAsync)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Stats)
            .WithName("GetShortUrlStats")
            .WithTags("Urls")
            .Produces<ShortUrlStats>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // Las rutas literales (/health, /api/...) tienen prioridad sobre este parámetro
        app.MapGet("/{code}", RedirectAsync)
            .WithName("RedirectShortUrl")
            .WithTags("Redirect")
            .Produces(StatusCodes.Status302Found)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status410Gone);

        return app;
    }

    private static async Task<IResult> CreateAsync(
        CreateShortUrlRequest request,
        ClaimsPrincipal user,
        CreateShortUrlHandler handler,
        CancellationToken ct)
    {
        var command = new CreateShortUrlCommand(request.LongUrl, request.Alias, request.ExpiresAt?.UtcDateTime, user.GetApiKeyId());
        var result = await handler.HandleAsync(command, ct);

        return result.IsSuccess
            ? Results.Created(result.Value.ShortUrl, result.Value)
            : result.Error!.ToProblem();
    }

    private static async Task<IResult> StatsAsync(
        string code,
        int? days,
        string? timeZone,
        ClaimsPrincipal user,
        GetShortUrlStatsHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(code, days, timeZone, user.GetApiKeyId(), ct);

        return result.IsSuccess
            ? Results.Ok(result.Value)
            : result.Error!.ToProblem();
    }

    private static async Task<IResult> RedirectAsync(
        string code,
        HttpRequest request,
        ResolveShortUrlHandler handler,
        CancellationToken ct)
    {
        var click = new ClickMetadata(
            request.Headers.Referer.ToString(),
            request.Headers.UserAgent.ToString());

        var result = await handler.HandleAsync(code, click, ct);

        // 302 y no 301: el 301 lo cachea el navegador y perderíamos visibilidad de los clics
        return result.IsSuccess
            ? Results.Redirect(result.Value, permanent: false)
            : result.Error!.ToProblem();
    }

    private static IResult ToProblem(this Error error) =>
        Results.Problem(
            statusCode: error.Type switch
            {
                ErrorType.Validation => StatusCodes.Status400BadRequest,
                ErrorType.Conflict => StatusCodes.Status409Conflict,
                ErrorType.NotFound => StatusCodes.Status404NotFound,
                ErrorType.Gone => StatusCodes.Status410Gone,
                _ => StatusCodes.Status500InternalServerError
            },
            title: error.Code,
            detail: error.Message);
}
