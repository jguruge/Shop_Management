using ShopManagement.Api.Features.Shared.Exceptions;

namespace ShopManagement.Api.Features.Auth.Services;

// FR-SEC-20: min 8 characters, letters and numbers, not the username
public static class PasswordPolicy
{
    public static void Validate(string password, string username)
    {
        if (password.Length < 8)
            throw new BusinessRuleException("Password must be at least 8 characters.");
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new BusinessRuleException("Password must contain both letters and numbers.");
        if (string.Equals(password, username, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Password cannot be the same as the username.");
    }
}
