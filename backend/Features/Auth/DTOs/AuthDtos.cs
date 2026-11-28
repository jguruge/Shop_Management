using System.ComponentModel.DataAnnotations;

namespace ShopManagement.Api.Features.Auth.DTOs;

public record LoginRequest([Required] string UsernameOrEmail, [Required] string Password);

public record RefreshRequest([Required] string RefreshToken);

public record ChangePasswordRequest([Required] string CurrentPassword, [Required] string NewPassword);

public record SetPinRequest([Required] string Password, [Required, RegularExpression(@"^\d{4,6}$")] string Pin);

public record VerifyPinRequest([Required] string Pin);

public record UserDto(int Id, string Username, string Email, string FullName, string Role, bool MustChangePassword, bool HasApprovalPin);

public record LoginResponse(string AccessToken, DateTime ExpiresAt, string RefreshToken, UserDto User);

public record ApprovalResponse(int ApproverId, string ApproverName);
