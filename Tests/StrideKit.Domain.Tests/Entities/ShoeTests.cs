using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;
using Xunit;

namespace StrideKit.Domain.Tests.Entities
{
    public class ShoeTests
    {
        private const string OwnerId = "runner";

        [Theory]
        [InlineData(0, 10)]
        [InlineData(1609.344, 11)]
        [InlineData(3218.688, 12)]
        [InlineData(804.672, 10.5)]
        public void CalculateCurrentMileage_AddsMetersAsMilesWithoutChangingBaseline(double meters, double expected)
        {
            var shoe = new Shoe("Brand", "Model", 10, OwnerId);
            Assert.Equal(expected, shoe.CalculateCurrentMileage(meters), 10);
            shoe.Retire();
            shoe.Archive();
            Assert.Equal(expected, shoe.CalculateCurrentMileage(meters), 10);
            Assert.Equal(10, shoe.StartingMileage);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void CalculateCurrentMileage_RejectsInvalidAggregate(double meters)
        {
            var shoe = new Shoe("Brand", "Model", 10, OwnerId);
            Assert.Throws<DomainValidationException>(() => shoe.CalculateCurrentMileage(meters));
        }

        [Fact]
        public void CalculateCurrentMileage_RejectsOverflow()
        {
            var shoe = new Shoe("Brand", "Model", double.MaxValue, OwnerId);
            Assert.Throws<DomainValidationException>(() => shoe.CalculateCurrentMileage(double.MaxValue));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Constructor_MissingOwner_ThrowsDomainValidationException(string? userId)
        {
            Assert.Throws<DomainValidationException>(() => new Shoe("Brooks", "Ghost", 0, userId!));
        }

        [Theory]
        [InlineData(1989, 12, 31)]
        [InlineData(3001, 1, 1)]
        public void PurchaseDate_OutOfRange_PreservesPreviousDate(int year, int month, int day)
        {
            var original = new DateOnly(1990, 1, 1);
            var shoe = new Shoe("Brand", "Model", 0, OwnerId) { PurchaseDate = original };
            Assert.Throws<DomainValidationException>(() => shoe.PurchaseDate = new DateOnly(year, month, day));
            Assert.Equal(original, shoe.PurchaseDate);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(25.5)]
        public void Constructor_ValidShoe_StartsActiveAndUnarchived(double mileage)
        {
            var before = DateTimeOffset.UtcNow;

            var shoe = new Shoe("Brooks", "Ghost", mileage, OwnerId);
            Assert.Equal(OwnerId, shoe.UserId);

            Assert.Equal("Brooks", shoe.Brand);
            Assert.Equal("Ghost", shoe.Model);
            Assert.Equal(mileage, shoe.StartingMileage);
            Assert.InRange(shoe.DateAdded, before, DateTimeOffset.UtcNow);
            Assert.Equal(ShoeStatus.Active, shoe.Status);
            Assert.False(shoe.IsArchived);
            Assert.Null(shoe.DateArchived);
            Assert.Null(shoe.DateRetired);
        }

        [Theory]
        [InlineData(null, "Ghost")]
        [InlineData("", "Ghost")]
        [InlineData("  ", "Ghost")]
        [InlineData("Brooks", null)]
        [InlineData("Brooks", "")]
        [InlineData("Brooks", "\t")]
        public void Constructor_MissingBrandOrModel_RejectsInput(string? brand, string? model)
        {
            Assert.Throws<DomainValidationException>(() => new Shoe(brand!, model!, 0, OwnerId));
        }

        [Theory]
        [InlineData(null, "Ghost")]
        [InlineData("", "Ghost")]
        [InlineData("  ", "Ghost")]
        [InlineData("Brooks", null)]
        [InlineData("Brooks", "")]
        [InlineData("Brooks", "\t")]
        public void SetBrandAndModel_MissingBrandOrModel_RejectsInput(string? brand, string? model)
        {
            var shoe = new Shoe("Saucony", "Ride", 0, OwnerId);

            Assert.Throws<DomainValidationException>(() => shoe.SetBrandAndModel(brand!, model!));

            Assert.Equal("Saucony", shoe.Brand);
            Assert.Equal("Ride", shoe.Model);
        }

        [Fact]
        public void SetBrandAndModel_ValidValues_UpdatesBothFields()
        {
            var shoe = new Shoe("Saucony", "Ride", 0, OwnerId);

            shoe.SetBrandAndModel("Brooks", "Ghost");

            Assert.Equal("Brooks", shoe.Brand);
            Assert.Equal("Ghost", shoe.Model);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void SetStartingMileage_InvalidValue_RejectsCreationAndEdit(double mileage)
        {
            var shoe = new Shoe("Brooks", "Ghost", 25, OwnerId);

            Assert.Throws<DomainValidationException>(() => new Shoe("Brooks", "Ghost", mileage, OwnerId));
            Assert.Throws<DomainValidationException>(() => shoe.SetStartingMileage(mileage));
            Assert.Equal(25, shoe.StartingMileage);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void SetSuggestedReplacementMileage_InvalidValue_PreservesPreviousThreshold(double mileage)
        {
            var shoe = new Shoe("Brooks", "Ghost", 0, OwnerId);
            shoe.SetSuggestedReplacementMileage(300);

            Assert.Throws<DomainValidationException>(() => shoe.SetSuggestedReplacementMileage(mileage));

            Assert.Equal(300d, shoe.SuggestedReplacementMileage);
        }

        [Theory]
        [InlineData(300.5)]
        [InlineData(301)]
        public void SetStartingMileage_ThresholdMetOrExceeded_DoesNotRetire(double mileage)
        {
            var shoe = new Shoe("Brooks", "Ghost", 0, OwnerId);
            shoe.SetSuggestedReplacementMileage(300.5);

            shoe.SetStartingMileage(mileage);

            Assert.Equal(300.5, shoe.SuggestedReplacementMileage);
            Assert.Equal(ShoeStatus.Active, shoe.Status);
            Assert.Null(shoe.DateRetired);
        }

        [Fact]
        public void SetSuggestedReplacementMileage_Null_ClearsThreshold()
        {
            var shoe = new Shoe("Brooks", "Ghost", 0, OwnerId);
            shoe.SetSuggestedReplacementMileage(300);

            shoe.SetSuggestedReplacementMileage(null);

            Assert.Null(shoe.SuggestedReplacementMileage);
        }

        [Fact]
        public void Restore_ArchivedRetiredShoe_PreservesRetirementUntilReactivated()
        {
            var shoe = new Shoe("Brooks", "Ghost", 0, OwnerId);
            shoe.Retire();
            var retired = shoe.DateRetired;
            Assert.NotNull(retired);
            Assert.Equal(ShoeStatus.Retired, shoe.Status);
            shoe.Retire();
            Assert.Equal(retired, shoe.DateRetired);

            shoe.Archive();
            Assert.True(shoe.IsArchived);
            Assert.Equal(ShoeStatus.Retired, shoe.Status);
            Assert.Equal(retired, shoe.DateRetired);

            shoe.Restore();
            Assert.False(shoe.IsArchived);
            Assert.Null(shoe.DateArchived);
            Assert.Equal(ShoeStatus.Retired, shoe.Status);
            Assert.Equal(retired, shoe.DateRetired);

            shoe.Reactivate();
            Assert.Equal(ShoeStatus.Active, shoe.Status);
            Assert.Null(shoe.DateRetired);
        }

        [Fact]
        public void Archive_ActiveShoe_RepeatedOperationsPreserveState()
        {
            var shoe = new Shoe("Brooks", "Ghost", 0, OwnerId);
            shoe.Archive();
            var archived = shoe.DateArchived;
            Assert.NotNull(archived);

            shoe.Archive();

            Assert.Equal(archived, shoe.DateArchived);
            Assert.True(shoe.IsArchived);
            Assert.Equal(ShoeStatus.Active, shoe.Status);
            shoe.Restore();
            shoe.Restore();
            shoe.Reactivate();
            Assert.False(shoe.IsArchived);
            Assert.Equal(ShoeStatus.Active, shoe.Status);
            Assert.Null(shoe.DateRetired);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RetireAndReactivate_ArchivedShoe_RejectBothWithoutChangingState(bool retired)
        {
            var shoe = new Shoe("Brooks", "Ghost", 0, OwnerId);
            if (retired)
                shoe.Retire();
            shoe.Archive();
            var original = (shoe.Status, shoe.DateRetired, shoe.DateArchived);

            Assert.Throws<ArchivedShoeException>(shoe.Retire);
            Assert.Equal(original, (shoe.Status, shoe.DateRetired, shoe.DateArchived));
            Assert.Throws<ArchivedShoeException>(shoe.Reactivate);
            Assert.Equal(original, (shoe.Status, shoe.DateRetired, shoe.DateArchived));
        }
    }
}
