using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Unit = QuestPDF.Infrastructure.Unit;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Purchasing.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Numbering;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Pdf;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Purchasing.Services;

// Purchase requests: pick items and quantities, then send the supplier a branded PDF asking them to supply them
public class PurchaseRequestService(AppDbContext db, NumberSequenceService numbers, SettingsService settings)
{
    public async Task<PagedResult<PurchaseRequestListItem>> ListAsync(PurchaseRequestQuery query, CancellationToken ct)
    {
        var q = db.PurchaseRequests.AsNoTracking().AsQueryable();
        if (query.Status is not null) q = q.Where(r => r.Status == query.Status);
        if (query.SupplierId is not null) q = q.Where(r => r.SupplierId == query.SupplierId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(r => EF.Functions.ILike(r.RequestNo, s) || EF.Functions.ILike(r.Supplier.Name, s) ||
                             r.Lines.Any(l => EF.Functions.ILike(l.ItemName, s) || (l.ItemCode != null && EF.Functions.ILike(l.ItemCode, s))));
        }
        var page = await q.OrderByDescending(r => r.RequestDate).ThenByDescending(r => r.Id)
            .Select(r => new PurchaseRequestListItem(r.Id, r.RequestNo, r.RequestDate, r.SupplierId, r.Supplier.Name, r.NeededBy, r.Status,
                r.Lines.Count, r.Lines.Sum(l => l.Quantity),
                db.Users.Where(u => u.Id == r.CreatedById).Select(u => u.FullName).FirstOrDefault()))
            .ToPagedAsync(query, ct);
        return page;
    }

    public async Task<PurchaseRequestDetail> GetAsync(int id, CancellationToken ct)
    {
        var r = await db.PurchaseRequests.AsNoTracking().Include(x => x.Supplier)
                    .Include(x => x.Lines).ThenInclude(l => l.Product)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Purchase request", id);
        var createdBy = await db.Users.Where(u => u.Id == r.CreatedById).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        return new PurchaseRequestDetail(r.Id, r.RequestNo, r.RequestDate, r.SupplierId, r.Supplier.Name, r.Supplier.Phone, r.Supplier.Email,
            r.NeededBy, r.Status, r.SentAt, r.Notes, createdBy, r.CreatedAt,
            r.Lines.OrderBy(l => l.LineNo).Select(l => new PurchaseRequestLineDto(l.Id, l.LineNo, l.ProductId, l.ProductCatalogItemId, l.ItemName,
                l.ItemCode, l.Quantity, l.Unit, l.Description, l.Product?.StockQuantity)).ToList());
    }

    public async Task<PurchaseRequestDetail> CreateAsync(SavePurchaseRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pr = new PurchaseRequest { RequestNo = await numbers.NextAsync("PurchaseRequest", "PR-", ct: ct) };
        db.PurchaseRequests.Add(pr);
        await ApplyAsync(pr, request, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(pr.Id, ct);
    }

    public async Task<PurchaseRequestDetail> UpdateAsync(int id, SavePurchaseRequest request, CancellationToken ct)
    {
        var pr = await db.PurchaseRequests.Include(r => r.Lines).FirstOrDefaultAsync(r => r.Id == id, ct)
                 ?? throw new NotFoundException("Purchase request", id);
        if (pr.Status != PurchaseRequestStatus.Draft) throw new BusinessRuleException("Only a draft request can be changed.");
        db.RemoveRange(pr.Lines);
        pr.Lines.Clear();
        await ApplyAsync(pr, request, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(pr.Id, ct);
    }

    private async Task ApplyAsync(PurchaseRequest pr, SavePurchaseRequest r, CancellationToken ct)
    {
        if (!await db.Suppliers.AnyAsync(s => s.Id == r.SupplierId, ct)) throw new BusinessRuleException("Choose the supplier.");
        var lines = r.Lines.Where(l => l.Quantity > 0).ToList();
        if (lines.Count == 0) throw new BusinessRuleException("Add at least one item with a quantity.");

        var productIds = lines.Where(l => l.ProductId is not null).Select(l => l.ProductId!.Value).ToList();
        var products = await db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Name, p.Sku, Unit = p.Unit != null ? p.Unit.Symbol : null }).ToDictionaryAsync(p => p.Id, ct);
        var catalogIds = lines.Where(l => l.ProductCatalogItemId is not null).Select(l => l.ProductCatalogItemId!.Value).ToList();
        var listed = await db.ProductCatalog.AsNoTracking().Where(i => catalogIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Name, i.Code }).ToDictionaryAsync(i => i.Id, ct);

