using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UrlShortener.Domain.Clicks;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Infrastructure.Persistence;

internal sealed class ClickEventConfiguration : IEntityTypeConfiguration<ClickEvent>
{
    public void Configure(EntityTypeBuilder<ClickEvent> builder)
    {
        builder.ToTable("Clicks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();

        // Misma collation que ShortUrls.Code para que los códigos coincidan exactos
        builder.Property(x => x.Code)
            .HasMaxLength(ShortUrl.MaxCodeLength)
            .IsUnicode(false)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        builder.Property(x => x.ClickedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.RefererHost).HasMaxLength(ClickEvent.MaxRefererHostLength);
        builder.Property(x => x.UserAgent).HasMaxLength(ClickEvent.MaxUserAgentLength);

        // Todas las consultas de estadísticas filtran por código y rango de fechas
        builder.HasIndex(x => new { x.Code, x.ClickedAtUtc });

        // Sin FK hacia ShortUrls a propósito: es una tabla de eventos de alto volumen
        // y no queremos que cada insert tenga que validar contra la tabla principal
    }
}
