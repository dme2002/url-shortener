using UrlShortener.Domain.Codes;

namespace UrlShortener.UnitTests.Domain;

public class Base62Tests
{
    [Theory]
    [InlineData(0UL, "0")]
    [InlineData(61UL, "z")]
    [InlineData(62UL, "10")]
    [InlineData(3843UL, "zz")]
    public void Encode_devuelve_el_valor_esperado(ulong value, string expected) =>
        Assert.Equal(expected, Base62.Encode(value));

    [Fact]
    public void Encode_rellena_con_ceros_a_la_izquierda() =>
        Assert.Equal("0000010", Base62.Encode(62, 7));

    [Theory]
    [InlineData(1UL)]
    [InlineData(123_456_789UL)]
    [InlineData(ulong.MaxValue)]
    public void Decode_es_inverso_de_Encode(ulong value) =>
        Assert.Equal(value, Base62.Decode(Base62.Encode(value)));

    [Fact]
    public void Decode_rechaza_caracteres_invalidos() =>
        Assert.Throws<ArgumentException>(() => Base62.Decode("ab-c"));
}

public class ShortCodeEncoderTests
{
    [Theory]
    [InlineData(1L, "y3J8vZe")]
    [InlineData(2L, "aN1wnuj")]
    [InlineData(1000L, "NqEnVFD")]
    public void Encode_es_determinista(long id, string expected) =>
        Assert.Equal(expected, ShortCodeEncoder.Encode(id));

    [Fact]
    public void Siempre_genera_7_caracteres()
    {
        Assert.Equal(7, ShortCodeEncoder.Encode(0).Length);
        Assert.Equal(7, ShortCodeEncoder.Encode((long)ShortCodeEncoder.Space - 1).Length);
    }

    [Fact]
    public void Ids_consecutivos_no_producen_codigos_parecidos()
    {
        var a = ShortCodeEncoder.Encode(1);
        var b = ShortCodeEncoder.Encode(2);
        Assert.NotEqual(a[..3], b[..3]);
    }

    [Fact]
    public void No_hay_colisiones_en_los_primeros_200k_ids()
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);
        for (long id = 1; id <= 200_000; id++)
            Assert.True(codes.Add(ShortCodeEncoder.Encode(id)), $"Colisión en id {id}");
    }

    [Fact]
    public void Rechaza_ids_fuera_de_rango()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ShortCodeEncoder.Encode(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShortCodeEncoder.Encode((long)ShortCodeEncoder.Space));
    }
}
