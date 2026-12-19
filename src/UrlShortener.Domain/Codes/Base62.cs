namespace UrlShortener.Domain.Codes;

public static class Base62
{
    public const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    public static string Encode(ulong value, int minLength = 1)
    {
        // 62^11 > 2^64, así que 11 caracteres siempre alcanzan
        Span<char> buffer = stackalloc char[11];
        var pos = buffer.Length;

        do
        {
            buffer[--pos] = Alphabet[(int)(value % 62)];
            value /= 62;
        } while (value > 0);

        var encoded = new string(buffer[pos..]);
        return encoded.Length >= minLength ? encoded : encoded.PadLeft(minLength, '0');
    }

    public static ulong Decode(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);

        ulong result = 0;
        foreach (var c in value)
        {
            var index = Alphabet.IndexOf(c);
            if (index < 0)
                throw new ArgumentException($"Carácter inválido para base62: '{c}'", nameof(value));

            result = checked(result * 62 + (ulong)index);
        }
        return result;
    }
}
