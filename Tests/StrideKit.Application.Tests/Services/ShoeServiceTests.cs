using Moq;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Application.DTOs.Requests.Shoes;
using StrideKit.Application.Implementations.Services;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Domain.Entities;
using StrideKit.Domain.Enums;
using StrideKit.Domain.Exceptions;
using Xunit;

namespace StrideKit.Application.Tests.Services
{
    public class ShoeServiceTests
    {
        private const string OwnerId = "runner";
        private readonly Mock<IShoeRepository> _repository = new();
        private readonly ShoeService _service;

        public ShoeServiceTests()
        {
            _service = new ShoeService(_repository.Object, Mock.Of<ICurrentUserService>(user => user.UserId == OwnerId));
        }

        private Shoe ExistingShoe()
        {
            var shoe = new Shoe("Brooks", "Ghost", 10, OwnerId) { Id = 42 };
            _repository.Setup(r => r.GetByIdAsync(shoe.Id, OwnerId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(shoe);
            _repository.Setup(r => r.GetWithDistanceAsync(shoe.Id, OwnerId, TestContext.Current.CancellationToken))
                .ReturnsAsync(new ShoeWithDistance(shoe, 3218.688));
            return shoe;
        }

        private void VerifyNoWrites()
        {
            _repository.Verify(r => r.AddAsync(It.IsAny<Shoe>(), It.IsAny<CancellationToken>()), Times.Never);
            _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(300.5)]
        public async Task CreateShoeAsync_ValidRequest_AddsOnceAndReturnsGeneratedId(double? threshold)
        {
            var request = new CreateShoeRequest
            {
                Brand = "Saucony", Model = "Ride", NickName = "Daily", StartingMileage = 20.5,
                SuggestedReplacementMileage = threshold, RunTypes = [RunType.EasyRun, RunType.LongRun],
                PurchaseDate = new DateOnly(2025, 4, 1), Colorway = "Blue", Notes = "Road", Image = "ride.png"
            };
            _repository.Setup(r => r.AddAsync(It.IsAny<Shoe>(), It.IsAny<CancellationToken>()))
                .Callback<Shoe, CancellationToken>((shoe, _) => shoe.Id = 73)
                .Returns(Task.CompletedTask);

            var result = await _service.CreateShoeAsync(request, TestContext.Current.CancellationToken);

            _repository.Verify(r => r.AddAsync(It.Is<Shoe>(s =>
                s.UserId == OwnerId && s.Brand == request.Brand && s.Model == request.Model && s.NickName == request.NickName &&
                s.StartingMileage == request.StartingMileage && s.SuggestedReplacementMileage == threshold &&
                s.RunTypes.SequenceEqual(request.RunTypes) && s.PurchaseDate == request.PurchaseDate &&
                s.Colorway == request.Colorway && s.Image == request.Image && s.Notes == request.Notes),
                It.IsAny<CancellationToken>()), Times.Once);
            _repository.VerifyNoOtherCalls();
            Assert.Equal(73, result.Id);
            Assert.Equal(20.5, result.CurrentMileage);
            Assert.Equal(request.NickName, result.Nickname);
            Assert.Equal(request.RunTypes, result.RunTypes);
            Assert.Equal(threshold, result.SuggestedReplacementMileage);
        }

        [Theory]
        [InlineData(-1, 300)]
        [InlineData(0, 0)]
        public async Task CreateShoeAsync_InvalidMileage_RejectsWithoutAdding(double starting, double threshold)
        {
            var request = new CreateShoeRequest
            {
                Brand = "Brooks", Model = "Ghost", StartingMileage = starting,
                SuggestedReplacementMileage = threshold
            };

            await Assert.ThrowsAsync<DomainValidationException>(() => _service.CreateShoeAsync(request, TestContext.Current.CancellationToken));

            VerifyNoWrites();
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task GetShoeByIdAsync_InvalidId_RejectsBeforeLookup(int id)
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetShoeByIdAsync(id, TestContext.Current.CancellationToken));

            _repository.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task GetShoeByIdAsync_ArchivedRetiredShoe_ReturnsLifecycleDetails()
        {
            var shoe = ExistingShoe();
            shoe.Retire();
            shoe.Archive();

            var result = await _service.GetShoeByIdAsync(shoe.Id, TestContext.Current.CancellationToken);

            Assert.Equal(shoe.Id, result.Id);
            Assert.True(result.IsArchived);
            Assert.Equal(12, result.CurrentMileage, 8);
            Assert.Equal(shoe.DateArchived, result.DateArchived);
            Assert.Equal(ShoeStatus.Retired, result.Status);
            Assert.Equal(shoe.DateRetired, result.DateRetired);
            VerifyNoWrites();
        }

        [Fact]
        public async Task GetAllShoesAsync_DefaultFilter_RequestsUnarchivedAndReturnsEmptyList()
        {
            _repository.Setup(r => r.GetAllWithDistanceAsync(OwnerId, false, TestContext.Current.CancellationToken))
                .ReturnsAsync(Array.Empty<ShoeWithDistance>());

            var result = await _service.GetAllShoesAsync(token: TestContext.Current.CancellationToken);

            Assert.Empty(result);
            _repository.Verify(r => r.GetAllWithDistanceAsync(OwnerId, false, TestContext.Current.CancellationToken), Times.Once);
            _repository.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GetAllShoesAsync_ExplicitFilter_ForwardsFilterAndMapsResults(bool archived)
        {
            var shoe = new Shoe("Brooks", "Ghost", 5, OwnerId) { Id = 9 };
            if (archived)
                shoe.Archive();
            _repository.Setup(r => r.GetAllWithDistanceAsync(OwnerId, archived, TestContext.Current.CancellationToken))
                .ReturnsAsync(new[] { new ShoeWithDistance(shoe, 1609.344) });

            var result = Assert.Single(await _service.GetAllShoesAsync(archived, TestContext.Current.CancellationToken));

            Assert.Equal(shoe.Id, result.Id);
            Assert.Equal(archived, result.IsArchived);
            Assert.Equal(6, result.CurrentMileage, 8);
            _repository.Verify(r => r.GetAllWithDistanceAsync(OwnerId, archived, TestContext.Current.CancellationToken), Times.Once);
            _repository.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task UpdateShoeAsync_ValidEdit_PreservesIdentityAndLifecycleAndSavesOnce(bool retired)
        {
            var shoe = ExistingShoe();
            if (retired)
                shoe.Retire();
            var original = (shoe.Id, shoe.DateAdded, shoe.Status, shoe.DateRetired);
            var request = new UpdateShoeRequest
            {
                Brand = "Saucony", Model = "Ride", StartingMileage = 45, SuggestedReplacementMileage = 400,
                RunTypes = [RunType.TempoRun], NickName = "Fast", Notes = "Track"
            };

            var result = await _service.UpdateShoeAsync(shoe.Id, request, TestContext.Current.CancellationToken);

            Assert.Equal(original, (result.Id, result.DateAdded, result.Status, result.DateRetired));
            Assert.Equal(47, result.CurrentMileage, 8);
            Assert.Equal(("Saucony", "Ride", 45d), (shoe.Brand, shoe.Model, shoe.StartingMileage));
            Assert.Equal(400d, shoe.SuggestedReplacementMileage);
            Assert.Equal(request.RunTypes, shoe.RunTypes);
            Assert.Equal(request.Notes, result.Notes);
            Assert.Equal(request.NickName, result.Nickname);
            _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task UpdateShoeAsync_ArchivedShoe_RejectsBeforeMutationOrSave()
        {
            var shoe = ExistingShoe();
            shoe.Archive();
            var archived = shoe.DateArchived;
            var request = new UpdateShoeRequest
            {
                Brand = "Saucony", Model = "Ride", StartingMileage = 50, Notes = "Changed",
                SuggestedReplacementMileage = 400, RunTypes = [RunType.TempoRun]
            };

            await Assert.ThrowsAsync<ArchivedShoeException>(() => _service.UpdateShoeAsync(shoe.Id, request, TestContext.Current.CancellationToken));

            Assert.Equal(("Brooks", "Ghost", 10d), (shoe.Brand, shoe.Model, shoe.StartingMileage));
            Assert.Equal(archived, shoe.DateArchived);
            Assert.Null(shoe.Notes);
            Assert.Null(shoe.SuggestedReplacementMileage);
            Assert.Empty(shoe.RunTypes);
            VerifyNoWrites();
        }

        [Theory]
        [InlineData(" ", "Ride", 10, 300)]
        [InlineData("Saucony", "", 10, 300)]
        [InlineData("Saucony", "Ride", -1, 300)]
        [InlineData("Saucony", "Ride", 10, 0)]
        public async Task UpdateShoeAsync_InvalidValues_PropagatesValidationWithoutSaving(
            string brand, string model, double starting, double threshold)
        {
            var shoe = ExistingShoe();
            var request = new UpdateShoeRequest
            {
                Brand = brand, Model = model, StartingMileage = starting, SuggestedReplacementMileage = threshold
            };

            await Assert.ThrowsAsync<DomainValidationException>(() => _service.UpdateShoeAsync(shoe.Id, request, TestContext.Current.CancellationToken));

            VerifyNoWrites();
        }

        [Fact]
        public async Task ArchiveShoeAsync_ActiveShoe_ArchivesAndSavesOnce()
        {
            var shoe = ExistingShoe();

            await _service.ArchiveShoeAsync(shoe.Id, TestContext.Current.CancellationToken);

            Assert.True(shoe.IsArchived);
            _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RestoreShoeAsync_ArchivedShoe_RestoresAndSavesOnce()
        {
            var shoe = ExistingShoe();
            shoe.Archive();

            await _service.RestoreShoeAsync(shoe.Id, TestContext.Current.CancellationToken);

            Assert.False(shoe.IsArchived);
            _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RetireShoeAsync_ActiveShoe_RetiresAndSavesOnce()
        {
            var shoe = ExistingShoe();

            await _service.RetireShoeAsync(shoe.Id, TestContext.Current.CancellationToken);

            Assert.Equal(ShoeStatus.Retired, shoe.Status);
            Assert.NotNull(shoe.DateRetired);
            _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ReactivateShoeAsync_RetiredShoe_ReactivatesAndSavesOnce()
        {
            var shoe = ExistingShoe();
            shoe.Retire();

            await _service.ReactivateShoeAsync(shoe.Id, TestContext.Current.CancellationToken);

            Assert.Equal(ShoeStatus.Active, shoe.Status);
            Assert.Null(shoe.DateRetired);
            _repository.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task RetireAndReactivate_ArchivedShoe_PropagateConflictWithoutSaving()
        {
            var shoe = ExistingShoe();
            shoe.Archive();

            await Assert.ThrowsAsync<ArchivedShoeException>(() => _service.RetireShoeAsync(shoe.Id, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArchivedShoeException>(() => _service.ReactivateShoeAsync(shoe.Id, TestContext.Current.CancellationToken));

            VerifyNoWrites();
        }

        [Fact]
        public async Task OperationsById_MissingShoe_ThrowWithoutWriting()
        {
            const int id = 91;
            _repository.Setup(r => r.GetByIdAsync(id, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync((Shoe?)null);
            var request = new UpdateShoeRequest { Brand = "Brooks", Model = "Ghost" };

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.GetShoeByIdAsync(id, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.UpdateShoeAsync(id, request, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ArchiveShoeAsync(id, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.RestoreShoeAsync(id, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.RetireShoeAsync(id, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ReactivateShoeAsync(id, TestContext.Current.CancellationToken));

            VerifyNoWrites();
        }
    }
}
