using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;

namespace Seasbroker.Modules.Charter.Application.Ais;

/// <summary>One AIS position report for a vessel.</summary>
public sealed record AisPosition(string Mmsi, double Latitude, double Longitude, double? SpeedKnots, double? CourseDegrees, DateTime AtUtc);

/// <summary>
/// Saves AIS positions onto the matching vessels (by MMSI). Not fed by any live source yet: the free
/// AISstream.io feed closed in December 2026. A paid feed (e.g. VesselFinder) or AISHub can call this.
/// </summary>
public static class AisPositionWriter
{
    /// <summary>A vessel this close to a known port is "in" that port, and its current port is updated to it.
    /// Generous because some port coordinates in the list are approximate (e.g. Alexandria is ~20 km off).</summary>
    public const double InPortRadiusKm = 25;

    /// <returns>How many vessels were updated.</returns>
    public static async Task<int> ApplyAsync(SeasbrokerDbContext db, IReadOnlyCollection<AisPosition> positions, CancellationToken ct)
    {
        if (positions.Count == 0) return 0;

        // Keep only the newest report per vessel.
        var latest = positions.GroupBy(p => p.Mmsi).ToDictionary(g => g.Key, g => g.MaxBy(p => p.AtUtc)!);
        var mmsis = latest.Keys.ToList();
        var vessels = await db.Vessels.Where(v => v.Mmsi != null && mmsis.Contains(v.Mmsi)).ToListAsync(ct);

        var updated = 0;
        foreach (var vessel in vessels)
        {
            var p = latest[vessel.Mmsi!];
            if (vessel.PositionAt is { } at && at >= p.AtUtc) continue;

            vessel.Latitude = p.Latitude;
            vessel.Longitude = p.Longitude;
            vessel.SpeedKnots = p.SpeedKnots;
            vessel.CourseDegrees = p.CourseDegrees;
            vessel.PositionAt = p.AtUtc;

            if (PortLocator.Nearest(p.Latitude, p.Longitude) is { DistanceKm: <= InPortRadiusKm } port)
                vessel.CurrentPort = port.Name;

            updated++;
        }

        if (updated > 0) await db.SaveChangesAsync(ct);
        return updated;
    }
}
