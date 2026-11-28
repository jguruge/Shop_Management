using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Auth.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;

namespace ShopManagement.Api.Features.Auth.Services;

public class AuthService(
    AppDbContext db,
    PasswordHasher passwordHasher,
    JwtTokenGenerator tokenGenerator,
    ILogger<AuthService> logger)
{
    private const string InvalidCredentials = "Invalid username or password.";
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var value = request.UsernameOrEmail.Trim().ToLower();
        var user = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Username.ToLower() == value || u.Email.ToLower() == value, ct);

        if (user is null || !user.IsActive)
        {
            logger.LogWarning("Failed login for unknown or inactive user {User}", value);
            throw new UnauthorizedException(InvalidCredentials);
        }

        if (user.LockoutEnd > DateTime.UtcNow)
            throw new UnauthorizedException("Account locked after too many failed attempts. Try again in a few minutes.");

        if (!passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEnd = DateTime.UtcNow.Add(LockoutDuration);
                user.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Failed login for {User}", user.Username);
            throw new UnauthorizedException(InvalidCredentials);
        }

        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTime.UtcNow;
        return await IssueTokensAsync(user, ct);
    }

    public async Task<LoginResponse> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        var hash = Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (stored is null || stored.RevokedAt is not null || stored.ExpiresAt < DateTime.UtcNow || !stored.User.IsActive)
            throw new UnauthorizedException("Session expired. Please log in again.");

        // Rotate: the used token is revoked and a new one issued
        stored.RevokedAt = DateTime.UtcNow;
        return await IssueTokensAsync(stored.User, ct);
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        var hash = Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<UserDto> GetCurrentUserAsync(int userId, CancellationToken ct = default) =>
        ToDto(await LoadUserAsync(userId, ct));

    public async Task ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        var user = await LoadUserAsync(userId, ct);
        if (!passwordHasher.Verify(user.PasswordHash, request.CurrentPassword))
            throw new BusinessRuleException("Current password is incorrect.");
        if (request.CurrentPassword == request.NewPassword)
            throw new BusinessRuleException("New password must be different from the current one.");

        PasswordPolicy.Validate(request.NewPassword, user.Username);
        user.PasswordHash = passwordHasher.Hash(request.NewPassword);
        user.MustChangePassword = false;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetApprovalPinAsync(int userId, SetPinRequest request, CancellationToken ct = default)
    {
        var user = await LoadUserAsync(userId, ct);
        if (user.Role.Name is not (Role.Admin or Role.Manager))
            throw new ForbiddenException("Only managers and admins can have an approval PIN.");
        if (!passwordHasher.Verify(user.PasswordHash, request.Password))
            throw new BusinessRuleException("Password is incorrect.");

        user.ApprovalPinHash = passwordHasher.Hash(request.Pin);
        await db.SaveChangesAsync(ct);
    }

    // FR-SEC-14: a Manager/Admin PIN approves below-minimum prices and credit overrides
    public async Task<ApprovalResponse> VerifyApprovalPinAsync(string pin, CancellationToken ct = default)
    {
        var approvers = await db.Users.Include(u => u.Role)
            .Where(u => u.IsActive && u.ApprovalPinHash != null && (u.Role.Name == Role.Admin || u.Role.Name == Role.Manager))
            .ToListAsync(ct);

        var approver = approvers.FirstOrDefault(u => passwordHasher.Verify(u.ApprovalPinHash!, pin))
                       ?? throw new BusinessRuleException("Approval PIN is not valid.", "invalid_pin");
        return new ApprovalResponse(approver.Id, approver.FullName);
    }

    private async Task<LoginResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Hash(refreshToken),
            ExpiresAt = DateTime.UtcNow.Add(RefreshTokenLifetime)
        });
        await db.SaveChangesAsync(ct);

        var (token, expiresAt) = tokenGenerator.Generate(user);
        return new LoginResponse(token, expiresAt, refreshToken, ToDto(user));
    }

    private async Task<User> LoadUserAsync(int userId, CancellationToken ct) =>
        await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId, ct)
        ?? throw new NotFoundException(nameof(User), userId);

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static UserDto ToDto(User u) =>
        new(u.Id, u.Username, u.Email, u.FullName, u.Role.Name, u.MustChangePassword, u.ApprovalPinHash != null);
}
