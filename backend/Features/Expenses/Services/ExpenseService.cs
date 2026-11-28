using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Expenses.DTOs;
using ShopManagement.Api.Features.Notifications.Services;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Storage;
using ShopManagement.Api.Features.Shared.Time;
using ShopManagement.Api.Features.Shared.Data;

namespace ShopManagement.Api.Features.Expenses.Services;

public class ExpenseService(AppDbContext db, SettingsService settings, IFileStorage storage, ICurrentUser currentUser)
{
    public async Task<IReadOnlyList<ExpenseTypeDto>> TypesAsync(CancellationToken ct) =>
        await db.ExpenseTypes.AsNoTracking().OrderBy(t => t.Name).Select(t => new ExpenseTypeDto(t.Id, t.Name, t.IsActive)).ToListAsync(ct);

    public async Task<ExpenseTypeDto> SaveTypeAsync(int? id, SaveExpenseTypeRequest r, CancellationToken ct)
    {
        var type = id is null ? db.ExpenseTypes.Add(new ExpenseType { Name = r.Name }).Entity
            : await db.ExpenseTypes.FindAsync([id.Value], ct) ?? throw new NotFoundException("Expense type", id);
        type.Name = r.Name.Trim();
        type.IsActive = r.IsActive;
        await db.SaveChangesAsync(ct);
        return new ExpenseTypeDto(type.Id, type.Name, type.IsActive);
    }

    public async Task DeleteTypeAsync(int id, CancellationToken ct)
    {
        var type = await db.ExpenseTypes.FindAsync([id], ct) ?? throw new NotFoundException(nameof(ExpenseType), id);
        var used = await db.Expenses.CountAsync(e => e.ExpenseTypeId == id, ct);
        if (used > 0) throw new BusinessRuleException($"{type.Name} has {used} expense(s). Mark it inactive instead.", "in_use");
        db.ExpenseTypes.Remove(type);
        await SafeDelete.SaveAsync(db, $"{type.Name} is still in use.", ct);
    }

