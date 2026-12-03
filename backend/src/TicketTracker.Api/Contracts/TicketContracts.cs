using System.ComponentModel.DataAnnotations;
using TicketTracker.Api.Domain;

namespace TicketTracker.Api.Contracts;

public sealed record CreateTicketRequest(
    [Required, StringLength(120)] string Title,
    string? Description,
    TicketPriority Priority = TicketPriority.Medium);

public sealed record UpdateTicketRequest(
    [Required, StringLength(120)] string Title,
    string? Description,
    [Required] TicketStatus? Status,
    [Required] TicketPriority? Priority);

public sealed record TicketResponse(
    Guid Id, string Title, string? Description, TicketStatus Status,
    TicketPriority Priority, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages);

public sealed record TicketSummaryResponse(
    StatusCounts ByStatus,
    PriorityCounts ByPriority,
    int Total);

public sealed record StatusCounts(int Open, int InProgress, int Closed);
public sealed record PriorityCounts(int Low, int Medium, int High);
