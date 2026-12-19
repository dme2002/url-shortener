using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using UrlShortener.Application.ApiKeys;

namespace UrlShortener.Api.Auth;

/// <summary>Autentica con el encabezado X-Api-Key. El ID de la clave queda como NameIdentifier.</summary>
internal sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AuthenticateApiKeyHandler authenticate)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var header))
            return AuthenticateResult.NoResult();

        if (await authenticate.HandleAsync(header.ToString(), Context.RequestAborted) is not { } apiKeyId)
            return AuthenticateResult.Fail("API key inválida o revocada.");

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, apiKeyId.ToString())], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = SchemeName;
        return Results.Problem(
            statusCode: StatusCodes.Status401Unauthorized,
            title: "api_key.unauthorized",
            detail: $"Falta una API key válida en el encabezado {HeaderName}.").ExecuteAsync(Context);
    }
}

internal static class ClaimsPrincipalExtensions
{
    /// <summary>Solo para peticiones ya autenticadas, donde la clave siempre existe.</summary>
    public static long GetApiKeyId(this ClaimsPrincipal user) =>
        long.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
