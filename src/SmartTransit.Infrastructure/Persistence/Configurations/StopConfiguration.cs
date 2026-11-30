using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NetTopologySuite.Geometries;
using SmartTransit.Domain.Stops;

namespace SmartTransit.Infrastructure.Persistence.Configurations;

internal sealed class StopConfiguration : IEntityTypeConfiguration<Stop>
{
    /// <summary>Coluna geography calculada pelo banco a partir de latitude/longitude, só para consultas espaciais.</summary>
    public const string LocationProperty = "Geog";

    public void Configure(EntityTypeBuilder<Stop> builder)
    {
        builder.ToTable("stops");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Code).HasMaxLength(32);
        builder.Property(s => s.GtfsId).HasMaxLength(64);
        builder.Ignore(s => s.Location);

        builder.Property<Point>(LocationProperty)
            .HasColumnType("geography (point, 4326)")
            .HasComputedColumnSql("ST_SetSRID(ST_MakePoint(longitude, latitude), 4326)::geography", stored: true);

        builder.HasIndex(LocationProperty).HasMethod("gist");
        builder.HasIndex(s => s.GtfsId).IsUnique().HasFilter("gtfs_id IS NOT NULL");
        builder.HasIndex(s => s.Name);
    }
}
