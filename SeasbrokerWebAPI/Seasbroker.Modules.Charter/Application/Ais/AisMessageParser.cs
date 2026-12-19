using System.Globalization;
using System.Text.Json;

namespace Seasbroker.Modules.Charter.Application.Ais;

/// <summary>One AIS position report for a vessel.</summary>
public sealed record AisPosition(string Mmsi, double Latitude, double Longitude, double? SpeedKnots, double? CourseDegrees, DateTime AtUtc);

/// <summary>Reads AISstream.io messages (https://aisstream.io/documentation) into <see cref="AisPosition"/>.</summary>
public static class AisMessageParser
{
    private static readonly string[] PositionTypes = ["PositionReport", "StandardClassBPositionReport", "ExtendedClassBPositionReport"];

    /// <summary>The message types the tracker subscribes to.</summary>
    public static IReadOnlyList<string> SubscribedTypes => PositionTypes;

    /// <summary>Returns the position in a position-report message, or null for anything else or an unusable fix.</summary>
    public static AisPosition? TryParse(string json, DateTime receivedUtc)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("MessageType", out var typeEl) || typeEl.GetString() is not { } type) return null;
            if (!PositionTypes.Contains(type)) return null;
            if (!root.TryGetProperty("Message", out var message) || !message.TryGetProperty(type, out var report)) return null;
            if (report.TryGetProperty("Valid", out var valid) && valid.ValueKind == JsonValueKind.False) return null;

            root.TryGetProperty("MetaData", out var meta);
            var mmsi = Number(report, "UserID") ?? (meta.ValueKind == JsonValueKind.Object ? Number(meta, "MMSI") : null);
            var lat = Number(report, "Latitude") ?? (meta.ValueKind == JsonValueKind.Object ? Number(meta, "latitude") : null);
            var lon = Number(report, "Longitude") ?? (meta.ValueKind == JsonValueKind.Object ? Number(meta, "longitude") : null);
            if (mmsi is null || lat is null || lon is null) return null;

            // AIS sends 91 / 181 when the position is not available.
            if (lat is < -90 or > 90 || lon is < -180 or > 180) return null;
            if (lat == 0 && lon == 0) return null;

            // Speed 102.3 means "not available"; course 360 means "not available".
            var sog = Number(report, "Sog");
            var cog = Number(report, "Cog");

            return new AisPosition(
                ((long)mmsi.Value).ToString(CultureInfo.InvariantCulture),
                lat.Value,
                lon.Value,
                sog is >= 0 and < 102.3 ? sog : null,
                cog is >= 0 and < 360 ? cog : null,
                ReadTime(meta) ?? receivedUtc);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>AISstream rejects a subscription with a JSON object holding "error".</summary>
    public static string? TryReadError(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var e)
                ? e.ToString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static double? Number(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetDouble(out var d) ? d : null;

    // e.g. "2024-05-01 10:15:30.123456789 +0000 UTC"
    private static DateTime? ReadTime(JsonElement meta)
    {
        if (meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty("time_utc", out var t) || t.GetString() is not { Length: >= 19 } s)
            return null;
        return DateTime.TryParseExact(s[..19], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var at)
            ? DateTime.SpecifyKind(at, DateTimeKind.Utc)
            : null;
    }
}
