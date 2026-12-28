using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrideKit.Domain.Entities;
using StrideKit.Infrastructure.Identity.Entities;

namespace StrideKit.Infrastructure.Persistence.Configurations;

public class ShoeConfiguration : IEntityTypeConfiguration<Shoe>
{
    public void Configure(EntityTypeBuilder<Shoe> builder)
    {
        builder.ToTable("Shoes");

        builder.HasKey(s => s.Id);
        builder.HasAlternateKey(s => new { s.UserId, s.Id }).IsClustered(false);

        //Run types will be stored in a column with a primitive list as json.
        builder.PrimitiveCollection(s => s.RunTypes)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(s => s.Brand)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(s => s.Model)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(s => s.NickName)
            .HasMaxLength(100);

        builder.Property(s => s.Colorway)
            .HasMaxLength(100);

        builder.Property(s => s.Notes)
            .HasMaxLength(2000);

        builder.Property(s => s.Image)
            .HasColumnType("nvarchar(max)");

        builder.Property(s => s.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();
        builder.HasOne<ApplicationUser>()
            .WithMany(user => user.Shoes)
            .HasForeignKey(shoe => shoe.UserId)
            .IsRequired();
    }
}
