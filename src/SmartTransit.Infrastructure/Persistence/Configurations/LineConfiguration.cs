using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;

namespace SmartTransit.Infrastructure.Persistence.Configurations;

internal sealed class LineConfiguration : IEntityTypeConfiguration<Line>
{
    public void Configure(EntityTypeBuilder<Line> builder)
    {
        builder.ToTable("lines");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Code).HasMaxLength(32).IsRequired();
        builder.Property(l => l.Name).HasMaxLength(200).IsRequired();
        builder.Property(l => l.Color).HasMaxLength(6).IsFixedLength();
        builder.Property(l => l.GtfsId).HasMaxLength(64);
        builder.HasIndex(l => l.GtfsId).IsUnique().HasFilter("gtfs_id IS NOT NULL");
        builder.HasIndex(l => l.Code);

        builder.HasMany(l => l.Stops).WithOne().HasForeignKey(ls => ls.LineId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(l => l.Stops).HasField("_stops").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class LineStopConfiguration : IEntityTypeConfiguration<LineStop>
{
    public void Configure(EntityTypeBuilder<LineStop> builder)
    {
        builder.ToTable("line_stops");
        builder.HasKey(ls => new { ls.LineId, ls.StopId });

        // Restrict: o banco também impede apagar uma parada que está em algum itinerário.
        builder.HasOne<Stop>().WithMany().HasForeignKey(ls => ls.StopId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(ls => ls.StopId);
    }
}
