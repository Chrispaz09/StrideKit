namespace StrideKit.Application.DTOs.Responses.Runs
{
    public sealed record RunListResponse(
        int Page,
        int PageSize,
        RunSummaryResponse Summary,
        IReadOnlyList<RunResponse> Items);
}
