using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Domain.Entities;

namespace StrideKit.Application.Interfaces.Repositories
{
    // Totals cover the full filtered result, even when the requested page has no items.
    public sealed record RunPage(
        IReadOnlyList<Run> Items, long Count, double TotalDistanceMeters, long TotalDurationSeconds);

    public interface IRunRepository
    {
        Task<RunPage> GetPageAsync(string userId, RunQuery query, CancellationToken token);
        Task<Run?> GetByIdAsync(int id, string userId, CancellationToken token);
        Task<Run?> GetForUpdateAsync(int id, string userId, CancellationToken token);
        Task AddAsync(Run run, CancellationToken token);
        Task SaveChangesAsync(CancellationToken token);

        // Deletes immediately and returns the affected row count.
        Task<int> DeleteAsync(int id, string userId, CancellationToken token);
    }
}
