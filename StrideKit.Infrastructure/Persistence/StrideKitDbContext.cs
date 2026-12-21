using Microsoft.EntityFrameworkCore;
using StrideKit.Domain.Entities;

namespace StrideKit.Infrastructure.Persistence;

public class StrideKitDbContext : DbContext
{
    public StrideKitDbContext(
        DbContextOptions<StrideKitDbContext> options)
        : base(options)
    {
    }

    public DbSet<Shoe> Shoes => Set<Shoe>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(StrideKitDbContext).Assembly);
    }
}
