using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Seasbroker.Modules.Identity.Application.DTOs;
using Seasbroker.Modules.Identity.Application.Services;

namespace Seasbroker.Modules.Identity.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IPasswordResetService _passwordResetService;

    public AuthController(IAuthService authService, IPasswordResetService passwordResetService)
    {
        _authService = authService;
        _passwordResetService = passwordResetService;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new AuthErrorResponse
            {
                Message = "Email and password are required.",
                Status = StatusCodes.Status400BadRequest,
            });
        }

        try
        {
            var response = await _authService.LoginAsync(request.Email, request.Password, cancellationToken);
            return Ok(response);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new AuthErrorResponse
            {
                Message = ex.Message,
                Status = StatusCodes.Status401Unauthorized,
            });
        }
    }

    /// <summary>Self-registration for Client and Company accounts (companies start Pending until approved by an admin).</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        [FromServices] IRegistrationService registrationService,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await registrationService.RegisterAsync(request, cancellationToken));
        }
        catch (RegistrationException ex)
        {
            return BadRequest(new AuthErrorResponse { Message = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    /// <summary>Lets the signed-in account also charter ("Client") or also list vessels ("Company"). Refresh the token afterwards.</summary>
    [HttpPost("account-types")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AddAccountType(
        [FromBody] AddAccountTypeRequest request,
        [FromServices] IRegistrationService registrationService,
        CancellationToken cancellationToken)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(claim, out var userId)) return Unauthorized();

        try
        {
            await registrationService.AddAccountTypeAsync(userId, request, cancellationToken);
            return NoContent();
        }
        catch (RegistrationException ex)
        {
            return BadRequest(new AuthErrorResponse { Message = ex.Message, Status = StatusCodes.Status400BadRequest });
        }
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(
        [FromBody] RefreshRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return BadRequest(new AuthErrorResponse
            {
                Message = "Refresh token is required.",
                Status = StatusCodes.Status400BadRequest,
            });
        }

        try
        {
            var response = await _authService.RefreshAsync(request.RefreshToken, cancellationToken);
            return Ok(response);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Unauthorized(new AuthErrorResponse
            {
                Message = ex.Message,
                Status = StatusCodes.Status401Unauthorized,
            });
        }
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Email))
        {
            return BadRequest(new AuthErrorResponse
            {
                Message = "Email is required.",
                Status = StatusCodes.Status400BadRequest,
            });
        }

        // The service never reveals whether the account exists, so the response is always the same.
        await _passwordResetService.SendResetLinkAsync(request.Email, cancellationToken);

        return Ok(new
        {
            message = "If an account exists for that email, a password reset link has been sent.",
        });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Token) ||
            string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return BadRequest(new AuthErrorResponse
            {
                Message = "Email, token and a new password are required.",
                Status = StatusCodes.Status400BadRequest,
            });
        }

        try
        {
            await _passwordResetService.ResetAsync(
                request.Email,
                request.Token,
                request.NewPassword,
                cancellationToken);

            return Ok(new { message = "Your password has been reset. You can now sign in." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new AuthErrorResponse
            {
                Message = ex.Message,
                Status = StatusCodes.Status400BadRequest,
            });
        }
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] LogoutRequest request,
        CancellationToken cancellationToken)
    {
        if (request is not null && !string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

            if (userIdClaim is not null && Guid.TryParse(userIdClaim, out var userId))
            {
                await _authService.LogoutAsync(userId, request.RefreshToken, cancellationToken);
            }
        }

        return NoContent();
    }
}
