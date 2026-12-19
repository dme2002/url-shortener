using UrlShortener.Domain.Codes;
using UrlShortener.UnitTests.Application;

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
        Assert.Equal(expected, TestEncoder.Instance.Encode(id));

    [Fact]
    public void Siempre_genera_7_caracteres()
    {
        Assert.Equal(7, TestEncoder.Instance.Encode(0).Length);
        Assert.Equal(7, TestEncoder.Instance.Encode(ShortCodeEncoder.Space - 1).Length);
    }

    [Fact]
    public void Ids_consecutivos_no_producen_codigos_parecidos()
    {
        var a = TestEncoder.Instance.Encode(1);
        var b = TestEncoder.Instance.Encode(2);
        Assert.NotEqual(a[..3], b[..3]);
    }

    [Fact]
    public void No_hay_colisiones_en_los_primeros_200k_ids()
    {
        var codes = new HashSet<string>(StringComparer.Ordinal);
        for (long id = 1; id <= 200_000; id++)
            Assert.True(codes.Add(TestEncoder.Instance.Encode(id)), $"Colisión en id {id}");
    }

    [Fact]
    public void Rechaza_ids_fuera_de_rango()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEncoder.Instance.Encode(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestEncoder.Instance.Encode(ShortCodeEncoder.Space));
    }

    [Theory]
    [InlineData(0, 5)]                        // sin configurar
    [InlineData(1, 5)]                        // dejaría los códigos consecutivos
    [InlineData(1000, 5)]                     // par
    [InlineData(31 * 7, 5)]                   // múltiplo de 31
    [InlineData(ShortCodeEncoder.Space + 1, 5)]
    [InlineData(12345, -1)]
    [InlineData(12345, ShortCodeEncoder.Space)]
    public void Rechaza_parametros_invalidos(long multiplier, long offset)
    {
        Assert.False(ShortCodeEncoder.IsValid(multiplier, offset));
        Assert.Throws<ArgumentException>(() => new ShortCodeEncoder(multiplier, offset));
    }

    [Fact]
    public void Los_parametros_generados_son_validos_y_distintos()
    {
        var generated = Enumerable.Range(0, 1000).Select(_ => ShortCodeEncoder.GenerateParameters()).ToList();

        Assert.All(generated, p => Assert.True(ShortCodeEncoder.IsValid(p.Multiplier, p.Offset)));
        Assert.Equal(generated.Count, generated.Distinct().Count());
    }
}
