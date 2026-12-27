using StrideKit.Domain.Entities;

namespace StrideKit.Application.Interfaces.Repositories
{
    public sealed record ShoeWithDistance(Shoe Shoe, double TotalDistanceMeters);

    public interface IShoeRepository
    {
        public Task AddAsync(Shoe shoe, CancellationToken token = default);

        public Task SaveChangesAsync(CancellationToken token = default);

        public Task<Shoe?> GetByIdAsync(int  id, string userId, CancellationToken token = default);

        public Task<List<Shoe>> GetAllAsync(string userId, bool archived = false, CancellationToken token = default);

        // The pre-Runs store has no activity rows. Replace these defaults with required
        // SQL projections when the Runs table is introduced in Phase 3.
        async Task<ShoeWithDistance?> GetWithDistanceAsync(int id, string userId, CancellationToken token)
        {
            var shoe = await GetByIdAsync(id, userId, token);
            return shoe is null ? null : new ShoeWithDistance(shoe, 0);
        }

        async Task<IReadOnlyList<ShoeWithDistance>> GetAllWithDistanceAsync(
            string userId, bool archived, CancellationToken token)
        {
            var shoes = await GetAllAsync(userId, archived, token);
            return shoes.Select(shoe => new ShoeWithDistance(shoe, 0)).ToList();
        }

    }
}
