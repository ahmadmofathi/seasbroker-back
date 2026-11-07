namespace Seasbroker.Infrastructure.Persistence.Entities;

public static class VesselStatus
{
    public const string Active = "Active";

    /// <summary>Manually marked busy. Charter availability is otherwise computed from bookings.</summary>
    public const string Busy = "Busy";

    public const string Inactive = "Inactive";

    public const string Maintenance = "Maintenance";
}
