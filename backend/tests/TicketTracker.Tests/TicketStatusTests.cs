using TicketTracker.Api.Controllers;
using TicketTracker.Api.Domain;

namespace TicketTracker.Tests;

public sealed class TicketStatusTests
{
    [Theory]
    [InlineData(null, true, null)]
    [InlineData("open", true, TicketStatus.Open)]
    [InlineData("in_progress", true, TicketStatus.InProgress)]
    [InlineData("closed", true, TicketStatus.Closed)]
    [InlineData("0", false, null)]
    [InlineData("InProgress", false, null)]
    public void ParsesDocumentedStatusValues(string? input, bool valid, TicketStatus? expected)
    {
        Assert.Equal(valid, TicketsController.TryParseStatus(input, out var status));
        Assert.Equal(expected, status);
    }
}
