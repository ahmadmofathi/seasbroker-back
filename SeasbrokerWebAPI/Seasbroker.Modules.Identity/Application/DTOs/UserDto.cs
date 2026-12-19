using System.Text.Json.Serialization;

namespace Seasbroker.Modules.Identity.Application.DTOs;

public class UserDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("verified")]
    public bool Verified { get; set; }

    [JsonPropertyName("roles")]
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();

    [JsonPropertyName("created")]
    public DateTime Created { get; set; }

    /// <summary>Every account gets a free trial of <see cref="TrialMonths"/> months from the day it registers.</summary>
    [JsonPropertyName("trialEndsAt")]
    public DateTime TrialEndsAt => Created.AddMonths(TrialMonths);

    public const int TrialMonths = 3;

    [JsonPropertyName("updated")]
    public DateTime Updated { get; set; }
}
