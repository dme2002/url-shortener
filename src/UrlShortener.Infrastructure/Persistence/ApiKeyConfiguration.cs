using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UrlShortener.Domain.ApiKeys;

namespace UrlShortener.Infrastructure.Persistence;

internal sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("ApiKeys");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();

        builder.Property(x => x.Name).HasMaxLength(ApiKey.MaxNameLength).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();

        builder.Property(x => x.KeyHash).HasColumnType("binary(32)").IsRequired();
        builder.HasIndex(x => x.KeyHash).IsUnique();

        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)");
        builder.Property(x => x.RevokedAtUtc).HasColumnType("datetime2(3)");
    }
}
