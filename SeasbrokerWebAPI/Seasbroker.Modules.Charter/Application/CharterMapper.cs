using System.Data;
using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

/// <summary>Builds quotation/booking DTOs (joins vessel, company, client and request details).</summary>
public class CharterMapper
{
    private readonly SeasbrokerDbContext _db;
    private readonly ICharterVesselService _vessels;

    public CharterMapper(SeasbrokerDbContext db, ICharterVesselService vessels)
    {
        _db = db;
        _vessels = vessels;
    }

    public static CostBreakdownDto Costs(CharterQuotation q) => new()
    {
        DailyRate = q.DailyRate,
        DurationDays = q.DurationDays,
        TotalRentalCost = q.TotalRentalCost,
        MobilizationCost = q.MobilizationCost,
        DemobilizationCost = q.DemobilizationCost,
        EstimatedTotalCost = q.EstimatedTotalCost,
        Currency = q.Currency,
    };

    public static ClientProfileDto? ClientProfile(User? u) => u is null ? null : new ClientProfileDto
    {
        Name = u.DisplayName,
        Email = u.Email,
        CompanyName = u.CompanyName,
        Phone = u.PhoneNumber,
        Country = u.Country,
        ProjectField = u.ProjectField,
        JobRole = u.JobRole,
    };

    /// <summary>Submitted quotations past their validity read as Expired.</summary>
    public static string EffectiveStatus(CharterQuotation q, DateTime nowUtc) =>
        q.Status == CharterQuotationStatus.Submitted && q.ValidUntil is { } v && v < nowUtc
            ? CharterQuotationStatus.Expired
            : q.Status;

