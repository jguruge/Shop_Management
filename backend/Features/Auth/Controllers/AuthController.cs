using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopManagement.Api.Features.Auth.DTOs;
using ShopManagement.Api.Features.Auth.Services;
using ShopManagement.Api.Features.Shared.CurrentUser;

namespace ShopManagement.Api.Features.Auth.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService authService, ICurrentUser currentUser) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<LoginResponse> Login(LoginRequest request, CancellationToken ct) =>
        await authService.LoginAsync(request, ct);

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<LoginResponse> Refresh(RefreshRequest request, CancellationToken ct) =>
        await authService.RefreshAsync(request.RefreshToken, ct);

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken ct)
    {
        await authService.LogoutAsync(request.RefreshToken, ct);
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<UserDto> Me(CancellationToken ct) =>
        await authService.GetCurrentUserAsync(currentUser.RequireId(), ct);

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await authService.ChangePasswordAsync(currentUser.RequireId(), request, ct);
        return NoContent();
    }

    [HttpPost("approval-pin")]
    public async Task<IActionResult> SetApprovalPin(SetPinRequest request, CancellationToken ct)
    {
        await authService.SetApprovalPinAsync(currentUser.RequireId(), request, ct);
        return NoContent();
    }

    [HttpPost("/api/approvals/verify-pin")]
    [EnableRateLimiting("login")]
    public async Task<ApprovalResponse> VerifyPin(VerifyPinRequest request, CancellationToken ct) =>
        await authService.VerifyApprovalPinAsync(request.Pin, ct);
}
