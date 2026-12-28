using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrideKit.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Shoes_UserId",
                table: "Shoes");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Shoes_UserId_Id",
                table: "Shoes",
                columns: new[] { "UserId", "Id" })
                .Annotation("SqlServer:Clustered", false);

            migrationBuilder.CreateTable(
                name: "Runs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ShoeId = table.Column<int>(type: "int", nullable: true),
                    Source = table.Column<int>(type: "int", nullable: false),
                    ExternalActivityId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true, collation: "Latin1_General_100_BIN2"),
                    DateAdded = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ActivityType = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DistanceMeters = table.Column<double>(type: "float", nullable: false),
                    DurationSeconds = table.Column<int>(type: "int", nullable: false),
                    SurfaceType = table.Column<int>(type: "int", nullable: true),
                    RaceDistance = table.Column<int>(type: "int", nullable: true),
                    ElapsedSeconds = table.Column<int>(type: "int", nullable: true),
                    AverageHeartRate = table.Column<int>(type: "int", nullable: true),
                    MaxHeartRate = table.Column<int>(type: "int", nullable: true),
                    AverageCadence = table.Column<int>(type: "int", nullable: true),
                    ElevationGainMeters = table.Column<double>(type: "float", nullable: true),
                    Calories = table.Column<int>(type: "int", nullable: true),
                    PerceivedEffort = table.Column<int>(type: "int", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Runs", x => x.Id);
                    table.CheckConstraint("CK_Runs_ActivityType", "[ActivityType] IN (1, 2, 3, 4, 5, 6, 7, 8, 9, 10)");
                    table.CheckConstraint("CK_Runs_Cadence", "[AverageCadence] IS NULL OR [AverageCadence] > 0");
                    table.CheckConstraint("CK_Runs_Calories", "[Calories] IS NULL OR [Calories] >= 0");
                    table.CheckConstraint("CK_Runs_Distance", "[DistanceMeters] > 0");
                    table.CheckConstraint("CK_Runs_Duration", "[DurationSeconds] > 0");
                    table.CheckConstraint("CK_Runs_Effort", "[PerceivedEffort] IS NULL OR [PerceivedEffort] BETWEEN 1 AND 10");
                    table.CheckConstraint("CK_Runs_Elapsed", "[ElapsedSeconds] IS NULL OR [ElapsedSeconds] >= [DurationSeconds]");
                    table.CheckConstraint("CK_Runs_Elevation", "[ElevationGainMeters] IS NULL OR [ElevationGainMeters] >= 0");
                    table.CheckConstraint("CK_Runs_HeartRate", "([AverageHeartRate] IS NULL OR [AverageHeartRate] > 0) AND ([MaxHeartRate] IS NULL OR [MaxHeartRate] > 0) AND ([AverageHeartRate] IS NULL OR [MaxHeartRate] IS NULL OR [AverageHeartRate] <= [MaxHeartRate])");
                    table.CheckConstraint("CK_Runs_RaceDistance", "[RaceDistance] IS NULL OR ([ActivityType] = 9 AND [RaceDistance] IN (1, 2, 3, 4, 5, 6, 7, 8, 9))");
                    table.CheckConstraint("CK_Runs_Source", "[Source] IN (1, 2, 3) AND ([Source] <> 1 OR [ExternalActivityId] IS NULL)");
                    table.CheckConstraint("CK_Runs_SurfaceType", "[SurfaceType] IS NULL OR [SurfaceType] IN (1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("CK_Runs_Title", "LEN(TRIM([Title])) > 0");
                    table.ForeignKey(
                        name: "FK_Runs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Runs_Shoes_UserId_ShoeId",
                        columns: x => new { x.UserId, x.ShoeId },
                        principalTable: "Shoes",
                        principalColumns: new[] { "UserId", "Id" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_Runs_UserId_ShoeId_StartTime_Id",
                table: "Runs",
                columns: new[] { "UserId", "ShoeId", "StartTime", "Id" },
                descending: new[] { false, false, true, true })
                .Annotation("SqlServer:Include", new[] { "DistanceMeters", "DurationSeconds" });

            migrationBuilder.CreateIndex(
                name: "IX_Runs_UserId_Source_ExternalActivityId",
                table: "Runs",
                columns: new[] { "UserId", "Source", "ExternalActivityId" },
                unique: true,
                filter: "[ExternalActivityId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Runs_UserId_StartTime_Id",
                table: "Runs",
                columns: new[] { "UserId", "StartTime", "Id" },
                descending: new[] { false, true, true })
                .Annotation("SqlServer:Include", new[] { "ActivityType", "DistanceMeters", "DurationSeconds" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Runs");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Shoes_UserId_Id",
                table: "Shoes");

            migrationBuilder.CreateIndex(
                name: "IX_Shoes_UserId",
                table: "Shoes",
                column: "UserId");
        }
    }
}
