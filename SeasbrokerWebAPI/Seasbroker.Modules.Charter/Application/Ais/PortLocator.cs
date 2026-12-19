using System.Globalization;

namespace Seasbroker.Modules.Charter.Application.Ais;

public sealed record NearbyPort(string Name, string Country, double DistanceKm);

/// <summary>Finds the nearest known port to a position. Ports come from the embedded ports.csv (same list the website uses).</summary>
public static class PortLocator
{
    private sealed record Port(string Name, string Country, double Lat, double Lon);

    private static readonly Lazy<IReadOnlyList<Port>> Ports = new(Load);

    public static NearbyPort? Nearest(double latitude, double longitude)
    {
        Port? best = null;
        var bestKm = double.MaxValue;
        foreach (var p in Ports.Value)
        {
            var km = DistanceKm(latitude, longitude, p.Lat, p.Lon);
            if (km < bestKm) { bestKm = km; best = p; }
        }
        return best is null ? null : new NearbyPort(best.Name, best.Country, Math.Round(bestKm, 1));
    }

    /// <summary>Great-circle distance in kilometres.</summary>
    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371.0;
        static double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * r * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    private static IReadOnlyList<Port> Load()
    {
        using var stream = typeof(PortLocator).Assembly.GetManifestResourceStream("Seasbroker.Modules.Charter.Ais.ports.csv");
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        var list = new List<Port>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var f = line.Split(',');
            if (f.Length < 4) continue;
            if (double.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                && double.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
                list.Add(new Port(f[0], f[1], lat, lon));
        }
        return list;
    }
}
