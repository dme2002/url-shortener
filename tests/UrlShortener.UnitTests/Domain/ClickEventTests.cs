using UrlShortener.Domain.Clicks;

namespace UrlShortener.UnitTests.Domain;

public class ClickEventTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("https://www.Facebook.com/post/123?fbclid=abc", "www.facebook.com")]
    [InlineData("http://t.co/xyz", "t.co")]
    public void Guarda_solo_el_host_del_referer_en_minusculas(string referer, string expected) =>
        Assert.Equal(expected, ClickEvent.Create("abc1234", Now, referer, null).RefererHost);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no es url")]
    [InlineData("android-app://com.google.android.gm/")]
    public void Referer_vacio_invalido_o_no_web_queda_null(string? referer) =>
        Assert.Null(ClickEvent.Create("abc1234", Now, referer, null).RefererHost);

    [Fact]
    public void Recorta_user_agents_muy_largos()
    {
        var click = ClickEvent.Create("abc1234", Now, null, new string('A', 2000));
        Assert.Equal(ClickEvent.MaxUserAgentLength, click.UserAgent!.Length);
    }

    [Fact]
    public void User_agent_vacio_queda_null() =>
        Assert.Null(ClickEvent.Create("abc1234", Now, null, "   ").UserAgent);
}
