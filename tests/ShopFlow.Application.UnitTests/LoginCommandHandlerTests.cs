using Microsoft.Extensions.Time.Testing;
using Moq;
using ShopFlow.Application.Abstractions.Persistence;
using ShopFlow.Application.Abstractions.Services;
using ShopFlow.Application.Features.Auth;
using ShopFlow.Domain.Common;
using ShopFlow.Domain.Users;
using ShopFlow.Domain.ValueObjects;

namespace ShopFlow.Application.UnitTests;

/// <summary>
/// Concept: <b>security behaviour as a test</b>. <i>User enumeration</i> = an attacker tries many email addresses and learns
/// which ones have accounts because the API answers differently ("no such user" vs "wrong password").
/// The fix is to return the IDENTICAL error for both cases; these tests lock that behaviour in (Handbook §13.5).
/// </summary>
public class LoginCommandHandlerTests
{
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IJwtTokenService> _jwt = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly FakeTimeProvider _time = new(TestData.Now);

    private readonly LoginCommandHandler _handler;

    public LoginCommandHandlerTests()
    {
        _handler = new LoginCommandHandler(_users.Object, _hasher.Object, _jwt.Object, _unitOfWork.Object, _time);
    }

    [Fact]
    public async Task HandleAsync_WrongPasswordAndUnknownEmail_ReturnTheSameError()
    {
        // Arrange – one existing user whose password check fails, and one email nobody has registered.
        var existing = TestData.Customer("known@shopflow.local");
        _users.Setup(r => r.GetByEmailAsync(existing.Email, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        _hasher.Setup(h => h.Verify(existing.PasswordHash, "wrong-password")).Returns(false);
        // GetByEmailAsync for any other email returns null (mock default).

        // Act
        var wrongPassword = await _handler.HandleAsync(new LoginCommand("known@shopflow.local", "wrong-password"), CancellationToken.None);
        var unknownEmail = await _handler.HandleAsync(new LoginCommand("nobody@shopflow.local", "whatever"), CancellationToken.None);
        var malformedEmail = await _handler.HandleAsync(new LoginCommand("not-an-email", "whatever"), CancellationToken.None);

        // Assert – an attacker cannot tell the three cases apart. Error is a record, so Assert.Equal compares code, message AND type.
        Assert.True(wrongPassword.IsFailure);
        Assert.Equal(ErrorType.Unauthorized, wrongPassword.Error.Type);
        Assert.Equal(wrongPassword.Error, unknownEmail.Error);
        Assert.Equal(wrongPassword.Error, malformedEmail.Error);
    }

    [Fact]
    public async Task HandleAsync_WrongPassword_IssuesNoTokensAndSavesNothing()
    {
        // Arrange
        var existing = TestData.Customer();
        _users.Setup(r => r.GetByEmailAsync(existing.Email, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        _hasher.Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(false);

        // Act
        await _handler.HandleAsync(new LoginCommand(existing.Email.Value, "wrong"), CancellationToken.None);

        // Assert
        _jwt.Verify(j => j.CreateAccessToken(It.IsAny<User>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_CorrectPassword_ReturnsTokensAndStoresRefreshToken()
    {
        // Arrange
        var user = TestData.Customer();
        _users.Setup(r => r.GetByEmailAsync(user.Email, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _hasher.Setup(h => h.Verify(user.PasswordHash, "Correct@123")).Returns(true);
        _jwt.Setup(j => j.CreateAccessToken(user)).Returns(new AccessToken("jwt-token", TestData.Now.AddMinutes(15)));
        _jwt.Setup(j => j.GenerateRefreshToken()).Returns("refresh-token-1");
        _jwt.SetupGet(j => j.RefreshTokenLifetime).Returns(TimeSpan.FromDays(7));

        // Act
        var result = await _handler.HandleAsync(new LoginCommand("CUSTOMER@shopflow.local", "Correct@123"), CancellationToken.None);

        // Assert – the email is normalised by Email.Create, so upper-case input still finds the user.
        Assert.True(result.IsSuccess);
        Assert.Equal("jwt-token", result.Value.AccessToken);
        Assert.Equal("refresh-token-1", result.Value.RefreshToken);
        Assert.Equal(user.Email.Value, result.Value.User.Email);

        // The refresh token expires exactly 7 days after the FAKE "now" – only possible because time is injected.
        _users.Verify(r => r.AddRefreshToken(It.Is<RefreshToken>(t =>
            t.Token == "refresh-token-1" && t.UserId == user.Id && t.ExpiresAtUtc == TestData.Now.AddDays(7))), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
