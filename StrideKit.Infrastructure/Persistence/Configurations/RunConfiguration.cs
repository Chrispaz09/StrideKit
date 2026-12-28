using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Infrastructure.Identity.Entities;

namespace StrideKit.Infrastructure.Persistence.Configurations;

public sealed class RunConfiguration : IEntityTypeConfiguration<Run>
{
    public void Configure(EntityTypeBuilder<Run> builder)
    {
        builder.ToTable("Runs", table =>
        {
            table.HasCheckConstraint("CK_Runs_Title", "LEN(TRIM([Title])) > 0");
            table.HasCheckConstraint("CK_Runs_Distance", "[DistanceMeters] > 0");
            table.HasCheckConstraint("CK_Runs_Duration", "[DurationSeconds] > 0");
            table.HasCheckConstraint("CK_Runs_Elapsed", "[ElapsedSeconds] IS NULL OR [ElapsedSeconds] >= [DurationSeconds]");
            table.HasCheckConstraint("CK_Runs_HeartRate",
                "([AverageHeartRate] IS NULL OR [AverageHeartRate] > 0) AND " +
                "([MaxHeartRate] IS NULL OR [MaxHeartRate] > 0) AND " +
                "([AverageHeartRate] IS NULL OR [MaxHeartRate] IS NULL OR [AverageHeartRate] <= [MaxHeartRate])");
            table.HasCheckConstraint("CK_Runs_Cadence", "[AverageCadence] IS NULL OR [AverageCadence] > 0");
            table.HasCheckConstraint("CK_Runs_Elevation", "[ElevationGainMeters] IS NULL OR [ElevationGainMeters] >= 0");
            table.HasCheckConstraint("CK_Runs_Calories", "[Calories] IS NULL OR [Calories] >= 0");
            table.HasCheckConstraint("CK_Runs_Effort", "[PerceivedEffort] IS NULL OR [PerceivedEffort] BETWEEN 1 AND 10");
            table.HasCheckConstraint("CK_Runs_ActivityType", $"[ActivityType] IN ({Codes<ActivityType>()})");
            table.HasCheckConstraint("CK_Runs_SurfaceType",
                $"[SurfaceType] IS NULL OR [SurfaceType] IN ({Codes<SurfaceType>()})");
            table.HasCheckConstraint("CK_Runs_RaceDistance",
                $"[RaceDistance] IS NULL OR ([ActivityType] = {(int)ActivityType.Race} AND [RaceDistance] IN ({Codes<RaceDistance>()}))");
            table.HasCheckConstraint("CK_Runs_Source",
                $"[Source] IN ({Codes<RunSource>()}) AND ([Source] <> {(int)RunSource.Manual} OR [ExternalActivityId] IS NULL)");
        });

        builder.HasKey(run => run.Id);
        builder.Property(run => run.Title).HasMaxLength(RunDetails.MaxTitleLength).IsRequired();
        builder.Property(run => run.Notes).HasMaxLength(RunDetails.MaxNotesLength);
        builder.Property(run => run.ExternalActivityId).HasMaxLength(128).UseCollation("Latin1_General_100_BIN2");
        builder.Ignore(run => run.AveragePaceSecondsPerMile);
        builder.Ignore(run => run.AveragePaceSecondsPerKilometer);
        builder.Ignore(run => run.AverageSpeedMetersPerSecond);

        builder.HasOne<ApplicationUser>()
            .WithMany(user => user.Runs)
            .HasForeignKey(run => run.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.ClientNoAction);

        // The owner is required even when ShoeId is null.
        builder.HasOne<Shoe>()
            .WithMany()
            .HasForeignKey(run => new { run.UserId, run.ShoeId })
            .HasPrincipalKey(shoe => new { shoe.UserId, shoe.Id })
            .OnDelete(DeleteBehavior.ClientNoAction);

        builder.HasIndex(run => new { run.UserId, run.StartTime, run.Id })
            .IsDescending(false, true, true)
            .IncludeProperties(run => new { run.ActivityType, run.DistanceMeters, run.DurationSeconds });
        builder.HasIndex(run => new { run.UserId, run.ShoeId, run.StartTime, run.Id })
            .IsDescending(false, false, true, true)
            .IncludeProperties(run => new { run.DistanceMeters, run.DurationSeconds });
        builder.HasIndex(run => new { run.UserId, run.Source, run.ExternalActivityId })
            .IsUnique()
            .HasFilter("[ExternalActivityId] IS NOT NULL");
    }

    private static string Codes<T>() where T : struct, Enum =>
        string.Join(", ", Enum.GetValues<T>().Select(value => Convert.ToInt32(value)));
}
