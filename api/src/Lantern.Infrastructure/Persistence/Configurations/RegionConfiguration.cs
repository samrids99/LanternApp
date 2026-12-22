using Lantern.Domain.Regions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lantern.Infrastructure.Persistence.Configurations;

internal sealed class RegionConfiguration : IEntityTypeConfiguration<Region>
{
    public void Configure(EntityTypeBuilder<Region> builder)
    {
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Id).UseIdentityByDefaultColumn();

        builder.Property(r => r.Name)
               .HasMaxLength(200)
               .IsRequired();

        builder.Property(r => r.Type)
               .HasConversion<string>()
               .HasMaxLength(50)
               .IsRequired();

        builder.HasOne(r => r.ParentRegion)
               .WithMany(r => r.ChildRegions)
               .HasForeignKey(r => r.ParentRegionId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.Property(r => r.SourceKey).HasMaxLength(200).IsRequired();

        builder.HasIndex(r => r.SourceKey).IsUnique();

        builder.Property(r => r.PostcodeDistrict).HasMaxLength(10);
    }
}
