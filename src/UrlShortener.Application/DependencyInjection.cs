using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UrlShortener.Application.ShortUrls;

namespace UrlShortener.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<CreateShortUrlHandler>();
        services.AddScoped<ResolveShortUrlHandler>();
        services.AddScoped<GetShortUrlStatsHandler>();
        return services;
    }
}
