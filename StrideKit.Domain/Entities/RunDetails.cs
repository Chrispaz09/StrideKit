using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Domain.Entities
{
    public sealed record RunDetails
    {
        public const int MaxTitleLength = 200;
        public const int MaxNotesLength = 2000;

        public string Title { get; }
        public ActivityType ActivityType { get; }
        public DateTimeOffset StartTime { get; }
        public double DistanceMeters { get; }
        public int DurationSeconds { get; }
        public SurfaceType? SurfaceType { get; }
        public RaceDistance? RaceDistance { get; }
        public int? ElapsedSeconds { get; }
        public int? AverageHeartRate { get; }
        public int? MaxHeartRate { get; }
        public int? AverageCadence { get; }
        public double? ElevationGainMeters { get; }
        public int? Calories { get; }
        public int? PerceivedEffort { get; }
        public string? Notes { get; }

        public RunDetails(
            string title,
            ActivityType activityType,
            DateTimeOffset startTime,
            double distanceMeters,
            int durationSeconds,
            SurfaceType? surfaceType = null,
            RaceDistance? raceDistance = null,
            int? elapsedSeconds = null,
            int? averageHeartRate = null,
            int? maxHeartRate = null,
            int? averageCadence = null,
            double? elevationGainMeters = null,
            int? calories = null,
            int? perceivedEffort = null,
            string? notes = null)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > MaxTitleLength)
                throw new DomainValidationException($"A title of up to {MaxTitleLength} characters is required.");

            if (startTime == default)
                throw new DomainValidationException("A run start time is required.");

            if (!Enum.IsDefined(activityType))
                throw new DomainValidationException("Unknown activity type.");

            if (surfaceType.HasValue && !Enum.IsDefined(surfaceType.Value))
                throw new DomainValidationException("Unknown surface type.");

            if (raceDistance.HasValue && (!Enum.IsDefined(raceDistance.Value) || activityType != ActivityType.Race))
                throw new DomainValidationException("A race distance must be valid and can only be set for races.");

            Run.CalculateRates(distanceMeters, durationSeconds);

            if (elapsedSeconds < durationSeconds)
                throw new DomainValidationException("Elapsed time cannot be shorter than timer duration.");

            if (averageHeartRate <= 0 || maxHeartRate <= 0 || averageHeartRate > maxHeartRate)
                throw new DomainValidationException("Heart rates must be positive and average cannot exceed maximum.");

            if (averageCadence <= 0)
                throw new DomainValidationException("Average cadence must be positive.");

            if (elevationGainMeters is double gain && (!double.IsFinite(gain) || gain < 0))
                throw new DomainValidationException("Elevation gain must be finite and nonnegative.");

            if (calories < 0)
                throw new DomainValidationException("Calories cannot be negative.");

            if (perceivedEffort is < 1 or > 10)
                throw new DomainValidationException("Perceived effort must be between 1 and 10.");

            notes = notes?.Trim();
            if (notes?.Length > MaxNotesLength)
                throw new DomainValidationException($"Notes cannot exceed {MaxNotesLength} characters.");

            Title = title.Trim();
            ActivityType = activityType;
            StartTime = startTime;
            DistanceMeters = distanceMeters;
            DurationSeconds = durationSeconds;
            SurfaceType = surfaceType;
            RaceDistance = raceDistance;
            ElapsedSeconds = elapsedSeconds;
            AverageHeartRate = averageHeartRate;
            MaxHeartRate = maxHeartRate;
            AverageCadence = averageCadence;
            ElevationGainMeters = elevationGainMeters;
            Calories = calories;
            PerceivedEffort = perceivedEffort;
            Notes = string.IsNullOrEmpty(notes) ? null : notes;
        }
    }
}
