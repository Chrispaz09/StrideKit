using StrideKit.Application.DTOs.Requests.Shoes;
using StrideKit.Application.DTOs.Responses.Shoes;
using StrideKit.Domain.Entities;

namespace StrideKit.Application.Interfaces.Services
{
    public interface IShoeService
    {
        Task<ShoeResponse> CreateShoeAsync(CreateShoeRequest request, CancellationToken token = default);

        Task<ShoeResponse> UpdateShoeAsync(int id, UpdateShoeRequest request, CancellationToken token = default);

        Task<ShoeResponse> GetShoeByIdAsync(int id, CancellationToken token = default);

        Task<IReadOnlyList<ShoeResponse>> GetAllShoesAsync(bool archived = false, CancellationToken token = default);

        Task RetireShoeAsync(int id, CancellationToken token = default);

        Task ReactivateShoeAsync(int id, CancellationToken token = default);

        Task ArchiveShoeAsync(int id, CancellationToken token = default);

        Task RestoreShoeAsync(int id, CancellationToken token = default);
    }
}
