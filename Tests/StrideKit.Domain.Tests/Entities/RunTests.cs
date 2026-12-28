using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;
using Xunit;

namespace StrideKit.Domain.Tests.Entities
{
    public class RunTests
    {
        private const string Owner = "runner";
        private static readonly DateTimeOffset Start = new(2026, 1, 12, 7, 0, 0, TimeSpan.FromHours(-6));

        private static Shoe Pair(int id = 42, string owner = Owner) => new("Brand", "Model", 10, owner) { Id = id };

        private static RunDetails Details(DateTimeOffset? start = null) =>
            new("River trail", ActivityType.Long, start ?? Start, 5000, 1500);

        [Fact]
        public void CreateManual_RecordsOwnerAndMeasurementsWithoutRequiringShoe()
        {
            var details = new RunDetails("  Race  ", ActivityType.Race, Start, 5000, 1500,
                SurfaceType.Road, RaceDistance.FiveK, 1580, 142, 166, 171, 27.5, 330, 5, "  Strong finish  ");
            var before = DateTimeOffset.UtcNow;

            var run = Run.CreateManual(Owner, details);

            Assert.Equal(Owner, run.UserId);
            Assert.Equal(RunSource.Manual, run.Source);
            Assert.Null(run.ExternalActivityId);
            Assert.Null(run.ShoeId);
            Assert.InRange(run.DateAdded, before, DateTimeOffset.UtcNow);
            Assert.Equal(TimeSpan.Zero, run.DateAdded.Offset);
            Assert.Equal("Race", run.Title);
            Assert.Equal(ActivityType.Race, run.ActivityType);
            Assert.True(Start.EqualsExact(run.StartTime));
            Assert.Equal(5000, run.DistanceMeters);
            Assert.Equal(1500, run.DurationSeconds);
            Assert.Equal(SurfaceType.Road, run.SurfaceType);
            Assert.Equal(RaceDistance.FiveK, run.RaceDistance);
            Assert.Equal(1580, run.ElapsedSeconds);
            Assert.Equal(142, run.AverageHeartRate);
            Assert.Equal(166, run.MaxHeartRate);
            Assert.Equal(171, run.AverageCadence);
            Assert.Equal(27.5, run.ElevationGainMeters);
            Assert.Equal(330, run.Calories);
            Assert.Equal(5, run.PerceivedEffort);
            Assert.Equal("Strong finish", run.Notes);
            Assert.Equal(482.8032, run.AveragePaceSecondsPerMile, 8);
            Assert.Equal(300, run.AveragePaceSecondsPerKilometer);
            Assert.Equal(10d / 3, run.AverageSpeedMetersPerSecond, 8);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void MissingOwnerOrTitle_IsRejected(string? value)
        {
            Assert.Throws<DomainValidationException>(() => Run.CreateManual(value!, Details()));
            Assert.Throws<DomainValidationException>(() => new RunDetails(value!, ActivityType.Long, Start, 1, 1));
        }

        [Fact]
        public void Details_EnforcesTextLengthsAndRequiredStart()
        {
            var title = new string('a', 200);
            var notes = new string('b', 2000);
            var details = new RunDetails(title, ActivityType.Other, Start, 1, 1, notes: notes);
            Assert.Equal(title, details.Title);
            Assert.Equal(notes, details.Notes);
            Assert.Throws<DomainValidationException>(() => new RunDetails(title + "x", ActivityType.Easy, Start, 1, 1));
            Assert.Throws<DomainValidationException>(() => new RunDetails(title, ActivityType.Easy, Start, 1, 1, notes: notes + "x"));
            Assert.Throws<DomainValidationException>(() => Details(default(DateTimeOffset)));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        [InlineData(-1)]
        public void Details_InvalidMeasurementsAreRejected(double value)
        {
            Assert.Throws<DomainValidationException>(() => new RunDetails("Run", ActivityType.Easy, Start, value, 1));
            Assert.Throws<DomainValidationException>(() =>
                new RunDetails("Run", ActivityType.Easy, Start, 1, 1, elevationGainMeters: value));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(double.Epsilon, 1)]
        [InlineData(1, 0)]
        [InlineData(1, -1)]
        public void Details_InvalidDistanceDurationOrOverflowingPaceIsRejected(double distance, int duration)
        {
            Assert.Throws<DomainValidationException>(() => new RunDetails("Run", ActivityType.Easy, Start, distance, duration));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(99)]
        public void Details_UndefinedEnumsAreRejected(int value)
        {
            Assert.Throws<DomainValidationException>(() => new RunDetails("Run", (ActivityType)value, Start, 1, 1));
            Assert.Throws<DomainValidationException>(() => new RunDetails("Run", ActivityType.Long, Start, 1, 1, (SurfaceType)value));
            Assert.Throws<DomainValidationException>(() =>
                new RunDetails("Run", ActivityType.Race, Start, 1, 1, raceDistance: (RaceDistance)value));
        }

        [Fact]
        public void Details_RaceDistanceIsOptionalAndOnlyValidForRaces()
        {
            var race = new RunDetails("Local race", ActivityType.Race, Start, 4200, 900, SurfaceType.Trail);
            Assert.Null(race.RaceDistance);
            Assert.Throws<DomainValidationException>(() =>
                new RunDetails("Tempo", ActivityType.Tempo, Start, 5000, 1500, raceDistance: RaceDistance.FiveK));
        }

        [Theory]
        [InlineData(99, null, null, null, null, null)]
        [InlineData(null, 0, null, null, null, null)]
        [InlineData(null, null, -1, null, null, null)]
        [InlineData(null, 155, 154, null, null, null)]
        [InlineData(null, null, null, 0, null, null)]
        [InlineData(null, null, null, null, -1, null)]
        [InlineData(null, null, null, null, null, 0)]
        [InlineData(null, null, null, null, null, 11)]
        public void Details_InvalidMetricsAreRejected(int? elapsed, int? average, int? maximum,
            int? cadence, int? calories, int? effort)
        {
            Assert.Throws<DomainValidationException>(() => new RunDetails("Run", ActivityType.Easy, Start, 250, 100,
                elapsedSeconds: elapsed, averageHeartRate: average, maxHeartRate: maximum,
                averageCadence: cadence, calories: calories, perceivedEffort: effort));
        }

        [Theory]
        [InlineData(1, 140, null)]
        [InlineData(10, null, 180)]
        [InlineData(5, 150, 150)]
        public void Details_AllowsMetricBoundariesAndIndependentHeartRates(int effort, int? average, int? maximum)
        {
            var details = new RunDetails("Run", ActivityType.Tempo, Start, 250.5, 100, SurfaceType.Treadmill,
                elapsedSeconds: 100, averageHeartRate: average, maxHeartRate: maximum, elevationGainMeters: 0,
                calories: 0, perceivedEffort: effort, notes: " ");
            Assert.Equal(effort, details.PerceivedEffort);
            Assert.Null(details.Notes);
        }

        [Fact]
        public void CalculateRates_UsesTotalsAndSupportsLongDurations()
        {
            var totals = Run.CalculateRates(1000 + 3000, 240 + 1080);
            Assert.Equal(330, totals.SecondsPerKilometer);
            Assert.Equal(4000d / 1320, totals.MetersPerSecond);
            Assert.Equal(300, Run.CalculateRates(10_000_000_000, 3_000_000_000).SecondsPerKilometer);
        }

        [Fact]
        public void Update_ReplacesMeasurementsAndPreservesIdentity()
        {
            var run = Run.CreateManual(Owner,
                new RunDetails("Race", ActivityType.Race, Start, 1609.344, 420, SurfaceType.Track, RaceDistance.OneMile),
                Pair());
            var added = run.DateAdded;
            Assert.Equal(420, run.AveragePaceSecondsPerMile, 8);

            run.Update(Details(), null);

            Assert.Equal("River trail", run.Title);
            Assert.Equal(ActivityType.Long, run.ActivityType);
            Assert.Null(run.RaceDistance);
            Assert.Null(run.SurfaceType);
            Assert.Null(run.ShoeId);
            Assert.Equal(300, run.AveragePaceSecondsPerKilometer);
            Assert.Equal(Owner, run.UserId);
            Assert.Equal(added, run.DateAdded);
            Assert.Equal(RunSource.Manual, run.Source);
        }

        [Fact]
        public void ChangeShoe_AssignsReassignsAndClearsWithoutChangingShoeMileage()
        {
            var run = Run.CreateManual(Owner, Details());
            var retired = Pair(7);
            retired.Retire();
            run.ChangeShoe(Pair());
            Assert.Equal(42, run.ShoeId);
            run.ChangeShoe(retired);
            Assert.Equal(7, run.ShoeId);
            Assert.Equal(10, retired.StartingMileage);
            run.ChangeShoe(null);
            Assert.Null(run.ShoeId);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void CreateManual_RejectsInvalidShoeId(int id)
        {
            Assert.Throws<DomainValidationException>(() => Run.CreateManual(Owner, Details(), Pair(id)));
        }

        [Fact]
        public void ForeignShoe_IsRejectedWithoutReplacingAnyFields()
        {
            var foreign = Pair(7, "someone-else");
            foreign.Archive();
            var run = Run.CreateManual(Owner, Details(), Pair());
            var replacement = new RunDetails("Changed", ActivityType.Hill, Start.AddDays(1), 1, 1);
            Assert.Throws<KeyNotFoundException>(() => Run.CreateManual(Owner, replacement, foreign));
            Assert.Throws<KeyNotFoundException>(() => run.Update(replacement, foreign));
            Assert.Throws<KeyNotFoundException>(() => run.ChangeShoe(foreign));
            Assert.Equal(42, run.ShoeId);
            Assert.Equal("River trail", run.Title);
            Assert.Equal(Start, run.StartTime);
            Assert.Equal(5000, run.DistanceMeters);
        }

        [Fact]
        public void ArchivedShoe_UsesInclusiveInstantAndChecksChangedStart()
        {
            var shoe = Pair();
            shoe.Retire();
            shoe.Archive();
            var cutoff = shoe.DateArchived!.Value.ToOffset(TimeSpan.FromHours(-5));
            var run = Run.CreateManual(Owner, Details(cutoff), shoe);
            var tooLate = Details(cutoff.AddTicks(1));

            Assert.Throws<ShoeHistoryConflictException>(() => Run.CreateManual(Owner, tooLate, shoe));
            Assert.Throws<ShoeHistoryConflictException>(() => run.Update(tooLate, shoe));
            Assert.Equal(cutoff, run.StartTime);
            Assert.Equal(shoe.Id, run.ShoeId);
            run.Update(Details(cutoff.AddDays(-1)), shoe);
            Assert.Equal(cutoff.AddDays(-1), run.StartTime);
            run.ChangeShoe(null);
            Assert.Null(run.ShoeId);
        }

        [Fact]
        public void ShoeStatusChanges_PreserveExistingLinkThroughUnrelatedEdits()
        {
            var shoe = Pair();
            var start = DateTimeOffset.UtcNow.AddDays(1);
            var run = Run.CreateManual(Owner, Details(start), shoe);
            shoe.Retire();
            shoe.Archive();
            run.Update(new RunDetails("Edited", ActivityType.Long, start, 5100, 1500), shoe);
            Assert.Equal(shoe.Id, run.ShoeId);
            Assert.Equal("Edited", run.Title);
            run.ChangeShoe(null);
            Assert.Throws<ShoeHistoryConflictException>(() => run.ChangeShoe(shoe));
            Assert.Null(run.ShoeId);
            shoe.Restore();
            shoe.Reactivate();
            Assert.Null(run.ShoeId);
        }
    }
}
