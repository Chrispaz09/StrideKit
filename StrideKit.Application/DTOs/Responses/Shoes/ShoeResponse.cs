using StrideKit.Domain.Enums;

namespace StrideKit.Application.DTOs.Responses.Shoes
{
    public class ShoeResponse
    {
        public int Id { get; set; }

        public required string UserId { get; init; }

        public string? Nickname { get; init; }

        public required string Brand { get; init; }

        public required string Model { get; init; }

        public string? Colorway { get; init; }

        public double StartingMileage { get; init; }

        public double CurrentMileage { get; init; }

        public double? SuggestedReplacementMileage { get; init; }

        public string? Image { get; init; }

        public string? Notes { get; init; }

        public ShoeStatus Status { get; init; }

        public DateOnly? PurchaseDate { get; init; }

        public DateTimeOffset DateAdded { get; init; }

        public DateTimeOffset? DateRetired { get; init; }

        public DateTimeOffset? DateArchived { get; init; }

        public bool IsArchived { get; init; }

        public IReadOnlyList<RunType> RunTypes { get; init; }
            = Array.Empty<RunType>();
    }
}

