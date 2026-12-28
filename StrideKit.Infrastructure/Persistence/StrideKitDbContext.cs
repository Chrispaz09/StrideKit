using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using StrideKit.Domain.Entities;
using StrideKit.Infrastructure.Identity.Entities;

namespace StrideKit.Infrastructure.Persistence;

public class StrideKitDbContext : IdentityDbContext<ApplicationUser>
{
    public StrideKitDbContext(
        DbContextOptions<StrideKitDbContext> options)
        : base(options)
    {
    }

    public DbSet<Shoe> Shoes => Set<Shoe>();
    public DbSet<Run> Runs => Set<Run>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(StrideKitDbContext).Assembly);
    }
}
