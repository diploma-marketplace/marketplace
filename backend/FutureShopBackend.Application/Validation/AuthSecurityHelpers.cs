using System.Security.Cryptography;
using System.Text;

namespace FutureShopBackend.Application.Validation;

/// <summary>
/// Cryptographic helpers for single-use authentication tokens (CSPRNG generation, SHA-256 hashing,
/// constant-time verification) and password complexity validation.
/// </summary>
public static class AuthSecurityHelpers
{
    public const int TokenByteLength = 32;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;
    public const int MinUniquePasswordChars = 4;

    /// <summary>
    /// Generates a cryptographically strong URL-safe Base64 token (256 bits of entropy).
    /// </summary>
    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenByteLength);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    /// <summary>
    /// Computes the uppercase hexadecimal SHA-256 hash of a raw token for safe database persistence.
    /// </summary>
    public static string HashToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(hashBytes);
    }

    /// <summary>
    /// Compares a raw token against a stored SHA-256 hexadecimal hash in constant time.
    /// </summary>
    public static bool VerifyTokenHash(string rawToken, string storedHashHex)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || string.IsNullOrWhiteSpace(storedHashHex))
        {
            return false;
        }

        try
        {
            var computedBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
            var storedBytes = Convert.FromHexString(storedHashHex.Trim());
            return computedBytes.Length == storedBytes.Length
                && CryptographicOperations.FixedTimeEquals(computedBytes, storedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// Validates password strength against platform security policy
    /// (8-128 chars, uppercase, lowercase, digit, special character, >=4 unique characters).
    /// </summary>
    public static IReadOnlyList<string> ValidatePasswordComplexity(string? password)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Password is required.");
            return errors;
        }

        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
        {
            errors.Add($"Password must be between {MinPasswordLength} and {MaxPasswordLength} characters long.");
        }

        if (!password.Any(char.IsUpper))
        {
            errors.Add("Password must contain at least one uppercase letter.");
        }

        if (!password.Any(char.IsLower))
        {
            errors.Add("Password must contain at least one lowercase letter.");
        }

        if (!password.Any(char.IsDigit))
        {
            errors.Add("Password must contain at least one digit.");
        }

        if (password.All(char.IsLetterOrDigit))
        {
            errors.Add("Password must contain at least one non-alphanumeric special character.");
        }

        if (password.Distinct().Count() < MinUniquePasswordChars)
        {
            errors.Add($"Password must contain at least {MinUniquePasswordChars} distinct characters.");
        }

        return errors;
    }
}
