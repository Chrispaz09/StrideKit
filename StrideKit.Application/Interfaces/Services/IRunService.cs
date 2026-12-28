using StrideKit.Application.DTOs.Requests.Runs;
using StrideKit.Application.DTOs.Responses.Runs;

namespace StrideKit.Application.Interfaces.Services
{
    public interface IRunService
    {
        Task<RunListResponse> GetAllRunsAsync(RunQuery query, CancellationToken token = default);
        Task<RunResponse> GetRunByIdAsync(int id, CancellationToken token = default);
        Task<RunResponse> CreateRunAsync(CreateRunRequest request, CancellationToken token = default);
        Task<RunResponse> UpdateRunAsync(int id, UpdateRunRequest request, CancellationToken token = default);
        Task DeleteRunAsync(int id, CancellationToken token = default);
    }
}
