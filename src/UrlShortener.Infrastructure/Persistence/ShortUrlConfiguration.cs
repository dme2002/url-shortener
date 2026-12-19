using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UrlShortener.Domain.ApiKeys;
using UrlShortener.Domain.ShortUrls;

namespace UrlShortener.Infrastructure.Persistence;

internal sealed class ShortUrlConfiguration : IEntityTypeConfiguration<ShortUrl>
{
    public void Configure(EntityTypeBuilder<ShortUrl> builder)
    {
        builder.ToTable("ShortUrls");
        builder.HasKey(x => x.Code);

        // IMPORTANTE: la collation por defecto de SQL Server es case-insensitive,
        // y en base62 "abc" y "ABC" son códigos distintos. BIN2 lo hace case-sensitive.
        builder.Property(x => x.Code)
            .HasMaxLength(ShortUrl.MaxCodeLength)
            .IsUnicode(false)
            .UseCollation("Latin1_General_100_BIN2")
            .ValueGeneratedNever();

        builder.Property(x => x.LongUrl)
            .HasMaxLength(ShortUrl.MaxLongUrlLength)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");

        builder.HasOne<ApiKey>()
            .WithMany()
            .HasForeignKey(x => x.ApiKeyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Para un futuro job que limpie links vencidos
        builder.HasIndex(x => x.ExpiresAtUtc).HasFilter("[ExpiresAtUtc] IS NOT NULL");
    }
}
