using System.Globalization;

namespace Seasbroker.Modules.Matching.Application.Engine;

/// <summary>Weight criteria for charter matching. Stored in the same MatchingRules table as cargo criteria.</summary>
public static class CharterCriteria
{
    public const string Area = "CharterArea";
    public const string Capacity = "CharterCapacity";
    public const string Price = "CharterPrice";
    public const string Reliability = "CharterReliability";

    public static readonly IReadOnlyDictionary<string, decimal> DefaultWeights = new Dictionary<string, decimal>
    {
        [Area] = 35m,
        [Capacity] = 20m,
        [Price] = 30m,
        [Reliability] = 15m,
    };
}

/// <summary>One vessel that already passed every mandatory filter (status, approval, type, capacity, dates).</summary>
public sealed record CharterCandidate(
    Guid VesselId,
    string VesselName,
    string CompanyName,
    double Capacity,
    decimal EstimatedTotalCost,
    AreaFit AreaFit,
    int CompletedBookings,
    int CompanyFailedBookings);

public enum AreaFit
{
    None = 0,
    /// <summary>Different area but in the same configured group.</summary>
    SameGroup = 1,
    Exact = 2,
}

public sealed class CharterScore
{
    public decimal TotalScore { get; init; }

    public string Explanation { get; init; } = string.Empty;

    public IReadOnlyDictionary<string, decimal> Breakdown { get; init; } = new Dictionary<string, decimal>();
}

/// <summary>
/// Scores charter candidates. Pure and deterministic: all business numbers come from the weights
/// (database-backed MatchingRules) or the area-fit values below; nothing else is hardcoded.
/// </summary>
public static class CharterScoreCalculator
{
    public const decimal SameGroupAreaRatio = 0.5m;

    /// <summary>Neutral reliability for an approved company with no finished bookings yet.</summary>
    public const decimal NeutralReliability = 0.6m;

    public static AreaFit ResolveAreaFit(string requestedArea, string? vesselArea, Func<string, string?> groupOf)
    {
        if (string.IsNullOrWhiteSpace(vesselArea) || string.IsNullOrWhiteSpace(requestedArea))
        {
            return AreaFit.None;
        }

        if (string.Equals(requestedArea.Trim(), vesselArea.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return AreaFit.Exact;
        }

        var requestedGroup = groupOf(requestedArea.Trim());
        var vesselGroup = groupOf(vesselArea.Trim());
        return requestedGroup is not null &&
               string.Equals(requestedGroup, vesselGroup, StringComparison.OrdinalIgnoreCase)
            ? AreaFit.SameGroup
            : AreaFit.None;
    }

    public static IReadOnlyList<(CharterCandidate Candidate, CharterScore Score)> ScoreAll(
        IReadOnlyList<CharterCandidate> candidates,
        double requiredCapacity,
        IReadOnlyDictionary<string, decimal> weights)
    {
        if (candidates.Count == 0)
        {
            return Array.Empty<(CharterCandidate, CharterScore)>();
        }

        var cheapest = candidates.Min(c => c.EstimatedTotalCost);
        var results = new List<(CharterCandidate, CharterScore)>(candidates.Count);

        foreach (var c in candidates)
        {
            results.Add((c, Score(c, requiredCapacity, cheapest, weights)));
        }

        // Ties: better score, then cheaper, then name, so ordering is stable.
        return results
            .OrderByDescending(r => r.Item2.TotalScore)
            .ThenBy(r => r.Item1.EstimatedTotalCost)
            .ThenBy(r => r.Item1.VesselName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static CharterScore Score(
        CharterCandidate c,
        double requiredCapacity,
        decimal cheapestTotal,
        IReadOnlyDictionary<string, decimal> weights)
    {
        var wArea = Weight(weights, CharterCriteria.Area);
        var wCapacity = Weight(weights, CharterCriteria.Capacity);
        var wPrice = Weight(weights, CharterCriteria.Price);
        var wReliability = Weight(weights, CharterCriteria.Reliability);

        var areaRatio = c.AreaFit switch
        {
            AreaFit.Exact => 1m,
            AreaFit.SameGroup => SameGroupAreaRatio,
            _ => 0m,
        };

        // Tighter fit is better: a vessel far bigger than needed is paid for but unused.
        // With no tonnage requested there is nothing to compare, so every vessel fits.
        var capacityRatio = requiredCapacity <= 0 ? 1m : c.Capacity <= 0 ? 0m : Math.Clamp((decimal)(requiredCapacity / c.Capacity), 0m, 1m);

        var priceRatio = c.EstimatedTotalCost <= 0 ? 1m : Math.Clamp(cheapestTotal / c.EstimatedTotalCost, 0m, 1m);

        var finished = c.CompletedBookings + c.CompanyFailedBookings;
        var reliabilityRatio = finished == 0
            ? NeutralReliability
            : NeutralReliability + ((1m - NeutralReliability) * c.CompletedBookings / finished);

        var weightSum = wArea + wCapacity + wPrice + wReliability;
        decimal Part(decimal weight, decimal ratio) => weightSum <= 0 ? 0m : 100m * weight * ratio / weightSum;

        var breakdown = new Dictionary<string, decimal>
        {
            [CharterCriteria.Area] = Math.Round(Part(wArea, areaRatio), 2),
            [CharterCriteria.Capacity] = Math.Round(Part(wCapacity, capacityRatio), 2),
            [CharterCriteria.Price] = Math.Round(Part(wPrice, priceRatio), 2),
            [CharterCriteria.Reliability] = Math.Round(Part(wReliability, reliabilityRatio), 2),
        };

        var total = Math.Round(Math.Min(100m, breakdown.Values.Sum()), 2);

        var areaText = c.AreaFit switch
        {
            AreaFit.Exact => "operates in the requested area",
            AreaFit.SameGroup => "operates in a neighbouring area of the same region",
            _ => "area not confirmed",
        };
        var priceText = priceRatio >= 1m
            ? "lowest estimated total cost among the options"
            : $"estimated total is {(1m - priceRatio):P0} above the cheapest option";
        var reliabilityText = finished == 0
            ? "approved company, no charter history yet"
            : $"approved company, {c.CompletedBookings} of {finished} finished charters completed";

        var capacityText = requiredCapacity <= 0
            ? "no minimum tonnage requested"
            : string.Create(CultureInfo.InvariantCulture, $"{capacityRatio:P0} of its {c.Capacity:0.##} t capacity is used");

        var explanation = string.Create(CultureInfo.InvariantCulture,
            $"{c.CompanyName}'s {c.VesselName} {areaText}; {capacityText}; {priceText}; {reliabilityText}.");

        return new CharterScore { TotalScore = total, Explanation = explanation, Breakdown = breakdown };
    }

    private static decimal Weight(IReadOnlyDictionary<string, decimal> weights, string criterion) =>
        weights.TryGetValue(criterion, out var w) && w >= 0
            ? w
            : CharterCriteria.DefaultWeights[criterion];
}
