using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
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

    /// <summary>ISO 3166-1 alpha-2 code picked from the country list (EG, not "Egypt"/"egy").</summary>
    [JsonPropertyName("country")]
    public string? Country { get; set; }

    /// <summary>Client accounts: the project or field the charter is for.</summary>
    [JsonPropertyName("projectField")]
    public string? ProjectField { get; set; }

    /// <summary>Client accounts: the person's role at their company.</summary>
    [JsonPropertyName("jobRole")]
    public string? JobRole { get; set; }
}

/// <summary>Turns on the other side (hiring or listing vessels) of the signed-in account.</summary>
public class AddAccountTypeRequest
{
    /// <summary>The side to add: "Client" or "Company".</summary>
    [JsonPropertyName("accountType")]
    public string AccountType { get; set; } = string.Empty;

    /// <summary>Adding Company: the company's name.</summary>
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    /// <summary>Adding Client: the project or field the charter is for.</summary>
    [JsonPropertyName("projectField")]
    public string? ProjectField { get; set; }

    /// <summary>Adding Client: the person's role at their company.</summary>
    [JsonPropertyName("jobRole")]
    public string? JobRole { get; set; }
}

public class RegistrationException : Exception
{
    public RegistrationException(string message) : base(message) { }
}

public interface IRegistrationService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <summary>Safe to repeat. The new role is in the access token after the next refresh.</summary>
    Task AddAccountTypeAsync(Guid userId, AddAccountTypeRequest request, CancellationToken cancellationToken = default);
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

        // Everyone leaves a contactable profile: owners need to know who they quote, clients who they rent from.
        var country = request.Country?.Trim().ToUpperInvariant() ?? string.Empty;
        var phone = request.Phone?.Trim() ?? string.Empty;
        if (!System.Text.RegularExpressions.Regex.IsMatch(country, "^[A-Z]{2}$"))
            throw new RegistrationException("Pick a country from the list.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^\+[0-9]{7,15}$"))
            throw new RegistrationException("Enter a valid phone number with its country code, e.g. +201001234567.");
        if (isClient)
        {
            if (string.IsNullOrWhiteSpace(request.CompanyName)) throw new RegistrationException("Company name is required.");
            if (string.IsNullOrWhiteSpace(request.ProjectField)) throw new RegistrationException("Project or field is required.");
            if (string.IsNullOrWhiteSpace(request.JobRole)) throw new RegistrationException("Your role is required.");
        }

        if (await _userManager.FindByEmailAsync(email) is not null)
            throw new RegistrationException("This email already has an account. Sign in with it: one account can both charter and list vessels.");

        var role = isCompany ? SeasbrokerIdentityConstants.CompanyRole : SeasbrokerIdentityConstants.ClientRole;
        await EnsureRoleAsync(role);

        var now = DateTime.UtcNow;
        var user = new User
        {
            Email = email,
            UserName = email,
            DisplayName = name,
            PhoneNumber = phone,
            Country = country,
            CompanyName = request.CompanyName!.Trim(),
            ProjectField = isClient ? request.ProjectField!.Trim() : null,
            JobRole = isClient ? request.JobRole!.Trim() : null,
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
            await AddCompanyAsync(user, request.CompanyName!.Trim(), cancellationToken);
        }

        return await _authService.LoginAsync(email, request.Password!, cancellationToken);
    }

    public async Task AddAccountTypeAsync(Guid userId, AddAccountTypeRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new RegistrationException("Account not found.");
        if (await _userManager.IsInRoleAsync(user, SeasbrokerIdentityConstants.SuperuserRole))
            throw new RegistrationException("Administrator accounts can't charter or list vessels.");

        string role;
        if (string.Equals(request.AccountType, SeasbrokerIdentityConstants.CompanyRole, StringComparison.OrdinalIgnoreCase))
        {
            role = SeasbrokerIdentityConstants.CompanyRole;
            if (await _userManager.IsInRoleAsync(user, role)) return;

            // The company comes before the role, so a retry after a failure half way finds it and finishes.
            if (!await _dbContext.Companies.AnyAsync(c => c.OwnerUserId == userId, cancellationToken))
            {
                if (string.IsNullOrWhiteSpace(request.CompanyName)) throw new RegistrationException("Company name is required.");
                await AddCompanyAsync(user, request.CompanyName.Trim(), cancellationToken);
            }
        }
        else if (string.Equals(request.AccountType, SeasbrokerIdentityConstants.ClientRole, StringComparison.OrdinalIgnoreCase))
        {
            role = SeasbrokerIdentityConstants.ClientRole;
            if (await _userManager.IsInRoleAsync(user, role)) return;

            if (string.IsNullOrWhiteSpace(request.ProjectField)) throw new RegistrationException("Project or field is required.");
            if (string.IsNullOrWhiteSpace(request.JobRole)) throw new RegistrationException("Your role is required.");
            user.ProjectField = request.ProjectField.Trim();
            user.JobRole = request.JobRole.Trim();
            // Owners see who is asking. Company accounts registered earlier have their name on the company only.
            user.CompanyName ??= await _dbContext.Companies.Where(c => c.OwnerUserId == userId)
                .Select(c => c.Name).FirstOrDefaultAsync(cancellationToken);
            user.Updated = DateTime.UtcNow;
            Check(await _userManager.UpdateAsync(user));
        }
        else
        {
            throw new RegistrationException("Account type must be 'Client' or 'Company'.");
        }

        await EnsureRoleAsync(role);
        Check(await _userManager.AddToRoleAsync(user, role));
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new RegistrationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    private async Task AddCompanyAsync(User user, string name, CancellationToken cancellationToken)
    {
        _dbContext.Companies.Add(new Company
        {
            Name = name,
            OwnerUserId = user.Id,
            ContactEmail = user.Email!,
            Phone = user.PhoneNumber,
            Country = user.Country,
            ApprovalStatus = ApprovalState.Pending,
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureRoleAsync(string role)
    {
        if (await _roleManager.RoleExistsAsync(role)) return;

        var now = DateTime.UtcNow;
        // A concurrent registration may win the race; RoleExistsAsync afterwards is the real check.
        await _roleManager.CreateAsync(new Role { Name = role, Created = now, Updated = now });
    }
}
