using Microsoft.EntityFrameworkCore;
using Seasbroker.Infrastructure.Persistence;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Modules.Charter.Application;

public interface ICharterChatService
{
    Task<IReadOnlyList<CharterMessageDto>> ListAsync(Guid userId, Guid quotationId, CancellationToken ct);
    Task<CharterMessageDto> SendAsync(Guid userId, Guid quotationId, string? body, CancellationToken ct);
}

/// <summary>
/// Negotiation chat between the client and the vessel owner, one thread per quotation, so the record stays on the platform.
/// Only those two parties can read or write; anyone else gets a 404.
/// </summary>
public class CharterChatService : ICharterChatService
{
    public const int MaxLength = 2000;

    private readonly SeasbrokerDbContext _db;
    private readonly ICharterNotifier _notifier;

    public CharterChatService(SeasbrokerDbContext db, ICharterNotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    public async Task<IReadOnlyList<CharterMessageDto>> ListAsync(Guid userId, Guid quotationId, CancellationToken ct)
    {
        await RequireParticipantAsync(userId, quotationId, ct);
        var rows = await _db.CharterMessages.AsNoTracking().Where(m => m.QuotationId == quotationId)
            .OrderBy(m => m.Created).ToListAsync(ct);
        return await MapAsync(rows, userId, ct);
    }

    public async Task<CharterMessageDto> SendAsync(Guid userId, Guid quotationId, string? body, CancellationToken ct)
    {
        var (quotation, request, ownerId) = await RequireParticipantAsync(userId, quotationId, ct);

        var text = body?.Trim();
        if (string.IsNullOrEmpty(text)) throw new CharterException("Write a message first.");
        if (text.Length > MaxLength) throw new CharterException($"Messages can be at most {MaxLength} characters.");
        if (quotation.Status == CharterQuotationStatus.Withdrawn)
            throw CharterException.Conflict("This quotation was withdrawn, so the conversation is closed.");

        var message = new CharterMessage { QuotationId = quotationId, SenderUserId = userId, Body = text };
        _db.CharterMessages.Add(message);
        await _db.SaveChangesAsync(ct);

        var to = userId == request.ClientUserId ? ownerId : request.ClientUserId;
        await _notifier.ChatMessageAsync(message, request, to, ct);
        return (await MapAsync([message], userId, ct))[0];
    }

    private async Task<(CharterQuotation Quotation, CharterRequest Request, Guid OwnerId)> RequireParticipantAsync(
        Guid userId, Guid quotationId, CancellationToken ct)
    {
        var q = await _db.CharterQuotations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == quotationId, ct)
                ?? throw CharterException.NotFound("The quotation");
        var request = await _db.CharterRequests.AsNoTracking().FirstAsync(r => r.Id == q.CharterRequestId, ct);
        var ownerId = await _db.Companies.AsNoTracking().Where(c => c.Id == q.CompanyId).Select(c => c.OwnerUserId).FirstAsync(ct);

        if (userId != request.ClientUserId && userId != ownerId) throw CharterException.NotFound("The quotation");
        return (q, request, ownerId);
    }

    private async Task<List<CharterMessageDto>> MapAsync(IReadOnlyCollection<CharterMessage> rows, Guid viewer, CancellationToken ct)
    {
        var ids = rows.Select(m => m.SenderUserId).Distinct().ToList();
        var names = await _db.Users.AsNoTracking().Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName ?? u.Email, ct);
        return rows.Select(m => new CharterMessageDto
        {
            Id = m.Id,
            QuotationId = m.QuotationId,
            SenderUserId = m.SenderUserId,
            SenderName = names.GetValueOrDefault(m.SenderUserId),
            Mine = m.SenderUserId == viewer,
            Body = m.Body,
            Created = m.Created,
        }).ToList();
    }
}
