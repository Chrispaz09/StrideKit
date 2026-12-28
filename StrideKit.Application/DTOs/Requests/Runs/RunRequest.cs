using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace StrideKit.Application.DTOs.Requests.Runs
{
    public abstract class RunRequest
    {
        [Range(1, int.MaxValue)]
        public abstract int? ShoeId { get; init; }

        [Required, MaxLength(RunDetails.MaxTitleLength)]
        public required string Title { get; init; }

        public required ActivityType ActivityType { get; init; }

        [JsonConverter(typeof(RunTimestampConverter))]
        public required DateTimeOffset StartTime { get; init; }

        public required double DistanceMeters { get; init; }

        public required int DurationSeconds { get; init; }

        public SurfaceType? SurfaceType { get; init; }

        public RaceDistance? RaceDistance { get; init; }

        public int? ElapsedSeconds { get; init; }

        public int? AverageHeartRate { get; init; }

        public int? MaxHeartRate { get; init; }

        public int? AverageCadence { get; init; }

        public double? ElevationGainMeters { get; init; }

        public int? Calories { get; init; }

        public int? PerceivedEffort { get; init; }

        [MaxLength(RunDetails.MaxNotesLength)]
        public string? Notes { get; init; }
    }
}
