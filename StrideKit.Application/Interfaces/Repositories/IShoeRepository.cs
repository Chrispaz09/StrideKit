using StrideKit.Domain.Entities;

namespace StrideKit.Application.Interfaces.Repositories
{
    public interface IShoeRepository
    {
        public Task AddAsync(Shoe shoe, CancellationToken token = default);

        public Task SaveChangesAsync(CancellationToken token = default);

        public Task<Shoe?> GetByIdAsync(int  id, string userId, CancellationToken token = default);

        public Task<List<Shoe>> GetAllAsync(string userId, bool archived = false, CancellationToken token = default);

    }
}