    public async Task<PagedResult<ExpenseDto>> ListAsync(ExpenseQuery query, CancellationToken ct)
    {
        var q = db.Expenses.AsNoTracking();
        if (query.From is not null) q = q.Where(e => e.ExpenseDate >= query.From);
        if (query.To is not null) q = q.Where(e => e.ExpenseDate <= query.To);
        if (query.ExpenseTypeId is not null) q = q.Where(e => e.ExpenseTypeId == query.ExpenseTypeId);
        if (!currentUser.IsManagerOrAdmin) q = q.Where(e => e.CreatedById == currentUser.Id);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(e => (e.PaidTo != null && EF.Functions.ILike(e.PaidTo, s)) || (e.Note != null && EF.Functions.ILike(e.Note, s)));
        }
        return await q.OrderByDescending(e => e.ExpenseDate).ThenByDescending(e => e.Id)
            .Select(e => new ExpenseDto(e.Id, e.ExpenseDate, e.ExpenseTypeId, e.ExpenseType.Name, e.Amount, e.Method, e.PaidTo, e.Note,
                e.ReceiptStorageKey != null, db.Users.Where(u => u.Id == e.CreatedById).Select(u => u.FullName).FirstOrDefault(), e.CreatedAt))
            .ToPagedAsync(query, ct);
    }

    public async Task<ExpenseDto> SaveAsync(int? id, SaveExpenseRequest r, CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        if (!currentUser.IsManagerOrAdmin)
        {
            if (id is not null) throw new ForbiddenException("Only a Manager can edit expenses.");
            if (r.Method != PaymentMethod.Cash) throw new BusinessRuleException("Sellers can only record cash (petty cash) expenses.");
            if (r.Amount > app.Sales.PettyCashLimit)
                throw new BusinessRuleException($"Expenses above LKR {app.Sales.PettyCashLimit:N2} must be recorded by a Manager.");
        }
        if (!await db.ExpenseTypes.AnyAsync(t => t.Id == r.ExpenseTypeId, ct)) throw new BusinessRuleException("Expense type not found.");

        var expense = id is null ? db.Expenses.Add(new Expense()).Entity
            : await db.Expenses.FindAsync([id.Value], ct) ?? throw new NotFoundException("Expense", id);
        expense.ExpenseDate = r.ExpenseDate ?? ShopClock.Today;
        expense.ExpenseTypeId = r.ExpenseTypeId;
        expense.Amount = r.Amount;
        expense.Method = r.Method;
        expense.PaidTo = r.PaidTo;
        expense.Note = r.Note;
        if (id is null && r.Method == PaymentMethod.Cash)
            expense.CashSessionId = await db.CashSessions.Where(s => s.UserId == currentUser.Id && s.ClosedAt == null).Select(s => (int?)s.Id).FirstOrDefaultAsync(ct);
        await db.SaveChangesAsync(ct);
        return (await ListAsync(new ExpenseQuery { PageSize = 500 }, ct)).Items.First(e => e.Id == expense.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var expense = await db.Expenses.FindAsync([id], ct) ?? throw new NotFoundException("Expense", id);
        db.Expenses.Remove(expense);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveReceiptAsync(int id, IFormFile file, CancellationToken ct)
    {
        var expense = await db.Expenses.FindAsync([id], ct) ?? throw new NotFoundException("Expense", id);
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".pdf")) throw new BusinessRuleException("Receipt must be JPG, PNG or PDF.");
        await using var stream = file.OpenReadStream();
        expense.ReceiptStorageKey = await storage.SaveAsync(stream, "expenses", ext, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(Stream, string)?> OpenReceiptAsync(int id, CancellationToken ct)
    {
        var key = await db.Expenses.Where(e => e.Id == id).Select(e => e.ReceiptStorageKey).FirstOrDefaultAsync(ct);
        if (key is null || await storage.OpenAsync(key, ct) is not { } stream) return null;
        return (stream, Path.GetExtension(key) switch { ".png" => "image/png", ".pdf" => "application/pdf", _ => "image/jpeg" });
    }
}

// srs/15 §15.2: cash drawer per user, expected vs counted at day end
public class CashSessionService(AppDbContext db, ICurrentUser currentUser, NotificationService notifications)
{
    public async Task<CashSessionDto?> CurrentAsync(CancellationToken ct)
    {
        var id = await db.CashSessions.Where(s => s.UserId == currentUser.Id && s.ClosedAt == null).Select(s => (int?)s.Id).FirstOrDefaultAsync(ct);
        return id is null ? null : await GetAsync(id.Value, ct);
    }

    public async Task<CashSessionDto> OpenAsync(OpenSessionRequest r, CancellationToken ct)
    {
        var userId = currentUser.RequireId();
        if (await db.CashSessions.AnyAsync(s => s.UserId == userId && s.ClosedAt == null, ct))
            throw new BusinessRuleException("You already have an open cash drawer.");
        var session = new CashSession { UserId = userId, OpeningCash = r.OpeningCash, Notes = r.Notes };
        db.CashSessions.Add(session);
        await db.SaveChangesAsync(ct);
        return await GetAsync(session.Id, ct);
    }

    public async Task<CashSessionDto> AddMovementAsync(int id, CashMovementRequest r, CancellationToken ct)
    {
        var session = await LoadOwnOpenAsync(id, ct);
        db.CashMovements.Add(new CashMovement { CashSessionId = session.Id, Type = r.Type, Amount = r.Amount, Reason = r.Reason });
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<CashSessionDto> CloseAsync(int id, CloseSessionRequest r, CancellationToken ct)
    {
        var session = await LoadOwnOpenAsync(id, ct);
        var summary = await GetAsync(id, ct);
        session.ClosedAt = DateTime.UtcNow;
        session.ExpectedCash = summary.ExpectedCash;
        session.CountedCash = r.Denominations is { Count: > 0 } d ? d.Sum(x => (decimal)x.Key * x.Value) : r.CountedCash;
        session.Difference = session.CountedCash - session.ExpectedCash;
        session.Notes = string.Join(" ", new[] { session.Notes, r.Notes }.Where(n => !string.IsNullOrWhiteSpace(n)));
        await db.SaveChangesAsync(ct);

        var user = await db.Users.Where(u => u.Id == session.UserId).Select(u => u.FullName).FirstAsync(ct);
        await notifications.NotifyRolesAsync([Role.Admin], "DayEnd", $"Cash drawer closed by {user}",
            $"Expected LKR {session.ExpectedCash:N2}, counted LKR {session.CountedCash:N2}, difference LKR {session.Difference:N2}",
            "/expenses/cash", ct);
        return await GetAsync(id, ct);
    }

    public async Task<IReadOnlyList<CashSessionDto>> ListAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var q = db.CashSessions.AsNoTracking();
        if (!currentUser.IsManagerOrAdmin) q = q.Where(s => s.UserId == currentUser.Id);
        if (from is not null) q = q.Where(s => s.OpenedAt >= ShopClock.StartOfDayUtc(from.Value));
        if (to is not null) q = q.Where(s => s.OpenedAt < ShopClock.StartOfDayUtc(to.Value.AddDays(1)));
        var ids = await q.OrderByDescending(s => s.OpenedAt).Take(100).Select(s => s.Id).ToListAsync(ct);
        var result = new List<CashSessionDto>();
        foreach (var id in ids) result.Add(await GetAsync(id, ct));
        return result;
    }

    public async Task<CashSessionDto> GetAsync(int id, CancellationToken ct)
    {
        var s = await db.CashSessions.AsNoTracking().Include(x => x.User).Include(x => x.Movements)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Cash session", id);
        if (!currentUser.IsManagerOrAdmin && s.UserId != currentUser.Id) throw new ForbiddenException("This is another user's cash drawer.");
        var end = s.ClosedAt ?? DateTime.UtcNow;

        var cashSales = await db.SalePayments.Where(p => p.Method == PaymentMethod.Cash && p.Sale.SellerId == s.UserId &&
                                                         p.Sale.Status != SaleStatus.Voided && p.Sale.SaleDate >= s.OpenedAt && p.Sale.SaleDate <= end)
            .SumAsync(p => p.Amount, ct);
        var collections = await db.CustomerPayments.Where(p => p.Method == PaymentMethod.Cash && p.CreatedById == s.UserId &&
                                                               p.Status == RecordStatus.Active && p.PaymentDate >= s.OpenedAt && p.PaymentDate <= end)
            .SumAsync(p => p.Amount, ct);
        var refunds = await db.SalesReturns.Where(r => r.CreatedById == s.UserId && r.ReturnDate >= s.OpenedAt && r.ReturnDate <= end)
            .SumAsync(r => r.CashRefund, ct);
        var expenses = await db.Expenses.Where(e => e.CashSessionId == s.Id).SumAsync(e => e.Amount, ct);
        var cashIn = s.Movements.Where(m => m.Type == CashMovementType.In).Sum(m => m.Amount);
        var cashOut = s.Movements.Where(m => m.Type == CashMovementType.Out).Sum(m => m.Amount);
        var expected = s.OpeningCash + cashSales + collections - refunds - expenses + cashIn - cashOut;

        return new CashSessionDto(s.Id, s.UserId, s.User.FullName, s.OpenedAt, s.OpeningCash, s.ClosedAt, cashSales, collections,
            expenses + refunds, cashIn, cashOut, s.ExpectedCash ?? expected, s.CountedCash, s.Difference, s.Notes,
            s.Movements.OrderBy(m => m.CreatedAt).Select(m => new CashMovementDto(m.Id, m.Type, m.Amount, m.Reason, m.CreatedAt)).ToList());
    }

    private async Task<CashSession> LoadOwnOpenAsync(int id, CancellationToken ct)
    {
        var session = await db.CashSessions.FindAsync([id], ct) ?? throw new NotFoundException("Cash session", id);
        if (session.UserId != currentUser.Id && !currentUser.IsManagerOrAdmin) throw new ForbiddenException("This is another user's cash drawer.");
        if (session.ClosedAt is not null) throw new BusinessRuleException("This cash drawer is already closed.");
        return session;
    }
}
