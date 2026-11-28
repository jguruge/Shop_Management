using System.ComponentModel.DataAnnotations;

namespace ShopManagement.Api.Features.Users.DTOs;

public record UserListItem(int Id, string Username, string FullName, string Email, string? Mobile, string Role,
    bool IsActive, DateTime? LastLoginAt, bool IsLocked);

public record CreateUserRequest(
    [Required, StringLength(50, MinimumLength = 3)] string Username,
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress] string Email,
    string? Mobile,
    [Required] string Role,
    [Required] string Password);

public record UpdateUserRequest(
    [Required, StringLength(150)] string FullName,
    [Required, EmailAddress] string Email,
    string? Mobile,
    [Required] string Role,
    bool IsActive);

public record ResetPasswordRequest([Required] string NewPassword);
