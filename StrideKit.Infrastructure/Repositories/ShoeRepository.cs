using Microsoft.EntityFrameworkCore;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Domain.Entities;
using StrideKit.Infrastructure.Persistence;

namespace StrideKit.Infrastructure.Repositories
{
    public class ShoeRepository : IShoeRepository
    {
        private readonly StrideKitDbContext _context;

        public ShoeRepository(StrideKitDbContext context) 
        {
            _context = context;
        }

        public async Task AddAsync(Shoe shoe, CancellationToken token = default)
        {
            await _context.Shoes.AddAsync(shoe, token);

            await _context.SaveChangesAsync(token);
        }

        public async Task<List<Shoe>> GetAllAsync(string userId, bool archived = false, CancellationToken token = default)
        {
            return await _context.Shoes
                .AsNoTracking()
                .Where(shoe => shoe.DateArchived.HasValue == archived && shoe.UserId == userId)
                .ToListAsync(token);
        }

        private IQueryable<ShoeWithDistance> WithDistance(IQueryable<Shoe> shoes, string userId)
        {
            return shoes.AsNoTracking()
                .Where(shoe => shoe.UserId == userId)
                .Select(shoe => new ShoeWithDistance(shoe, _context.Runs
                    .Where(run => run.UserId == userId && run.ShoeId == shoe.Id)
                    .Sum(run => (double?)run.DistanceMeters) ?? 0));
        }

        public Task<ShoeWithDistance?> GetWithDistanceAsync(int id, string userId, CancellationToken token)
        {
            return WithDistance(_context.Shoes.Where(shoe => shoe.Id == id), userId)
                .SingleOrDefaultAsync(token);
        }

        public async Task<IReadOnlyList<ShoeWithDistance>> GetAllWithDistanceAsync(
            string userId, bool archived, CancellationToken token)
        {
            return await WithDistance(_context.Shoes.Where(shoe => shoe.DateArchived.HasValue == archived), userId)
                .ToListAsync(token);
        }

        public async Task<Shoe?> GetByIdAsync(int id, string userId, CancellationToken token = default)
        {
            return await _context.Shoes.FirstOrDefaultAsync(shoe => shoe.Id == id && shoe.UserId == userId, token);
        }

        public async Task SaveChangesAsync(CancellationToken token = default)
        {
            await _context.SaveChangesAsync(token);
        }
    }
}
