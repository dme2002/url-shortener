using System.Security.Cryptography;

namespace UrlShortener.Domain.Codes;

/// <summary>
/// Convierte un ID numérico secuencial en un código de 7 caracteres que no se ve secuencial.
/// Usa una permutación afín (id * multiplier + offset) mod 62^7, que es biyectiva porque multiplier
/// y 62^7 son coprimos, así que dos IDs distintos nunca producen el mismo código.
/// Ojo: esto ofusca, no cifra. Con los parámetros en secreto no se pueden enumerar links a simple
/// vista, pero quien conozca los códigos de varios IDs seguidos puede deducirlos.
/// </summary>
public sealed class ShortCodeEncoder
{
    public const int Length = 7;
    public const long Space = 3_521_614_606_208L; // 62^7

    private readonly ulong _multiplier;
    private readonly ulong _offset;

    public ShortCodeEncoder(long multiplier, long offset)
    {
        if (!IsValid(multiplier, offset))
            throw new ArgumentException("El multiplicador debe ser coprimo con 62 y ambos valores deben ser menores que 62^7.");

        _multiplier = (ulong)multiplier;
        _offset = (ulong)offset;
    }

    /// <summary>62 = 2 * 31, así que ser coprimo con 62^7 es no ser múltiplo de 2 ni de 31.</summary>
    public static bool IsValid(long multiplier, long offset) =>
        multiplier is > 1 and < Space && multiplier % 2 != 0 && multiplier % 31 != 0
        && offset is >= 0 and < Space;

    /// <summary>Genera parámetros aleatorios válidos para un despliegue nuevo.</summary>
    public static (long Multiplier, long Offset) GenerateParameters()
    {
        long multiplier, offset;
        do
        {
            multiplier = RandomBelowSpace();
            offset = RandomBelowSpace();
        } while (!IsValid(multiplier, offset));

        return (multiplier, offset);
    }

    private static long RandomBelowSpace() =>
        (long)(BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(sizeof(ulong))) % (ulong)Space);

    public string Encode(long id)
    {
        if (id is < 0 or >= Space)
            throw new ArgumentOutOfRangeException(nameof(id), "El ID está fuera del espacio de 62^7.");

        var permuted = (ulong)(((UInt128)(ulong)id * _multiplier + _offset) % (ulong)Space);
        return Base62.Encode(permuted, Length);
    }
}
