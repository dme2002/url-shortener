using System.Security.Cryptography;
using System.Text;

namespace UrlShortener.Application.ApiKeys;

/// <summary>
/// Formato de las claves: "usk_" + 32 bytes aleatorios en base64url.
/// Con 256 bits de entropía basta SHA-256; un hash lento (bcrypt, Argon2) solo hace falta
/// para contraseñas elegidas por personas.
/// </summary>
public static class ApiKeyToken
{
    private const string Prefix = "usk_";
    private const int RandomBytes = 32;
    private const int Length = 47; // 4 del prefijo + 43 de base64url sin relleno

    public static string Generate() =>
        Prefix + Convert.ToBase64String(RandomNumberGenerator.GetBytes(RandomBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Descarta basura antes de ir a la base.</summary>
    public static bool IsWellFormed(string? token) =>
        token is { Length: Length } && token.StartsWith(Prefix, StringComparison.Ordinal);
}
