using System.IdentityModel.Tokens.Jwt;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Shared.CurrentUser;

public interface ICurrentUser
{
    int? Id { get; }
    string? Username { get; }
    string? Role { get; }
    bool IsAdmin { get; }
    bool IsManagerOrAdmin { get; }
    // Sellers never see cost price, margin or profit (FR-SEC-03)
    bool CanSeeCost { get; }
    int RequireId();
}

public class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public int? Id => int.TryParse(Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;
    public string? Username => Principal?.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value;
    public string? Role => Principal?.FindFirst("role")?.Value;
    public bool IsAdmin => Role == Domain.Role.Admin;
    public bool IsManagerOrAdmin => Role is Domain.Role.Admin or Domain.Role.Manager;
    public bool CanSeeCost => IsManagerOrAdmin;

    public int RequireId() => Id ?? throw new Exceptions.UnauthorizedException("Not signed in.");
}
