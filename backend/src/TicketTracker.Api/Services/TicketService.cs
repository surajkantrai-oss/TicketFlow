using Microsoft.EntityFrameworkCore;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Data;
using TicketTracker.Api.Domain;

namespace TicketTracker.Api.Services;

public sealed class TicketService(TicketTrackerDbContext db)
{
    public async Task<TicketResponse> CreateAsync(CreateTicketRequest request, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var ticket = new Ticket
        {
            Title = request.Title.Trim(), Description = request.Description,
            Priority = request.Priority, CreatedAt = now, UpdatedAt = now
        };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        return ToResponse(ticket);
    }

    public async Task<TicketResponse?> GetAsync(Guid id, CancellationToken ct)
    {
        var ticket = await db.Tickets.AsNoTracking().SingleOrDefaultAsync(ticket => ticket.Id == id, ct);
        return ticket is null ? null : ToResponse(ticket);
    }

    public async Task<PagedResponse<TicketResponse>> ListAsync(
        TicketStatus? status, string? search, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Tickets.AsNoTracking();
        if (status is { } value)
            query = query.Where(ticket => ticket.Status == value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(ticket => ticket.Title.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var offset = (long)(page - 1) * pageSize;
        var tickets = offset >= total ? [] : await query
            .OrderByDescending(ticket => ticket.CreatedAt).ThenByDescending(ticket => ticket.Id)
            .Skip((int)offset).Take(pageSize).ToListAsync(ct);
        return new(tickets.Select(ToResponse).ToArray(), page, pageSize, total,
            (int)((total + (long)pageSize - 1) / pageSize));
    }

    public async Task<TicketResponse?> UpdateAsync(
        Guid id, UpdateTicketRequest request, CancellationToken ct)
    {
        var ticket = await db.Tickets.SingleOrDefaultAsync(ticket => ticket.Id == id, ct);
        if (ticket is null)
            return null;

        ticket.Title = request.Title.Trim();
        ticket.Description = request.Description;
        ticket.Status = request.Status!.Value;
        ticket.Priority = request.Priority!.Value;
        if (!db.ChangeTracker.HasChanges())
            return ToResponse(ticket);

        ticket.UpdatedAt = DateTimeOffset.UtcNow;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The row was deleted after it was read.
            return null;
        }
        return ToResponse(ticket);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct) =>
        await db.Tickets.Where(ticket => ticket.Id == id).ExecuteDeleteAsync(ct) > 0;

    public async Task<TicketSummaryResponse> SummaryAsync(CancellationToken ct)
    {
        // SQL reduces the input to at most nine groups in one statement.
        var groups = await db.Tickets.GroupBy(ticket => new { ticket.Status, ticket.Priority })
            .Select(group => new { group.Key.Status, group.Key.Priority, Count = group.Count() })
            .ToListAsync(ct);

        int ByStatus(TicketStatus status) => groups.Where(group => group.Status == status).Sum(group => group.Count);
        int ByPriority(TicketPriority priority) => groups.Where(group => group.Priority == priority).Sum(group => group.Count);

        return new(
            new(ByStatus(TicketStatus.Open), ByStatus(TicketStatus.InProgress), ByStatus(TicketStatus.Closed)),
            new(ByPriority(TicketPriority.Low), ByPriority(TicketPriority.Medium), ByPriority(TicketPriority.High)),
            groups.Sum(group => group.Count));
    }

    private static TicketResponse ToResponse(Ticket ticket) => new(
        ticket.Id, ticket.Title, ticket.Description, ticket.Status, ticket.Priority,
        ticket.CreatedAt, ticket.UpdatedAt);
}
