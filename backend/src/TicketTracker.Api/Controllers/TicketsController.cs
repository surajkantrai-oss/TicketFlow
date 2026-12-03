using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Domain;
using TicketTracker.Api.Services;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[ProducesResponseType<ProblemDetails>(500)]
public sealed class TicketsController(TicketService tickets) : ControllerBase
{
    /// <summary>Creates an open ticket and returns its resource URL.</summary>
    [HttpPost]
    [Authorize]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<TicketResponse>(201)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    public async Task<ActionResult<TicketResponse>> Create(CreateTicketRequest request, CancellationToken ct)
    {
        var ticket = await tickets.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }

    /// <summary>Lists tickets newest first with optional status and literal title filters.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<TicketResponse>>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    public async Task<ActionResult<PagedResponse<TicketResponse>>> List(
        [FromQuery] string? status,
        [FromQuery, StringLength(120)] string? search,
        CancellationToken ct,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery(Name = "page_size"), Range(1, 100)] int pageSize = 20)
    {
        if (!TryParseStatus(status, out var filter))
        {
            ModelState.AddModelError("status", "Use open, in_progress or closed.");
            return ValidationProblem(ModelState);
        }
        return await tickets.ListAsync(filter, search, page, pageSize, ct);
    }

    /// <summary>Returns one ticket by UUID.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<TicketResponse>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<ActionResult<TicketResponse>> Get(Guid id, CancellationToken ct)
    {
        var ticket = await tickets.GetAsync(id, ct);
        return ticket is null ? TicketNotFound() : Ok(ticket);
    }

    /// <summary>Replaces the editable fields of an existing ticket.</summary>
    [HttpPut("{id}")]
    [Authorize]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<TicketResponse>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<ActionResult<TicketResponse>> Update(Guid id, UpdateTicketRequest request, CancellationToken ct)
    {
        var ticket = await tickets.UpdateAsync(id, request, ct);
        return ticket is null ? TicketNotFound() : Ok(ticket);
    }

    /// <summary>Permanently deletes a ticket.</summary>
    [HttpDelete("{id}")]
    [Authorize]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType(204)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(404)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await tickets.DeleteAsync(id, ct) ? NoContent() : TicketNotFound();

    /// <summary>Returns overall, status and priority counts across all tickets.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<TicketSummaryResponse>(200)]
    public Task<TicketSummaryResponse> Summary(CancellationToken ct) => tickets.SummaryAsync(ct);

    private ObjectResult TicketNotFound() => Problem(statusCode: 404, detail: "The ticket does not exist.");

    internal static bool TryParseStatus(string? value, out TicketStatus? status)
    {
        status = value switch
        {
            "open" => TicketStatus.Open,
            "in_progress" => TicketStatus.InProgress,
            "closed" => TicketStatus.Closed,
            _ => null
        };
        return value is null || status.HasValue;
    }
}
