using Microsoft.EntityFrameworkCore;
using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Domain.Entities;
using StrideKit.Infrastructure.Persistence;

namespace StrideKit.Infrastructure.Repositories;

public sealed class RunRepository : IRunRepository
{
    private readonly StrideKitDbContext _context;

    public RunRepository(StrideKitDbContext context)
    {
        _context = context;
    }

    private IQueryable<Run> Owned(string userId) =>
        _context.Runs.Where(run => run.UserId == userId);

    public async Task<RunPage> GetPageAsync(string userId, RunQuery query, CancellationToken token)
    {
        var runs = Owned(userId).AsNoTracking();
        if (query.From is { } fromTime)
            runs = runs.Where(run => run.StartTime >= fromTime);
        if (query.To is { } toTime)
            runs = runs.Where(run => run.StartTime < toTime);
        if (query.ShoeId is { } shoeId)
            runs = runs.Where(run => run.ShoeId == shoeId);
        if (query.ActivityType is { } type)
            runs = runs.Where(run => run.ActivityType == type);

        var totals = await runs.GroupBy(run => run.UserId)
            .Select(group => new
            {
                Count = group.LongCount(),
                Meters = group.Sum(run => run.DistanceMeters),
                Seconds = group.Sum(run => (long)run.DurationSeconds)
            })
            .SingleOrDefaultAsync(token);

        if (totals is null)
            return new RunPage([], 0, 0, 0);

        var offset = checked((int)((query.Page - 1L) * query.PageSize));
        var items = await runs.OrderByDescending(run => run.StartTime)
            .ThenByDescending(run => run.Id)
            .Skip(offset).Take(query.PageSize)
            .ToListAsync(token);

        return new RunPage(items, totals.Count, totals.Meters, totals.Seconds);
    }

    public Task<Run?> GetByIdAsync(int id, string userId, CancellationToken token) =>
        Owned(userId).AsNoTracking().SingleOrDefaultAsync(run => run.Id == id, token);

    public Task<Run?> GetForUpdateAsync(int id, string userId, CancellationToken token) =>
        Owned(userId).SingleOrDefaultAsync(run => run.Id == id, token);

    public async Task AddAsync(Run run, CancellationToken token)
    {
        await _context.Runs.AddAsync(run, token);
        await _context.SaveChangesAsync(token);
    }

    public async Task SaveChangesAsync(CancellationToken token)
    {
        try
        {
            await _context.SaveChangesAsync(token);
        }
        catch (DbUpdateConcurrencyException error) when (error.Entries.Count == 1 && error.Entries[0].Entity is Run run)
        {
            if (await Owned(run.UserId).AnyAsync(row => row.Id == run.Id, token))
                throw;

            throw new KeyNotFoundException("Run was not found.", error);
        }
    }

    public Task<int> DeleteAsync(int id, string userId, CancellationToken token) =>
        Owned(userId).Where(run => run.Id == id).ExecuteDeleteAsync(token);
}
