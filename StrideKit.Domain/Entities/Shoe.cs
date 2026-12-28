using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Domain.Entities
{
    public class Shoe
    {
        public int Id { get; set; }

        public string? NickName { get; set; }

        public string Brand { get; private set; }

        public string Model { get; private set; }

        public string? Colorway { get; set; }

        public double StartingMileage { get; private set; }

        public double? SuggestedReplacementMileage { get; private set; }

        public string? Image { get; set; }

        public string? Notes { get; set; }

        public bool IsArchived => DateArchived.HasValue;  

        public ShoeStatus Status { get; private set; } = ShoeStatus.Active;

        public const string PurchaseDateError = "Purchase date must be between January 1, 1990 and December 31, 3000.";

        public string UserId { get; private set; }

        public static bool IsValidPurchaseDate(DateOnly? date) =>
            date is null or { Year: >= 1990 and <= 3000 };

        public DateOnly? PurchaseDate
        {
            get;
            set
            {
                if (!IsValidPurchaseDate(value))
                    throw new DomainValidationException(PurchaseDateError);

                field = value;
            }
        }

        public DateTimeOffset DateAdded { get; private set; }

        public DateTimeOffset? DateRetired { get; private set; }

        public DateTimeOffset? DateArchived { get; private set; }

        public List<RunType> RunTypes { get; set; } = new();

        public Shoe(string brand, string model, double startingMileage, string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
                throw new DomainValidationException("A shoe owner is required.");

            SetBrandAndModel(brand, model);
            SetStartingMileage(startingMileage);
            DateAdded = DateTimeOffset.UtcNow;
            UserId = userId;
        }

        private void EnsureNotArchived()
        {
            if (IsArchived)
            {
                throw new ArchivedShoeException();
            }
        }

        public double CalculateCurrentMileage(double totalDistanceMeters)
        {
            if (!double.IsFinite(totalDistanceMeters) || totalDistanceMeters < 0)
                throw new DomainValidationException("Total run distance must be finite and nonnegative.");

            var mileage = StartingMileage + totalDistanceMeters / Run.MetersPerMile;
            if (!double.IsFinite(mileage))
                throw new DomainValidationException("Calculated mileage must be finite.");

            return mileage;
        }

        public void SetStartingMileage(double mileage)
        {
            if (mileage < 0 || !double.IsFinite(mileage))
                throw new DomainValidationException("Invalid starting mileage.");

            StartingMileage = mileage;
        }

        public void SetSuggestedReplacementMileage(double? suggestedReplacementMileage)
        {
            if (suggestedReplacementMileage is double mileage && (mileage <= 0 || !double.IsFinite(mileage)))
                throw new DomainValidationException("Suggested replacement mileage must be finite and greater than zero.");

            SuggestedReplacementMileage = suggestedReplacementMileage;
        }

        public void SetBrandAndModel(string brand, string model) 
        {
            if (string.IsNullOrWhiteSpace(brand))
                throw new DomainValidationException("Brand is required.");

            if (string.IsNullOrWhiteSpace(model))
                throw new DomainValidationException("Model is required.");

            Brand = brand; 
            Model = model; 
        }

        public void Retire()
        {
            EnsureNotArchived();

            Status = ShoeStatus.Retired;
            DateRetired ??= DateTimeOffset.UtcNow;
        }

        public void Archive() => DateArchived ??= DateTimeOffset.UtcNow;

        public void Restore() 
        { 
            DateArchived = null; 
        }

        public void Reactivate() 
        { 
            EnsureNotArchived(); 
            Status = ShoeStatus.Active;
            DateRetired = null;
        }

    }
}
