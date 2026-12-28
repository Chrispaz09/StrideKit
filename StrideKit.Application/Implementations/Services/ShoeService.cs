using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Application.DTOs.Requests.Shoes;
using StrideKit.Application.DTOs.Responses.Shoes;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Application.Interfaces.Services;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Application.Implementations.Services
{
    public class ShoeService : IShoeService
    {
        private readonly IShoeRepository _shoeRepository;

        private readonly ICurrentUserService _currentUserService;

        public ShoeService(IShoeRepository shoeRepository, ICurrentUserService currentUserService)
        {
            _shoeRepository = shoeRepository;
            _currentUserService = currentUserService;
        }

        private static ShoeResponse MapToResponse(Shoe shoe, double totalDistanceMeters)
        {
            return new ShoeResponse
            {
                Id = shoe.Id,
                UserId = shoe.UserId,
                Brand = shoe.Brand,
                Model = shoe.Model,
                Nickname = shoe.NickName,
                Colorway = shoe.Colorway,
                Image = shoe.Image,
                PurchaseDate = shoe.PurchaseDate,
                Notes = shoe.Notes,
                RunTypes = shoe.RunTypes,
                DateAdded = shoe.DateAdded,
                DateArchived = shoe.DateArchived,
                DateRetired = shoe.DateRetired,
                Status = shoe.Status,
                IsArchived = shoe.IsArchived,
                StartingMileage = shoe.StartingMileage,
                CurrentMileage = shoe.CalculateCurrentMileage(totalDistanceMeters),
                SuggestedReplacementMileage = shoe.SuggestedReplacementMileage
            };
        }

        public async Task ArchiveShoeAsync(int id, CancellationToken token = default)
        {
            var shoe = await GetShoeAsync(id, token);

            shoe.Archive();

            await _shoeRepository.SaveChangesAsync(token);
        }

        public async Task<ShoeResponse> CreateShoeAsync(CreateShoeRequest request, CancellationToken token = default)
        {

            var shoe = new Shoe(request.Brand, request.Model, request.StartingMileage, _currentUserService.UserId)
            {
                NickName = request.NickName,
                Colorway = request.Colorway,
                Image = request.Image,
                PurchaseDate = request.PurchaseDate,
                Notes = request.Notes,
                RunTypes = request.RunTypes,
            };

            shoe.SetSuggestedReplacementMileage(request.SuggestedReplacementMileage);

            await _shoeRepository.AddAsync(shoe, token);

            return MapToResponse(shoe, 0);

        }

        public async Task<IReadOnlyList<ShoeResponse>> GetAllShoesAsync(bool archived = false, CancellationToken token = default)
        {
            var shoes = await _shoeRepository.GetAllWithDistanceAsync(_currentUserService.UserId, archived, token);

            return shoes.Select(row => MapToResponse(row.Shoe, row.TotalDistanceMeters)).ToList();
        }

        private async Task<Shoe> GetShoeAsync(int id, CancellationToken token = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);

            var shoe = await _shoeRepository.GetByIdAsync(id, _currentUserService.UserId, token)
                        ?? throw new KeyNotFoundException($"Shoe with ID {id} was not found.");
            return shoe;
        }

        public async Task<ShoeResponse> GetShoeByIdAsync(int id, CancellationToken token = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
            var row = await _shoeRepository.GetWithDistanceAsync(id, _currentUserService.UserId, token)
                ?? throw new KeyNotFoundException($"Shoe with ID {id} was not found.");
            return MapToResponse(row.Shoe, row.TotalDistanceMeters);
        }

        public async Task ReactivateShoeAsync(int id, CancellationToken token = default)
        {
            var shoe = await GetShoeAsync(id, token);

            shoe.Reactivate();

            await _shoeRepository.SaveChangesAsync(token);
        }

        public async Task RestoreShoeAsync(int id, CancellationToken token = default)
        {
            var shoe = await GetShoeAsync(id, token);

            shoe.Restore();

            await _shoeRepository.SaveChangesAsync(token);
        }

        public async Task RetireShoeAsync(int id, CancellationToken token = default)
        {
            var shoe = await GetShoeAsync(id, token);

            shoe.Retire();

            await _shoeRepository.SaveChangesAsync(token);
        }

        public async Task<ShoeResponse> UpdateShoeAsync(int id, UpdateShoeRequest request, CancellationToken token = default)
        {
            var shoe = await GetShoeAsync(id, token);

            if (shoe.IsArchived)
                throw new ArchivedShoeException();

            shoe.SetBrandAndModel(request.Brand, request.Model);

            shoe.SetStartingMileage(request.StartingMileage);

            shoe.SetSuggestedReplacementMileage(request.SuggestedReplacementMileage);

            shoe.NickName = request.NickName;
            shoe.Colorway = request.Colorway;
            shoe.PurchaseDate = request.PurchaseDate;
            shoe.Image = request.Image;
            shoe.Notes = request.Notes;
            shoe.RunTypes = request.RunTypes;

            await _shoeRepository.SaveChangesAsync(token);

            return await GetShoeByIdAsync(id, token);
        }
    }
}
