using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Data;
using TicketTracker.Api.Domain;

namespace TicketTracker.Api.Services;

internal sealed class UserProvisioning(TicketTrackerDbContext db, IPasswordHasher<User> hasher)
{
    public async Task<bool> CreateAsync(string? email, string? password, string? displayName, CancellationToken ct)
    {
        email = email?.Trim();
        displayName = displayName?.Trim();

        if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email))
            throw new InvalidOperationException("DemoUser:Email must be a valid email address (up to 254 characters).");
        if (password is null || password.Length is < 14 or > 128 || !password.Any(char.IsUpper)
            || !password.Any(char.IsLower) || !password.Any(char.IsDigit)
            || !password.Any(c => char.IsPunctuation(c) || char.IsSymbol(c)))
            throw new InvalidOperationException("DemoUser:Password requires 14–128 characters with upper and lower case, a number, and a symbol.");
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 100)
            throw new InvalidOperationException("DemoUser:DisplayName must be 1–100 characters.");

        var normalized = User.NormalizeEmail(email);
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalized, ct)) return false;

        var user = new User { Email = email, NormalizedEmail = normalized, DisplayName = displayName };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // A concurrent provisioning command can win the unique-email race.
            db.Entry(user).State = EntityState.Detached;
            if (await db.Users.AnyAsync(row => row.NormalizedEmail == normalized, ct)) return false;
            throw;
        }
    }
}
