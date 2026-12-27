namespace StrideKit.Application.DTOs.Responses.Runs
{
    public sealed record RunSummaryResponse(
        long Count,
        double TotalDistanceMeters,
        long TotalDurationSeconds,
        double? AveragePaceSecondsPerMile,
        double? AveragePaceSecondsPerKilometer,
        double? AverageSpeedMetersPerSecond);
}
