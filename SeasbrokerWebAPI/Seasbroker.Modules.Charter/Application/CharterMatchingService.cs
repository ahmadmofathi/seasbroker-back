using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;
using Seasbroker.Modules.Matching.Application.Engine;

namespace Seasbroker.Modules.Charter.Application;

/// <summary>One ranked recommendation before it is persisted.</summary>
public sealed record RankedVessel(Vessel Vessel, Company Company, CharterScore Score, CostBreakdownDto Costs);

public interface ICharterMatchingService
{
    /// <summary>Ranks vessels for the criteria, leaving out the client's own fleet. Nothing is persisted.</summary>
    Task<List<RankedVessel>> RankAsync(
        string area, string vesselType, int durationDays, double requiredCapacity, DateTime startDate, CancellationToken ct, Guid? clientUserId = null);

    /// <summary>Re-runs matching for a request and replaces its stored recommendations.</summary>
    Task<List<CharterMatchResult>> RunForRequestAsync(CharterRequest request, CancellationToken ct);
}

public class CharterMatchingService : ICharterMatchingService
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterSettings _settings;
    private readonly ICharterVesselService _vessels;

    public CharterMatchingService(SeasbrokerDbContext db, ICharterSettings settings, ICharterVesselService vessels)
    {
        _db = db;
        _settings = settings;
        _vessels = vessels;
    }

    public async Task<List<RankedVessel>> RankAsync(
        string area, string vesselType, int durationDays, double requiredCapacity, DateTime startDate, CancellationToken ct, Guid? clientUserId = null)
    {
        var start = CharterRules.NormalizeDate(startDate);
        var end = start.AddDays(durationDays);

        // Mandatory filters that can be expressed in SQL: status, approval, type, capacity, priced, located.
        var query = _db.Vessels.AsNoTracking().Where(v =>
            v.CompanyId != null
            && v.Status == VesselStatus.Active
            && v.ApprovalStatus == ApprovalState.Approved
            && v.Dwt >= requiredCapacity
            && v.DailyRate != null && v.DailyRate > 0
            && v.OperatingArea != null);

        // One account can both charter and list vessels; nobody hires their own.
        if (clientUserId is { } client)
            query = query.Where(v => !_db.Companies.Any(c => c.Id == v.CompanyId && c.OwnerUserId == client));

        if (vesselType != CharterVesselTypes.Any)
        {
            query = query.Where(v => v.VesselType == vesselType);
        }
        else
        {
            query = query.Where(v => CharterVesselTypes.Concrete.Contains(v.VesselType));
        }

        var vessels = await query.ToListAsync(ct);
        if (vessels.Count == 0) return [];

        var areas = await _settings.GetAreasAsync(ct);
        string? GroupOf(string name) =>
            areas.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))?.Group;

        // Area is a mandatory gate too: no exact or same-group match means we can't confirm the vessel works there.
        var withFit = vessels
            .Select(v => (Vessel: v, Fit: CharterScoreCalculator.ResolveAreaFit(area, v.OperatingArea, GroupOf)))
            .Where(x => x.Fit != AreaFit.None)
            .ToList();
        if (withFit.Count == 0) return [];

        var reasons = await _vessels.UnavailableReasonsAsync(withFit.Select(x => x.Vessel).ToList(), start, end, ct);
        var available = withFit.Where(x => reasons[x.Vessel.Id] is null).ToList();
        if (available.Count == 0) return [];

        var companyIds = available.Select(x => x.Vessel.CompanyId!.Value).Distinct().ToList();
        var companies = await _db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

        var history = await _db.CharterBookings.AsNoTracking()
            .Where(b => companyIds.Contains(b.CompanyId)
                        && (b.Status == CharterBookingStatus.Completed || b.Status == CharterBookingStatus.Cancelled))
            .Select(b => new { b.CompanyId, b.Status, b.CancelledBy })
            .ToListAsync(ct);

        var currency = await _settings.GetCurrencyAsync(ct);
        var candidates = new List<CharterCandidate>();
        var costsByVessel = new Dictionary<Guid, CostBreakdownDto>();

        foreach (var (vessel, fit) in available)
        {
            var company = companies[vessel.CompanyId!.Value];
            var (rental, total) = CharterRules.ComputeCosts(
                vessel.DailyRate!.Value, durationDays, vessel.MobilizationCost ?? 0, vessel.DemobilizationCost ?? 0);

            costsByVessel[vessel.Id] = new CostBreakdownDto
            {
                DailyRate = vessel.DailyRate.Value,
                DurationDays = durationDays,
                TotalRentalCost = rental,
                MobilizationCost = vessel.MobilizationCost ?? 0,
                DemobilizationCost = vessel.DemobilizationCost ?? 0,
                EstimatedTotalCost = total,
                Currency = currency,
            };

            var mine = history.Where(h => h.CompanyId == company.Id).ToList();
            candidates.Add(new CharterCandidate(
                vessel.Id, vessel.Name, company.Name, vessel.Dwt, total, fit,
                CompletedBookings: mine.Count(h => h.Status == CharterBookingStatus.Completed),
                // Only cancellations made by the company itself count against its reliability.
                CompanyFailedBookings: mine.Count(h => h.Status == CharterBookingStatus.Cancelled && h.CancelledBy == company.OwnerUserId)));
        }

        var weights = await LoadWeightsAsync(ct);
        var minScore = await _settings.GetMinScoreAsync(ct);
        var max = await _settings.GetMaxResultsAsync(ct);

        return CharterScoreCalculator.ScoreAll(candidates, requiredCapacity, weights)
            .Where(r => r.Score.TotalScore >= minScore)
            .Take(max)
            .Select(r =>
            {
                var vessel = available.First(a => a.Vessel.Id == r.Candidate.VesselId).Vessel;
                return new RankedVessel(vessel, companies[vessel.CompanyId!.Value], r.Score, costsByVessel[vessel.Id]);
            })
            .ToList();
    }

    public async Task<List<CharterMatchResult>> RunForRequestAsync(CharterRequest request, CancellationToken ct)
    {
        var ranked = await RankAsync(request.Area, request.VesselType, request.DurationDays, request.RequiredCapacity, request.StartDate, ct, request.ClientUserId);

        // Keep recommendations a quotation was already requested from; replace the rest.
        var referenced = (await _db.CharterQuotations.Where(q => q.CharterRequestId == request.Id && q.MatchResultId != null)
            .Select(q => q.MatchResultId!.Value).ToListAsync(ct)).ToHashSet();
        var stale = await _db.CharterMatchResults.Where(m => m.CharterRequestId == request.Id && !referenced.Contains(m.Id)).ToListAsync(ct);
        _db.CharterMatchResults.RemoveRange(stale);

        var results = new List<CharterMatchResult>();
        var rank = 1;
        foreach (var r in ranked)
        {
            results.Add(new CharterMatchResult
            {
                CharterRequestId = request.Id,
                VesselId = r.Vessel.Id,
                CompanyId = r.Company.Id,
                Rank = rank++,
                Score = r.Score.TotalScore,
                Explanation = r.Score.Explanation,
                ScoreBreakdown = JsonSerializer.Serialize(r.Score.Breakdown),
                DailyRate = r.Costs.DailyRate,
                DurationDays = r.Costs.DurationDays,
                TotalRentalCost = r.Costs.TotalRentalCost,
                MobilizationCost = r.Costs.MobilizationCost,
                DemobilizationCost = r.Costs.DemobilizationCost,
                EstimatedTotalCost = r.Costs.EstimatedTotalCost,
                Currency = r.Costs.Currency,
            });
        }

        _db.CharterMatchResults.AddRange(results);
        await _db.SaveChangesAsync(ct);
        return results;
    }

    private async Task<IReadOnlyDictionary<string, decimal>> LoadWeightsAsync(CancellationToken ct)
    {
        var rows = await _db.MatchingRules.AsNoTracking()
            .Where(r => r.IsActive && r.Criterion.StartsWith("Charter"))
            .ToListAsync(ct);

        var weights = new Dictionary<string, decimal>(CharterCriteria.DefaultWeights);
        foreach (var r in rows) weights[r.Criterion] = r.Weight;
        return weights;
    }
}

/// <summary>Adds the charter criteria to MatchingRules (editable in the admin Matching page). Existing rows are never touched.</summary>
public class CharterRuleSeeder : ResilientStartupTask
{
    private readonly IServiceScopeFactory _scopes;

    public CharterRuleSeeder(IServiceScopeFactory scopes, ILogger<CharterRuleSeeder> logger) : base(logger) => _scopes = scopes;

    protected override string Name => "Charter matching rule seeding";

    protected override async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SeasbrokerDbContext>();
        var existing = await db.MatchingRules.Select(r => r.Criterion).ToListAsync(ct);

        var names = new Dictionary<string, string>
        {
            [CharterCriteria.Area] = "Charter: Area Compatibility",
            [CharterCriteria.Capacity] = "Charter: Capacity Fit",
            [CharterCriteria.Price] = "Charter: Price Competitiveness",
            [CharterCriteria.Reliability] = "Charter: Company Reliability",
        };

        foreach (var (criterion, weight) in CharterCriteria.DefaultWeights)
        {
            if (existing.Contains(criterion)) continue;
            db.MatchingRules.Add(new MatchingRule { Name = names[criterion], Criterion = criterion, Weight = weight, IsActive = true });
        }

        await db.SaveChangesAsync(ct);
    }
}