    public async Task<List<CharterQuotationDto>> MapQuotationsAsync(IReadOnlyCollection<CharterQuotation> quotations, CancellationToken ct)
    {
        if (quotations.Count == 0) return [];

        var now = DateTime.UtcNow;
        var requestIds = quotations.Select(q => q.CharterRequestId).Distinct().ToList();
        var requests = await _db.CharterRequests.AsNoTracking().Where(r => requestIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var clientIds = requests.Values.Select(r => r.ClientUserId).Distinct().ToList();
        var clients = await _db.Users.AsNoTracking().Where(u => clientIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
        var companyIds = quotations.Select(q => q.CompanyId).Distinct().ToList();
        var companies = await _db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var vesselIds = quotations.Select(q => q.VesselId).Distinct().ToList();
        var vessels = await _db.Vessels.AsNoTracking().Where(v => vesselIds.Contains(v.Id)).ToListAsync(ct);
        var vesselDtos = await _vessels.MapAsync(vessels, null, null, ct);
        var matchIds = quotations.Where(q => q.MatchResultId != null).Select(q => q.MatchResultId!.Value).ToList();
        var scores = await _db.CharterMatchResults.AsNoTracking().Where(m => matchIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Score, ct);

        return quotations.Select(q =>
        {
            var r = requests[q.CharterRequestId];
            var status = EffectiveStatus(q, now);
            return new CharterQuotationDto
            {
                Id = q.Id,
                CharterRequestId = q.CharterRequestId,
                RequestReference = r.ReferenceNumber,
                ClientName = clients.GetValueOrDefault(r.ClientUserId) is { } cu ? cu.DisplayName ?? cu.Email : null,
                Client = ClientProfile(clients.GetValueOrDefault(r.ClientUserId)),
                Area = r.Area,
                StartDate = r.StartDate,
                RequiredCapacity = r.RequiredCapacity,
                AdditionalRequirements = r.AdditionalRequirements,
                Status = status,
                Vessel = vesselDtos.FirstOrDefault(v => v.Id == q.VesselId),
                CompanyId = q.CompanyId,
                CompanyName = companies.GetValueOrDefault(q.CompanyId),
                Costs = Costs(q),
                CounterOffer = q.CounteredAt is not { } at ? null : new CounterOfferDto
                {
                    Costs = new CostBreakdownDto
                    {
                        DailyRate = q.CounterDailyRate ?? 0,
                        DurationDays = q.DurationDays,
                        TotalRentalCost = (q.CounterDailyRate ?? 0) * q.DurationDays,
                        MobilizationCost = q.CounterMobilizationCost ?? 0,
                        DemobilizationCost = q.CounterDemobilizationCost ?? 0,
                        EstimatedTotalCost = q.CounterTotalCost ?? 0,
                        Currency = q.Currency,
                    },
                    Notes = q.CounterNotes,
                    At = at,
                    Pending = q.Status == CharterQuotationStatus.Requested,
                },
                ValidUntil = q.ValidUntil,
                IsExpired = status == CharterQuotationStatus.Expired,
                Notes = q.Notes,
                MatchScore = q.MatchResultId is { } mid && scores.TryGetValue(mid, out var s) ? s : null,
                SubmittedAt = q.SubmittedAt,
                RespondedAt = q.RespondedAt,
                Created = q.Created,
            };
        }).ToList();
    }

    public async Task<List<CharterBookingDto>> MapBookingsAsync(IReadOnlyCollection<CharterBooking> bookings, CancellationToken ct)
    {
        if (bookings.Count == 0) return [];

        var requestIds = bookings.Select(b => b.CharterRequestId).Distinct().ToList();
        var requests = await _db.CharterRequests.AsNoTracking().Where(r => requestIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, r => r.ReferenceNumber, ct);
        var quotationIds = bookings.Select(b => b.QuotationId).ToList();
        var quotations = await _db.CharterQuotations.AsNoTracking().Where(q => quotationIds.Contains(q.Id)).ToDictionaryAsync(q => q.Id, ct);
        var companyIds = bookings.Select(b => b.CompanyId).Distinct().ToList();
        var companies = await _db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        var clientIds = bookings.Select(b => b.ClientUserId).Distinct().ToList();
        var clients = await _db.Users.AsNoTracking().Where(u => clientIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.Email, ct);
        var vesselIds = bookings.Select(b => b.VesselId).Distinct().ToList();
        var vessels = await _db.Vessels.AsNoTracking().Where(v => vesselIds.Contains(v.Id)).ToListAsync(ct);
        var vesselDtos = await _vessels.MapAsync(vessels, null, null, ct);

        return bookings.Select(b => new CharterBookingDto
        {
            Id = b.Id,
            ReferenceNumber = b.ReferenceNumber,
            CharterRequestId = b.CharterRequestId,
            RequestReference = requests.GetValueOrDefault(b.CharterRequestId) ?? string.Empty,
            QuotationId = b.QuotationId,
            Vessel = vesselDtos.FirstOrDefault(v => v.Id == b.VesselId),
            CompanyId = b.CompanyId,
            CompanyName = companies.GetValueOrDefault(b.CompanyId),
            ClientUserId = b.ClientUserId,
            ClientName = clients.GetValueOrDefault(b.ClientUserId),
            StartDate = b.StartDate,
            EndDate = b.EndDate,
            Status = b.Status,
            EstimatedTotalCost = b.EstimatedTotalCost,
            Currency = b.Currency,
            Costs = quotations.TryGetValue(b.QuotationId, out var q) ? Costs(q) : null,
            CancelledAt = b.CancelledAt,
            CancellationReason = b.CancellationReason,
            CancellationFee = b.CancellationFee,
            Created = b.Created,
        }).ToList();
    }

    /// <summary>
    /// Runs <paramref name="work"/> in a serializable transaction (through the retrying execution strategy).
    /// Used wherever two users could race for the same vessel dates. In-memory test databases have no transactions.
    /// </summary>
    public async Task<T> SerializableAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        if (!_db.Database.IsRelational()) return await work();

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            try
            {
                var result = await work();
                await tx.CommitAsync(ct);
                return result;
            }
            catch
            {
                await tx.RollbackAsync(ct);
                _db.ChangeTracker.Clear();
                throw;
            }
        });
    }
}
