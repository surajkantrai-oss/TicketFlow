using System.ComponentModel.DataAnnotations;
using TicketTracker.Api.Domain;

namespace TicketTracker.Api.Contracts;

public sealed record LoginRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(128)] string Password);

public sealed record CurrentUser(Guid Id, string Email, string DisplayName)
{
    internal static CurrentUser From(User user) => new(user.Id, user.Email, user.DisplayName);
}

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, CurrentUser User);
