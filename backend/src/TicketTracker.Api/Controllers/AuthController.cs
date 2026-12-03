using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TicketTracker.Api.Contracts;
using TicketTracker.Api.Services;

namespace TicketTracker.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting(TicketAuthentication.LoginPolicy)]
    [RequestSizeLimit(4096)]
    [ProducesResponseType<LoginResponse>(200)]
    [ProducesResponseType<ValidationProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(429)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, [FromServices] LoginService login, CancellationToken ct)
    {
        var response = await login.SignInAsync(request, ct);
        if (response is null) return Problem(statusCode: 401, title: "Invalid email or password.");
        return response;
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<CurrentUser>(200)]
    [ProducesResponseType<ProblemDetails>(401)]
    public ActionResult<CurrentUser> Me() => (CurrentUser)HttpContext.Items[typeof(CurrentUser)]!;
}
