using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace StrideKit.Application.DTOs.Requests.Shoes
{
    public class CreateShoeRequest : IValidatableObject
    {
        [MaxLength(100)]
        public string? NickName { get; set; }

        [Required, MaxLength(100)]
        public required string Brand { get; set; }

        [Required, MaxLength(100)]
        public required string Model { get; set; }

        [MaxLength(100)]
        public string? Colorway { get; set; }

        public DateOnly? PurchaseDate { get; set; }

        [Range(0d, double.MaxValue)]
        public double StartingMileage { get; set; }

        [Range(0d, double.MaxValue, MinimumIsExclusive = true)]
        public double? SuggestedReplacementMileage { get; set; }

        public string? Image { get; set; }

        [MaxLength(2000)]
        public string? Notes { get; set; }

        [Required]
        public List<RunType> RunTypes { get; set; } = new();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!Shoe.IsValidPurchaseDate(PurchaseDate))
                yield return new ValidationResult(Shoe.PurchaseDateError, new[] { nameof(PurchaseDate) });

            if (RunTypes?.Any(type => !Enum.IsDefined(type)) == true)
                yield return new ValidationResult("Unknown run type.", new[] { nameof(RunTypes) });
        }
    }
}
