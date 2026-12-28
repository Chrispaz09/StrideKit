using StrideKit.Domain.Enums;

namespace StrideKit.Application.DTOs.Responses.Runs
{
    public sealed class RunResponse
    {
        public required int Id { get; init; }
        public required string Title { get; init; }
        public required ActivityType ActivityType { get; init; }
        public required DateTimeOffset StartTime { get; init; }
        public required double DistanceMeters { get; init; }
        public required int DurationSeconds { get; init; }
        public required SurfaceType? SurfaceType { get; init; }
        public required RaceDistance? RaceDistance { get; init; }
        public required int? ElapsedSeconds { get; init; }
        public required int? AverageHeartRate { get; init; }
        public required int? MaxHeartRate { get; init; }
        public required int? AverageCadence { get; init; }
        public required double? ElevationGainMeters { get; init; }
        public required int? Calories { get; init; }
        public required int? PerceivedEffort { get; init; }
        public required string? Notes { get; init; }
        public required int? ShoeId { get; init; }
        public required RunSource Source { get; init; }
        public required DateTimeOffset DateAdded { get; init; }
        public required double AveragePaceSecondsPerMile { get; init; }
        public required double AveragePaceSecondsPerKilometer { get; init; }
        public required double AverageSpeedMetersPerSecond { get; init; }
    }
}
