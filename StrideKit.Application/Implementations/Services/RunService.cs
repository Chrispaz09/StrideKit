using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Application.DTOs.Responses.Runs;
using StrideKit.Application.Exceptions;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Application.Interfaces.Services;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Application.Implementations.Services
{
    public sealed class RunService : IRunService
    {
        private readonly IRunRepository _runRepository;
        private readonly IShoeRepository _shoeRepository;
        private readonly ICurrentUserService _currentUserService;

        public RunService(IRunRepository runs, IShoeRepository shoes, ICurrentUserService currentUser)
        {
            _runRepository = runs;
            _shoeRepository = shoes;
            _currentUserService = currentUser;
        }

        public async Task<RunListResponse> GetAllRunsAsync(RunQuery query, CancellationToken token = default)
        {
            var owner = GetOwner();
            query.Validate();
            var page = await _runRepository.GetPageAsync(owner, query, token);
            return new RunListResponse(query.Page, query.PageSize, Summarize(page),
                page.Items.Select(MapToResponse).ToList());
        }

        public async Task<RunResponse> GetRunByIdAsync(int id, CancellationToken token = default)
        {
            var owner = GetOwner();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
            var run = await _runRepository.GetByIdAsync(id, owner, token) ?? throw NotFound();
            return MapToResponse(run);
        }

        public async Task<RunResponse> CreateRunAsync(CreateRunRequest request, CancellationToken token = default)
        {
            var owner = GetOwner();
            var details = ToDetails(request);
            var shoe = await ResolveShoeAsync(request.ShoeId, owner, token);
            var run = Run.CreateManual(owner, details, shoe);
            await _runRepository.AddAsync(run, token);
            return MapToResponse(run);
        }

        public async Task<RunResponse> UpdateRunAsync(int id, UpdateRunRequest request, CancellationToken token = default)
        {
            var owner = GetOwner();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
            var details = ToDetails(request);
            var run = await _runRepository.GetForUpdateAsync(id, owner, token) ?? throw NotFound();
            var shoe = await ResolveShoeAsync(request.ShoeId, owner, token);
            run.Update(details, shoe);
            await _runRepository.SaveChangesAsync(token);
            return MapToResponse(run);
        }

        public async Task DeleteRunAsync(int id, CancellationToken token = default)
        {
            var owner = GetOwner();
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
            if (await _runRepository.DeleteAsync(id, owner, token) == 0)
                throw NotFound();
        }

        private string GetOwner()
        {
            var owner = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(owner))
                throw new MissingRunOwnerException();

            return owner;
        }

        private static KeyNotFoundException NotFound() => new("Run was not found.");

        private async Task<Shoe?> ResolveShoeAsync(int? shoeId, string owner, CancellationToken token)
        {
            if (!shoeId.HasValue)
                return null;

            return await _shoeRepository.GetByIdAsync(shoeId.Value, owner, token)
                ?? throw new KeyNotFoundException("Shoe was not found.");
        }

        private static RunDetails ToDetails(RunRequest request)
        {
            if (request.ShoeId <= 0)
                throw new DomainValidationException("A shoe ID must be positive.");

            return new RunDetails(request.Title, request.ActivityType, request.StartTime,
                request.DistanceMeters, request.DurationSeconds, request.SurfaceType, request.RaceDistance,
                request.ElapsedSeconds, request.AverageHeartRate, request.MaxHeartRate, request.AverageCadence,
                request.ElevationGainMeters, request.Calories, request.PerceivedEffort, request.Notes);
        }

        private static RunSummaryResponse Summarize(RunPage page)
        {
            if (page.Count == 0)
                return new RunSummaryResponse(0, 0, 0, null, null, null);

            var rates = Run.CalculateRates(page.TotalDistanceMeters, page.TotalDurationSeconds);
            return new RunSummaryResponse(page.Count, page.TotalDistanceMeters, page.TotalDurationSeconds,
                rates.SecondsPerMile, rates.SecondsPerKilometer, rates.MetersPerSecond);
        }

        private static RunResponse MapToResponse(Run run)
        {
            return new RunResponse
            {
                Id = run.Id,
                Title = run.Title,
                ActivityType = run.ActivityType,
                StartTime = run.StartTime,
                DistanceMeters = run.DistanceMeters,
                DurationSeconds = run.DurationSeconds,
                SurfaceType = run.SurfaceType,
                RaceDistance = run.RaceDistance,
                ElapsedSeconds = run.ElapsedSeconds,
                AverageHeartRate = run.AverageHeartRate,
                MaxHeartRate = run.MaxHeartRate,
                AverageCadence = run.AverageCadence,
                ElevationGainMeters = run.ElevationGainMeters,
                Calories = run.Calories,
                PerceivedEffort = run.PerceivedEffort,
                Notes = run.Notes,
                ShoeId = run.ShoeId,
                Source = run.Source,
                DateAdded = run.DateAdded,
                AveragePaceSecondsPerMile = run.AveragePaceSecondsPerMile,
                AveragePaceSecondsPerKilometer = run.AveragePaceSecondsPerKilometer,
                AverageSpeedMetersPerSecond = run.AverageSpeedMetersPerSecond
            };
        }
    }
}
