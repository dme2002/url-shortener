using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using UrlShortener.Application.ApiKeys;
using UrlShortener.Application.Common;
using UrlShortener.Application.ShortUrls;
using UrlShortener.Domain.Codes;

namespace UrlShortener.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<ShortenerOptions>>().Value;
            return new ShortCodeEncoder(options.CodeMultiplier!.Value, options.CodeOffset!.Value);
        });
        services.AddScoped<CreateShortUrlHandler>();
        services.AddScoped<ResolveShortUrlHandler>();
        services.AddScoped<GetShortUrlStatsHandler>();
        services.AddScoped<CreateApiKeyHandler>();
        services.AddScoped<RevokeApiKeyHandler>();
        services.AddScoped<AuthenticateApiKeyHandler>();
        return services;
    }
}
