using Microsoft.AspNetCore.Identity;

namespace Seasbroker.Infrastructure.Persistence.Entities;

public class User : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    /// <summary>Client profile, so owners know who they are quoting.</summary>
    public string? CompanyName { get; set; }

    /// <summary>ISO 3166-1 alpha-2 code.</summary>
    public string? Country { get; set; }

    public string? ProjectField { get; set; }

    public string? JobRole { get; set; }

    public bool Verified { get; set; }

    public DateTime Created { get; set; }

    public DateTime Updated { get; set; }
}