        pr.SupplierId = r.SupplierId;
        pr.RequestDate = r.RequestDate ?? ShopClock.Today;
        pr.NeededBy = r.NeededBy;
        pr.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
        var no = 1;
        foreach (var l in lines)
        {
            string name; string? code; string? unit = string.IsNullOrWhiteSpace(l.Unit) ? null : l.Unit.Trim();
            if (l.ProductId is not null)
            {
                var p = products.GetValueOrDefault(l.ProductId.Value) ?? throw new BusinessRuleException($"Line {no}: product not found.");
                (name, code, unit) = (p.Name, p.Sku, unit ?? p.Unit);
            }
            else if (l.ProductCatalogItemId is not null)
            {
                var i = listed.GetValueOrDefault(l.ProductCatalogItemId.Value) ?? throw new BusinessRuleException($"Line {no}: item not found in Product creation.");
                (name, code) = (i.Name, i.Code);
            }
            else
            {
                name = l.ItemName?.Trim() ?? "";
                code = null;
                if (name.Length == 0) throw new BusinessRuleException($"Line {no}: choose a product or type what you need.");
            }
            pr.Lines.Add(new PurchaseRequestLine
            {
                LineNo = no++, ProductId = l.ProductId, ProductCatalogItemId = l.ProductId is null ? l.ProductCatalogItemId : null,
                ItemName = name, ItemCode = code, Quantity = l.Quantity, Unit = unit,
                Description = string.IsNullOrWhiteSpace(l.Description) ? null : l.Description.Trim()
            });
        }
    }

    public async Task<PurchaseRequestDetail> SetStatusAsync(int id, PurchaseRequestStatus status, CancellationToken ct)
    {
        var pr = await db.PurchaseRequests.FindAsync([id], ct) ?? throw new NotFoundException("Purchase request", id);
        if (pr.Status == PurchaseRequestStatus.Cancelled) throw new BusinessRuleException("This request is cancelled.");
        pr.Status = status;
        if (status == PurchaseRequestStatus.Sent) pr.SentAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var pr = await db.PurchaseRequests.FindAsync([id], ct) ?? throw new NotFoundException("Purchase request", id);
        if (pr.Status != PurchaseRequestStatus.Draft) throw new BusinessRuleException("Only a draft request can be deleted — cancel a sent one instead.");
        db.PurchaseRequests.Remove(pr);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(byte[] Pdf, string FileName)> PdfAsync(int id, CancellationToken ct)
    {
        var r = await db.PurchaseRequests.AsNoTracking().Include(x => x.Supplier).Include(x => x.Lines)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Purchase request", id);
        var createdBy = await db.Users.Where(u => u.Id == r.CreatedById).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        var shop = (await settings.GetAsync(ct)).Shop;
        return (Document(shop, r, createdBy), $"{r.RequestNo}.pdf");
    }

    private static string Qty(decimal q) => q == Math.Floor(q) ? q.ToString("N0") : q.ToString("0.###");

    // A4, same letterhead and colours as invoices and reports
    private static byte[] Document(ShopProfile shop, PurchaseRequest r, string? createdBy) =>
        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(14, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontSize(9).FontColor(PdfBrand.Ink));

            page.Header().Element(c => PdfStyles.LetterHead(c, shop));
            if (r.Status == PurchaseRequestStatus.Cancelled)
                page.Foreground().AlignCenter().AlignMiddle().Rotate(-30).Text("CANCELLED").FontSize(70).Bold().FontColor("#B4231833");

            page.Content().PaddingTop(12).Column(col =>
            {
                col.Item().Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("PURCHASE REQUEST").FontSize(20).Bold().FontColor(PdfBrand.NavyDeep).LetterSpacing(0.04f);
                        c.Item().Width(56).Height(2.5f).Background(PdfBrand.Amber);
                        c.Item().PaddingTop(6).Text("Please supply the items below and confirm availability, price and delivery date.")
                            .FontSize(8.5f).FontColor(PdfBrand.Muted);
                    });
                    row.ConstantItem(170).Column(c =>
                    {
                        void Fact(string label, string value) => c.Item().Row(x =>
                        {
                            x.ConstantItem(70).Text(label).FontColor(PdfBrand.Muted);
                            x.RelativeItem().AlignRight().Text(value).SemiBold();
                        });
                        Fact("Request no.", r.RequestNo);
                        Fact("Date", r.RequestDate.ToString("dd MMM yyyy"));
                        if (r.NeededBy is not null) Fact("Needed by", r.NeededBy.Value.ToString("dd MMM yyyy"));
                        if (createdBy is not null) Fact("Requested by", createdBy);
                    });
                });

                // Supplier
                col.Item().PaddingTop(12).Background(PdfBrand.Zebra).BorderLeft(3).BorderColor(PdfBrand.Navy).Padding(8).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("TO").FontSize(6.5f).Bold().FontColor(PdfBrand.Muted).LetterSpacing(0.08f);
                        c.Item().Text(r.Supplier.Name).FontSize(11).Bold().FontColor(PdfBrand.NavyDeep);
                        if (!string.IsNullOrEmpty(r.Supplier.ContactPerson)) c.Item().Text($"Attn: {r.Supplier.ContactPerson}");
                        if (!string.IsNullOrEmpty(r.Supplier.Address)) c.Item().Text(r.Supplier.Address).FontColor(PdfBrand.Muted);
                    });
                    row.ConstantItem(170).AlignRight().Column(c =>
                    {
                        if (!string.IsNullOrEmpty(r.Supplier.Phone)) c.Item().AlignRight().Text($"Tel: {r.Supplier.Phone}");
                        if (!string.IsNullOrEmpty(r.Supplier.Email)) c.Item().AlignRight().Text(r.Supplier.Email);
                        if (!string.IsNullOrEmpty(r.Supplier.OurCustomerCode)) c.Item().AlignRight().Text($"Our account: {r.Supplier.OurCustomerCode}").FontColor(PdfBrand.Muted);
                    });
                });

                // Items
                col.Item().PaddingTop(12).Table(table =>
                {
                    table.ColumnsDefinition(c => { c.ConstantColumn(22); c.RelativeColumn(6); c.RelativeColumn(1.6f); c.RelativeColumn(1.4f); c.RelativeColumn(4); });
                    table.Header(h =>
                    {
                        void Head(string text, bool right = false)
                        {
                            var cell = h.Cell().Background(PdfBrand.Navy).PaddingVertical(5).PaddingHorizontal(4);
                            (right ? cell.AlignRight() : cell.AlignLeft()).Text(text).FontSize(8).Bold().FontColor(Colors.White);
                        }
                        Head("#"); Head("Item"); Head("Quantity", true); Head("Unit"); Head("Description / notes");
                    });
                    var lines = r.Lines.OrderBy(l => l.LineNo).ToList();
                    for (var n = 0; n < lines.Count; n++)
                    {
                        var l = lines[n];
                        var bg = n % 2 == 1 ? PdfBrand.Zebra : "#FFFFFF";
                        IContainer Cell() => table.Cell().Background(bg).BorderBottom(0.4f).BorderColor(PdfBrand.Line).PaddingVertical(5).PaddingHorizontal(4);
                        Cell().Text((n + 1).ToString()).FontColor(PdfBrand.Muted);
                        Cell().Column(c =>
                        {
                            c.Item().Text(l.ItemName).SemiBold();
                            if (!string.IsNullOrEmpty(l.ItemCode)) c.Item().Text(l.ItemCode).FontSize(7).FontColor(PdfBrand.Muted);
                        });
                        Cell().AlignRight().Text(Qty(l.Quantity)).Bold();
                        Cell().Text(l.Unit ?? "—").FontColor(PdfBrand.Muted);
                        Cell().Text(l.Description ?? "").FontColor(PdfBrand.Ink);
                    }
                    table.Cell().ColumnSpan(2).Background(PdfBrand.AmberSoft).BorderTop(1).BorderColor(PdfBrand.Amber).PaddingVertical(5).PaddingHorizontal(4)
                        .Text($"{lines.Count} item{(lines.Count == 1 ? "" : "s")}").Bold();
                    table.Cell().Background(PdfBrand.AmberSoft).BorderTop(1).BorderColor(PdfBrand.Amber).PaddingVertical(5).PaddingHorizontal(4)
                        .AlignRight().Text(Qty(lines.Sum(l => l.Quantity))).Bold();
                    table.Cell().ColumnSpan(2).Background(PdfBrand.AmberSoft).BorderTop(1).BorderColor(PdfBrand.Amber);
                });

                if (!string.IsNullOrEmpty(r.Notes))
                    col.Item().PaddingTop(12).Background(PdfBrand.AmberSoft).BorderLeft(3).BorderColor(PdfBrand.Amber).Padding(8).Text(t =>
                    {
                        t.Span("Notes  ").Bold().FontColor(PdfBrand.NavyDeep);
                        t.Span(r.Notes);
                    });

                col.Item().PaddingTop(40).Row(row =>
                {
                    row.RelativeItem().PaddingHorizontal(12).Column(c =>
                    {
                        c.Item().LineHorizontal(0.6f).LineColor(PdfBrand.Muted);
                        c.Item().AlignCenter().Text(createdBy is null ? "Requested by" : $"Requested by — {createdBy}").FontSize(8).FontColor(PdfBrand.Muted);
                    });
                    row.RelativeItem().PaddingHorizontal(12).Column(c =>
                    {
                        c.Item().LineHorizontal(0.6f).LineColor(PdfBrand.Muted);
                        c.Item().AlignCenter().Text("Supplier confirmation").FontSize(8).FontColor(PdfBrand.Muted);
                    });
                });
            });

            page.Footer().Element(c => PdfStyles.Footer(c, shop, $"Purchase request {r.RequestNo}"));
        })).GeneratePdf();
}
