using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace HomeToSchool.Api;

/// <summary>Settings under "Auth" in configuration, for example the Auth__OfficePassword environment variable.</summary>
public sealed class AuthOptions
{
    public const int MinimumPasswordLength = 12;

    public string OfficeUsername { get; set; } = "office";

    /// <summary>The office account's password. Leave it unset and one is made up at start-up and shown once in the log.</summary>
    public string? OfficePassword { get; set; }
}

/// <summary>
/// The one account the office signs in with. Its password comes from configuration, or
/// is made up when the app starts if none was set. Either way only a salted hash is
/// kept, and only in memory. There is no table of users yet.
/// </summary>
public sealed class OfficeAccount
{
    private readonly PasswordHasher<OfficeAccount> _hasher = new();
    private readonly string _passwordHash;

    public OfficeAccount(IOptions<AuthOptions> options)
    {
        Username = options.Value.OfficeUsername;

        var password = options.Value.OfficePassword;
        if (string.IsNullOrEmpty(password))
        {
            password = GeneratedPassword = MakeUpPassword();
        }
        else if (password.Length < AuthOptions.MinimumPasswordLength)
        {
            throw new InvalidOperationException(
                $"The office password must be at least {AuthOptions.MinimumPasswordLength} characters. Set a longer Auth__OfficePassword, or leave it unset to have one made up.");
        }

        _passwordHash = _hasher.HashPassword(this, password);
    }

    public string Username { get; }

    /// <summary>The password made up at start-up, when none was configured. Null otherwise.</summary>
    public string? GeneratedPassword { get; }

    public bool Accepts(string? username, string? password)
    {
        // The password is checked even when the username is wrong, so how long the answer
        // takes does not give away whether the username was right.
        var passwordRight = _hasher.VerifyHashedPassword(this, _passwordHash, password ?? "") != PasswordVerificationResult.Failed;
        var usernameRight = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(username ?? ""), Encoding.UTF8.GetBytes(Username));

        return passwordRight && usernameRight;
    }

    /// <summary>Twenty characters from an alphabet with nothing that is easily misread, such as 0 and O.</summary>
    private static string MakeUpPassword() =>
        RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789", 20);
}

internal static class Roles
{
    public const string Office = "office";
}
