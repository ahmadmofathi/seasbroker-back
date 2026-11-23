using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Seasbroker.Infrastructure.Persistence;

namespace Seasbroker.Modules.Charter.Application;

/// <summary>Once a day, tells each owner about vessel documents that expire within a month. Each document is reminded once.</summary>
public class VesselDocumentReminder : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<VesselDocumentReminder> _logger;

    public VesselDocumentReminder(IServiceScopeFactory scopes, ILogger<VesselDocumentReminder> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try { await RunOnceAsync(stoppingToken); }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Vessel document reminder run failed; it will retry on the next cycle.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SeasbrokerDbContext>();
        var notifier = scope.ServiceProvider.GetRequiredService<ICharterNotifier>();

        var limit = DateTime.UtcNow.Date.AddMonths(1);
        var due = await db.VesselDocuments.Include(d => d.Vessel)
            .Where(d => d.ReminderSentAt == null && d.ExpiresOn <= limit && d.Vessel.CompanyId != null)
            .ToListAsync(ct);

        foreach (var doc in due)
        {
            var owner = await db.Companies.Where(c => c.Id == doc.Vessel.CompanyId).Select(c => c.OwnerUserId).FirstOrDefaultAsync(ct);
            if (owner == Guid.Empty) continue;
            await notifier.DocumentExpiringAsync(doc, doc.Vessel, owner, ct);
            doc.ReminderSentAt = DateTime.UtcNow;
        }

        if (due.Count > 0) await db.SaveChangesAsync(ct);
    }
}
