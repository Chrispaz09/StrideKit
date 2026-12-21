using StrideKit.Domain.Entities;

namespace StrideKit.Application.Interfaces.Repositories
{
    public interface IShoeRepository
    {
        public Task AddAsync(Shoe shoe, CancellationToken token = default);

        public Task SaveChangesAsync(CancellationToken token = default);

        public Task<Shoe?> GetByIdAsync(int  id, CancellationToken token = default);

        public Task<List<Shoe>> GetAllAsync(bool archived = false, CancellationToken token = default);

    }
}
