namespace UrlShortener.Domain.Codes;

/// <summary>
/// Convierte un ID numérico secuencial en un código de 7 caracteres que no se ve secuencial.
/// Usa una permutación afín (id * A + B) mod 62^7, que es biyectiva porque A y 62^7 son coprimos,
/// así que dos IDs distintos nunca producen el mismo código.
/// Ojo: esto ofusca, no cifra. Sirve para que no se puedan enumerar links a simple vista.
/// </summary>
public static class ShortCodeEncoder
{
    public const int Length = 7;
    public const ulong Space = 3_521_614_606_208UL; // 62^7

    // Cambia estos dos valores en tu despliegue real (A debe seguir siendo coprimo con 62^7)
    private const ulong Multiplier = 2_176_477_521_739UL;
    private const ulong Offset = 1_234_567_890_123UL;

    public static string Encode(long id)
    {
        if (id < 0 || (ulong)id >= Space)
            throw new ArgumentOutOfRangeException(nameof(id), "El ID está fuera del espacio de 62^7.");

        var permuted = (ulong)(((UInt128)(ulong)id * Multiplier + Offset) % Space);
        return Base62.Encode(permuted, Length);
    }
}
