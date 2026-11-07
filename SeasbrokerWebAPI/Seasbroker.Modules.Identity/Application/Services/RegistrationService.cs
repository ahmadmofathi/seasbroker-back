using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Identity.Application.Constants;
using Seasbroker.Modules.Identity.Application.DTOs;

namespace Seasbroker.Modules.Identity.Application.Services;

public class RegisterRequest
{
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>"Client" or "Company".</summary>
    [JsonPropertyName("accountType")]
    public string AccountType { get; set; } = string.Empty;

    /// <summary>Required for Company accounts.</summary>
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("country")]
    public string? Country { get; set; }
}

public class RegistrationException : Exception
{
    public RegistrationException(string message) : base(message) { }
}

public interface IRegistrationService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
}

public class RegistrationService : IRegistrationService
{
    private readonly UserManager<User> _userManager;
    private readonly RoleManager<Role> _roleManager;
    private readonly SeasbrokerDbContext _dbContext;
    private readonly IAuthService _authService;

    public RegistrationService(
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        SeasbrokerDbContext dbContext,
        IAuthService authService)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _authService = authService;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        var name = request.DisplayName?.Trim() ?? string.Empty;
        var isCompany = string.Equals(request.AccountType, SeasbrokerIdentityConstants.CompanyRole, StringComparison.OrdinalIgnoreCase);
        var isClient = string.Equals(request.AccountType, SeasbrokerIdentityConstants.ClientRole, StringComparison.OrdinalIgnoreCase);

        if (!isCompany && !isClient)
            throw new RegistrationException("Account type must be 'Client' or 'Company'.");
        if (email.Length == 0 || !email.Contains('@'))
            throw new RegistrationException("A valid email is required.");
        if (name.Length == 0)
            throw new RegistrationException("Name is required.");
        if (isCompany && string.IsNullOrWhiteSpace(request.CompanyName))
            throw new RegistrationException("Company name is required for company accounts.");

        var role = isCompany ? SeasbrokerIdentityConstants.CompanyRole : SeasbrokerIdentityConstants.ClientRole;
        await EnsureRoleAsync(role);

        var now = DateTime.UtcNow;
        var user = new User
        {
            Email = email,
            UserName = email,
            DisplayName = name,
            Verified = false,
            Created = now,
            Updated = now,
        };

        var created = await _userManager.CreateAsync(user, request.Password ?? string.Empty);
        if (!created.Succeeded)
            throw new RegistrationException(string.Join(" ", created.Errors.Select(e => e.Description)));

        await _userManager.AddToRoleAsync(user, role);

        if (isCompany)
        {
            _dbContext.Companies.Add(new Company
            {
                Name = request.CompanyName!.Trim(),
                OwnerUserId = user.Id,
                ContactEmail = email,
                Phone = request.Phone?.Trim(),
                Country = request.Country?.Trim(),
                ApprovalStatus = ApprovalState.Pending,
            });
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return await _authService.LoginAsync(email, request.Password!, cancellationToken);
    }

    private async Task EnsureRoleAsync(string role)
    {
        if (await _roleManager.RoleExistsAsync(role)) return;

        var now = DateTime.UtcNow;
        // A concurrent registration may win the race; RoleExistsAsync afterwards is the real check.
        await _roleManager.CreateAsync(new Role { Name = role, Created = now, Updated = now });
    }
}
