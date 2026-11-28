using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Auth.Services;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Users.DTOs;
using ShopManagement.Api.Features.Shared.Data;

namespace ShopManagement.Api.Features.Users.Services;

public class UserService(AppDbContext db, PasswordHasher passwordHasher, ICurrentUser currentUser)
{
    public async Task<IReadOnlyList<UserListItem>> ListAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().OrderBy(u => u.FullName)
            .Select(u => new UserListItem(u.Id, u.Username, u.FullName, u.Email, u.Mobile, u.Role.Name,
                u.IsActive, u.LastLoginAt, u.LockoutEnd > DateTime.UtcNow))
            .ToListAsync(ct);

    public async Task<UserListItem> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        var role = await FindRoleAsync(request.Role, ct);
        PasswordPolicy.Validate(request.Password, request.Username);

        var user = new User
        {
            Username = request.Username.Trim(),
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            Mobile = request.Mobile?.Trim(),
            RoleId = role.Id,
            PasswordHash = passwordHasher.Hash(request.Password),
            MustChangePassword = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return (await ListAsync(ct)).First(u => u.Id == user.Id);
    }

    public async Task<UserListItem> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct) ?? throw new NotFoundException(nameof(User), id);
        var role = await FindRoleAsync(request.Role, ct);

        if (id == currentUser.Id && (!request.IsActive || role.Name != Role.Admin))
            throw new BusinessRuleException("You cannot deactivate yourself or remove your own Admin role.");

        user.FullName = request.FullName.Trim();
        user.Email = request.Email.Trim();
        user.Mobile = request.Mobile?.Trim();
        user.RoleId = role.Id;
        user.IsActive = request.IsActive;
        if (!user.IsActive) await RevokeSessionsAsync(id, ct);
        await db.SaveChangesAsync(ct);
        return (await ListAsync(ct)).First(u => u.Id == id);
    }

    public async Task ResetPasswordAsync(int id, string newPassword, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct) ?? throw new NotFoundException(nameof(User), id);
        PasswordPolicy.Validate(newPassword, user.Username);
        user.PasswordHash = passwordHasher.Hash(newPassword);
        user.MustChangePassword = true;
        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        await RevokeSessionsAsync(id, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task RevokeSessionsAsync(int userId, CancellationToken ct) =>
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow), ct);

    private async Task<Role> FindRoleAsync(string name, CancellationToken ct)
    {
        // The UI calls the Cashier role "Seller"
        var roleName = name.Equals("Seller", StringComparison.OrdinalIgnoreCase) ? Role.Cashier : name;
        return await db.Roles.FirstOrDefaultAsync(r => r.Name == roleName, ct)
               ?? throw new BusinessRuleException($"Unknown role '{name}'.");
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var user = await db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException(nameof(User), id);
        if (id == currentUser.Id) throw new BusinessRuleException("You can't delete your own account.");
        if (user.Role.Name == Role.Admin && await db.Users.CountAsync(u => u.Role.Name == Role.Admin && u.IsActive, ct) <= 1)
            throw new BusinessRuleException("This is the only admin account, so it can't be deleted.");
        if (await db.Sales.AnyAsync(s => s.SellerId == id, ct) || await db.CashSessions.AnyAsync(c => c.UserId == id, ct))
            throw new BusinessRuleException($"{user.FullName} has sales or cash drawer history. Deactivate the account instead so the history keeps their name.", "in_use");
        db.Notifications.RemoveRange(db.Notifications.Where(n => n.UserId == id));
        db.Users.Remove(user);
        await SafeDelete.SaveAsync(db, $"{user.FullName} has history in the system. Deactivate the account instead.", ct);
    }
}
