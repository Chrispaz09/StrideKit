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
