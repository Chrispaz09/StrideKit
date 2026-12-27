using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Domain.Entities
{
    public sealed class Run
    {
        internal const double MetersPerMile = 1609.344;

        public int Id { get; private set; }
        public string UserId { get; private set; } = null!;
        public int? ShoeId { get; private set; }
        public RunSource Source { get; private set; }
        public string? ExternalActivityId { get; private set; }
        public DateTimeOffset DateAdded { get; private set; }

        public string Title { get; private set; } = null!;
        public ActivityType ActivityType { get; private set; }
        public DateTimeOffset StartTime { get; private set; }
        public double DistanceMeters { get; private set; }
        public int DurationSeconds { get; private set; }
        public SurfaceType? SurfaceType { get; private set; }
        public RaceDistance? RaceDistance { get; private set; }
        public int? ElapsedSeconds { get; private set; }
        public int? AverageHeartRate { get; private set; }
        public int? MaxHeartRate { get; private set; }
        public int? AverageCadence { get; private set; }
        public double? ElevationGainMeters { get; private set; }
        public int? Calories { get; private set; }
        public int? PerceivedEffort { get; private set; }
        public string? Notes { get; private set; }

        public double AveragePaceSecondsPerMile => CalculateRates(DistanceMeters, DurationSeconds).SecondsPerMile;
        public double AveragePaceSecondsPerKilometer => CalculateRates(DistanceMeters, DurationSeconds).SecondsPerKilometer;
        public double AverageSpeedMetersPerSecond => CalculateRates(DistanceMeters, DurationSeconds).MetersPerSecond;

        private Run() { }

        public static Run CreateManual(string userId, RunDetails details, Shoe? shoe = null)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new DomainValidationException("A run owner is required.");

            var run = new Run
            {
                UserId = userId,
                Source = RunSource.Manual,
                DateAdded = DateTimeOffset.UtcNow
            };
            run.Update(details, shoe);
            return run;
        }

        public void Update(RunDetails details, Shoe? shoe)
        {
            ArgumentNullException.ThrowIfNull(details);
            SetShoe(shoe, details.StartTime);
            Title = details.Title;
            ActivityType = details.ActivityType;
            StartTime = details.StartTime;
            DistanceMeters = details.DistanceMeters;
            DurationSeconds = details.DurationSeconds;
            SurfaceType = details.SurfaceType;
            RaceDistance = details.RaceDistance;
            ElapsedSeconds = details.ElapsedSeconds;
            AverageHeartRate = details.AverageHeartRate;
            MaxHeartRate = details.MaxHeartRate;
            AverageCadence = details.AverageCadence;
            ElevationGainMeters = details.ElevationGainMeters;
            Calories = details.Calories;
            PerceivedEffort = details.PerceivedEffort;
            Notes = details.Notes;
        }

        public void ChangeShoe(Shoe? shoe) => SetShoe(shoe, StartTime);

        private void SetShoe(Shoe? shoe, DateTimeOffset startTime)
        {
            if (shoe is not null)
            {
                if (shoe.Id <= 0)
                    throw new DomainValidationException("A shoe ID must be positive.");

                if (shoe.UserId != UserId)
                    throw new KeyNotFoundException("Shoe was not found.");

                // Keep historical links through unrelated edits, even if the shoe was archived later.
                if ((shoe.Id != ShoeId || startTime != StartTime) && startTime > shoe.DateArchived)
                    throw new ShoeHistoryConflictException();
            }

            ShoeId = shoe?.Id;
        }

        // Accept aggregate timer seconds as well as an individual run's duration.
        public static (double SecondsPerMile, double SecondsPerKilometer, double MetersPerSecond)
            CalculateRates(double distanceMeters, long durationSeconds)
        {
            if (!double.IsFinite(distanceMeters) || distanceMeters <= 0)
                throw new DomainValidationException("Distance must be finite and positive.");

            if (durationSeconds <= 0)
                throw new DomainValidationException("Timer duration must be positive.");

            var mile = durationSeconds * MetersPerMile / distanceMeters;
            var kilometer = durationSeconds * 1000d / distanceMeters;
            var speed = distanceMeters / durationSeconds;
            if (!double.IsFinite(mile) || !double.IsFinite(kilometer) || !double.IsFinite(speed))
                throw new DomainValidationException("Calculated pace and speed must be finite.");

            return (mile, kilometer, speed);
        }
    }
}
