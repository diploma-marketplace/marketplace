using FluentAssertions;
using FutureShopBackend.Application.DTO.Users;
using FutureShopBackend.Application.Exceptions;
using FutureShopBackend.Application.Interfaces;
using FutureShopBackend.Domain.Entities;
using FutureShopBackend.Domain.Enums;
using FutureShopBackend.Infrastructure.Services;
using FutureShopBackend.Tests.TestHelpers;
using Microsoft.AspNetCore.Identity;
using Moq;

namespace FutureShopBackend.Tests.Users;

/// <summary>
/// Unit tests for FOP RNOKPP (10-digit) verification submission.
/// </summary>
public class SellerVerificationTests
{
    private static UserManager<ApplicationUser> CreateMockUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new UserManager<ApplicationUser>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
    }

    private static Mock<ICurrentUserService> CreateCurrentUserMock(int userId)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(c => c.IsAuthenticated).Returns(true);
        mock.Setup(c => c.UserId).Returns(userId);
        mock.Setup(c => c.IsAdmin).Returns(false);
        return mock;
    }

    [Fact]
    public async Task SubmitVerificationAsync_ForFopWithValid10DigitRnokpp_SetsPendingAndSavesDetails()
    {
        // Arrange
        using var db = TestDbContextFactory.Create(nameof(SubmitVerificationAsync_ForFopWithValid10DigitRnokpp_SetsPendingAndSavesDetails));
        await TestDbContextFactory.SeedTestDataAsync(db);

        var currentUser = CreateCurrentUserMock(10);
        var service = new UserService(db, CreateMockUserManager(), currentUser.Object);

        var request = new SubmitSellerVerificationRequest
        {
            IsSoleProprietor = true,
            LegalEntityName = "ФОП Іваненко Іван Іванович",
            TaxIdentificationCode = "1234567890",
            LegalAddress = "м. Київ, вул. Хрещатик, 1",
            BankIban = "UA213223130000026007233566001"
        };

        // Act
        var response = await service.SubmitVerificationAsync(request);

        // Assert
        response.UserId.Should().Be(10);
        response.TaxIdentificationCode.Should().Be("1234567890");
        response.LegalEntityName.Should().Be("ФОП Іваненко Іван Іванович");
        response.Status.Should().Be(VerificationStatus.Pending);

        var user = await db.Users.FindAsync(10);
        user.Should().NotBeNull();
        user!.SellerType.Should().Be(SellerType.FOP);
        user.TaxIdentificationCode.Should().Be("1234567890");
        user.VerificationStatus.Should().Be(VerificationStatus.Pending);
        user.VerificationSubmittedAt.Should().NotBeNull();
    }

    [Theory]
    [InlineData("12345678")]
    [InlineData("123456789")]
    [InlineData("12345678901")]
    [InlineData("123456789012")]
    [InlineData("12345abcde")]
    public async Task SubmitVerificationAsync_ForFopWithInvalidRnokpp_ThrowsBadRequest(string invalidCode)
    {
        // Arrange
        using var db = TestDbContextFactory.Create($"{nameof(SubmitVerificationAsync_ForFopWithInvalidRnokpp_ThrowsBadRequest)}_{invalidCode}");
        await TestDbContextFactory.SeedTestDataAsync(db);

        var currentUser = CreateCurrentUserMock(10);
        var service = new UserService(db, CreateMockUserManager(), currentUser.Object);

        var request = new SubmitSellerVerificationRequest
        {
            IsSoleProprietor = true,
            TaxIdentificationCode = invalidCode
        };

        // Act
        var act = () => service.SubmitVerificationAsync(request);

        // Assert
        var ex = await act.Should().ThrowAsync<BadRequestException>();
        ex.Which.ErrorCode.Should().Be("INVALID_TAX_CODE");
    }
}
