using UrlShortener.Application.ApiKeys;

namespace UrlShortener.Api.Commands;

/// <summary>
/// Administración de claves por línea de comandos, a propósito sin endpoint HTTP:
/// quien puede crear claves es quien tiene acceso al servidor.
/// </summary>
internal static class ApiKeyCommands
{
    public const string Name = "api-keys";

    private const string Usage = """
        Uso:
          api-keys create <nombre>   Crea una clave y la muestra una sola vez
          api-keys revoke <nombre>   Revoca una clave; sus links siguen redirigiendo
        """;

    /// <summary>Devuelve el código de salida del proceso.</summary>
    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        await using var scope = services.CreateAsyncScope();

        switch (args)
        {
            case ["create", var name]:
            {
                var result = await scope.ServiceProvider.GetRequiredService<CreateApiKeyHandler>().HandleAsync(name, default);
                if (!result.IsSuccess)
                    return Fail(result.Error!.Message);

                Console.WriteLine($"Clave creada para '{result.Value.Name}'. Guárdala ahora, no se puede volver a mostrar:");
                Console.WriteLine();
                Console.WriteLine(result.Value.Key);
                Console.WriteLine();
                if (result.Value.ClaimedLinks > 0)
                    Console.WriteLine($"Links sin dueño asignados a esta clave: {result.Value.ClaimedLinks}");
                return 0;
            }
            case ["revoke", var name]:
            {
                var result = await scope.ServiceProvider.GetRequiredService<RevokeApiKeyHandler>().HandleAsync(name, default);
                if (!result.IsSuccess)
                    return Fail(result.Error!.Message);

                Console.WriteLine($"Clave '{result.Value}' revocada.");
                return 0;
            }
            default:
                return Fail(Usage);
        }
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 1;
    }
}
