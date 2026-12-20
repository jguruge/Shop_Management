using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ShopManagement.Api.Domain;
using Unit = QuestPDF.Infrastructure.Unit;
using ShopManagement.Api.Features.Receivables.DTOs;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Sales.DTOs;
using ShopManagement.Api.Features.Shared.Pdf;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Sales.Services;

// FR-SL-20..23 and FR-CR-13: 80 mm thermal slip and A5 invoice, both carrying the shop logo
public class ReceiptService(SalesService sales, ReceivablesService receivables, SettingsService settings)
{
    public async Task<byte[]> SaleReceiptAsync(int saleId, string format, CancellationToken ct)
    {
        var shop = (await settings.GetAsync(ct)).Shop;
        var s = await sales.GetAsync(saleId, ct);
        return format is "a4" or "a5" ? Invoice(shop, s) : Thermal(shop, s);
    }

    private static string Method(PaymentMethod m) => m switch { PaymentMethod.BankTransfer => "Bank transfer", _ => m.ToString() };
    // Customer payments received after the sale and applied to this bill
    private static decimal LaterPayments(SaleDetail s) => Math.Max(0, s.PaidAmount - s.Payments.Sum(p => p.Amount));

    // Paid in full at the till or later, and still a real sale
    private static bool FullyPaid(SaleDetail s) =>
        s.Total > 0 && s.BalanceAmount <= 0 && !s.IsFreeOfCharge && s.Status is SaleStatus.Completed or SaleStatus.PartiallyReturned;

    private static string Qty(SaleItemDto i) => $"{i.Quantity:0.###} {i.UnitLabel ?? i.UnitSymbol}".Trim();
    private static string Stamp(SaleDetail s) =>
        s.Status == SaleStatus.Voided ? "VOIDED" : s.IsFreeOfCharge ? "FREE OF CHARGE" : s.Status == SaleStatus.Returned ? "RETURNED" : "";

    // ---------- 80 mm thermal slip (prints in black and white) ----------

    private static byte[] Thermal(ShopProfile shop, SaleDetail s) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.ContinuousSize(80, Unit.Millimetre);
            page.Margin(4, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontSize(8).FontColor(Colors.Black));
            // Below the logo, centred on the bill
            if (FullyPaid(s))
                page.Background().PaddingTop(30, Unit.Millimetre).AlignCenter().AlignMiddle().Width(58, Unit.Millimetre).Image(PdfBrand.PaidStamp).FitWidth();
            page.Content().Column(col =>
            {
                ThermalHeader(col, shop);
                col.Item().PaddingTop(5).Background(Colors.Black).PaddingVertical(2).AlignCenter()
                    .Text(s.BalanceAmount > 0 ? "CREDIT INVOICE" : "CASH INVOICE").FontSize(9).Bold().FontColor(Colors.White).LetterSpacing(0.08f);

                col.Item().PaddingTop(4).Element(c => Meta(c, [
                    ("Invoice", s.SaleNo), ("Date", $"{ShopClock.ToLocal(s.SaleDate):dd MMM yyyy  HH:mm}"), ("Cashier", s.Seller),
                    .. s.CustomerName is null ? Array.Empty<(string, string)>() : [("Customer", s.CustomerName), ("Mobile", s.CustomerMobile ?? "")],
                    .. s.VehicleNo is null ? Array.Empty<(string, string)>() : [("Vehicle", s.VehicleNo)]
                ]));
                var stamp = Stamp(s);
                if (stamp.Length > 0)
                    col.Item().PaddingTop(4).Border(1).PaddingVertical(2).AlignCenter()
                        .Text(s.IsFreeOfCharge && s.ApprovedBy is not null ? $"*** {stamp} — approved by {s.ApprovedBy} ***" : $"*** {stamp} ***").Bold();
                Dashed(col);

                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.RelativeColumn(); c.ConstantColumn(54); });
                    table.Header(h =>
                    {
                        h.Cell().PaddingBottom(2).Text("ITEM").FontSize(7).Bold();
                        h.Cell().PaddingBottom(2).AlignRight().Text("AMOUNT").FontSize(7).Bold();
                    });
                    foreach (var i in s.Items)
                    {
                        table.Cell().PaddingTop(3).Text(i.ProductName).SemiBold();
                        table.Cell().PaddingTop(3).AlignRight().Text(PdfStyles.Money(i.LineTotal)).SemiBold();
                        table.Cell().ColumnSpan(2).Text(t =>
                        {
                            t.DefaultTextStyle(x => x.FontSize(7).FontColor(Colors.Grey.Darken3));
                            t.Span($"{Qty(i)} × {PdfStyles.Money(i.UnitPrice)}");
                            if (i.Discount > 0) t.Span($"   less {PdfStyles.Money(i.Discount)}");
                        });
                    }
                });
                Dashed(col);

                void Row(string label, decimal value, bool strong = false)
                {
                    col.Item().PaddingVertical(1).Row(r =>
                    {
                        var left = r.RelativeItem().Text(label);
                        var right = r.RelativeItem().AlignRight().Text(PdfStyles.Money(value));
                        if (strong) { left.Bold(); right.Bold(); }
                    });
                }

                col.Item().Text($"{s.Items.Count} item{(s.Items.Count == 1 ? "" : "s")}").FontSize(7).FontColor(Colors.Grey.Darken2);
                Row("Subtotal", s.Subtotal);
                if (s.Discount > 0) Row("Bill discount", -s.Discount);
                col.Item().PaddingTop(3).Border(1.2f).PaddingVertical(4).PaddingHorizontal(5).Row(r =>
                {
                    r.RelativeItem().Text("TOTAL  LKR").FontSize(10).Bold();
                    r.RelativeItem().AlignRight().Text(PdfStyles.Money(s.Total)).FontSize(12).Bold();
                });
                col.Item().Height(3);
                foreach (var p in s.Payments) Row($"Paid — {Method(p.Method)}{(p.ChequeNo is null ? "" : $" #{p.ChequeNo}")}", p.Amount);
                if (LaterPayments(s) > 0) Row("Paid later", LaterPayments(s));
                if (s.ReturnedAmount > 0) Row("Returned", -s.ReturnedAmount);
                if (s.BalanceAmount > 0)
                {
                    col.Item().PaddingTop(2).Background(Colors.Black).PaddingVertical(3).PaddingHorizontal(5).Row(r =>
                    {
                        r.RelativeItem().Text("BALANCE DUE").Bold().FontColor(Colors.White);
                        r.RelativeItem().AlignRight().Text(PdfStyles.Money(s.BalanceAmount)).Bold().FontColor(Colors.White);
                    });
                    if (s.DueDate is not null) col.Item().PaddingTop(1).AlignRight().Text($"Please settle by {s.DueDate:dd MMM yyyy}").FontSize(7);
                }
                if (s.CustomerOutstanding is > 0)
                    col.Item().PaddingTop(3).Text($"Your total outstanding: LKR {PdfStyles.Money(s.CustomerOutstanding.Value)}").Bold();
                if (!string.IsNullOrWhiteSpace(s.Notes))
                    col.Item().PaddingTop(4).BorderLeft(2).PaddingLeft(4).Text(t => { t.Span("Note: ").Bold(); t.Span(s.Notes); });

                Dashed(col);
                col.Item().AlignCenter().Text(shop.ReceiptFooter).FontSize(7).Italic();
            });
        })).GeneratePdf();

    private static void ThermalHeader(ColumnDescriptor col, ShopProfile shop)
    {
        col.Item().AlignCenter().Width(70, Unit.Millimetre).Image(PdfBrand.Logo).FitWidth();
        if (!string.IsNullOrEmpty(shop.Address)) col.Item().PaddingTop(2).AlignCenter().Text(shop.Address).FontSize(7);
        var contact = string.Join("  ·  ", new[] { shop.Phone is null ? null : $"Tel: {shop.Phone}", shop.Email }.Where(x => !string.IsNullOrEmpty(x)));
        if (contact.Length > 0) col.Item().AlignCenter().Text(contact).FontSize(7);
        if (!string.IsNullOrEmpty(shop.VatNo)) col.Item().AlignCenter().Text($"VAT No: {shop.VatNo}").FontSize(7);
    }

    private static void Meta(IContainer container, IReadOnlyList<(string Label, string Value)> rows) =>
        container.Column(c =>
        {
            foreach (var (label, value) in rows)
                c.Item().Row(r =>
                {
                    r.ConstantItem(46).Text(label).FontColor(Colors.Grey.Darken2);
                    r.RelativeItem().Text(value).SemiBold();
                });
        });

    private static void Dashed(ColumnDescriptor col) =>
        col.Item().PaddingVertical(5).LineHorizontal(0.6f).LineColor(Colors.Grey.Darken1).LineDashPattern([3f, 2f]);

    // ---------- A5 invoice ----------

    private static byte[] Invoice(ShopProfile shop, SaleDetail s)
    {
        // Keep the existing page size and tighten the layout as the item count grows.
        var compact = s.Items.Count > 12;
        var dense = s.Items.Count > 22;
        var itemFont = dense ? 6.5f : compact ? 7.2f : 8f;
        var rowPadding = dense ? 1f : compact ? 2f : 4f;
        return
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A5);
            page.Margin(10, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontSize(itemFont).FontColor(PdfBrand.Ink));

            page.Header().Element(c => PdfStyles.LetterHead(c, shop, compact: true));
            if (FullyPaid(s)) page.Background().AlignCenter().AlignMiddle().Width(80, Unit.Millimetre).Image(PdfBrand.PaidStamp).FitWidth();

            page.Content().PaddingTop(compact ? 5 : 10).Column(col =>
            {
                // Title and invoice facts
                col.Item().Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("INVOICE").FontSize(20).Bold().FontColor(PdfBrand.NavyDeep).LetterSpacing(0.05f);
                        c.Item().Width(42).Height(2.5f).Background(PdfBrand.Amber);
                        var stamp = Stamp(s);
                        if (stamp.Length > 0)
                            c.Item().PaddingTop(5).Element(e => e.Border(1.2f).BorderColor(stamp == "FREE OF CHARGE" ? PdfBrand.Navy : PdfBrand.Danger)
                                .PaddingVertical(2).PaddingHorizontal(6)
                                .Text(s.IsFreeOfCharge && s.ApprovedBy is not null ? $"{stamp} · approved by {s.ApprovedBy}" : stamp)
                                .FontSize(8).Bold().FontColor(stamp == "FREE OF CHARGE" ? PdfBrand.Navy : PdfBrand.Danger));
                    });
                    row.ConstantItem(150).Column(c =>
                    {
                        void Fact(string label, string value) => c.Item().Row(r =>
                        {
                            r.ConstantItem(58).Text(label).FontColor(PdfBrand.Muted);
                            r.RelativeItem().AlignRight().Text(value).SemiBold();
                        });
                        Fact("Invoice no.", s.SaleNo);
                        Fact("Date", ShopClock.ToLocal(s.SaleDate).ToString("dd MMM yyyy, HH:mm"));
                        Fact("Served by", s.Seller);
                        Fact("Payment", s.IsFreeOfCharge ? "Free of charge" : s.BalanceAmount <= 0 ? "Paid in full" : s.PaidAmount > 0 ? "Part paid" : "Credit");
                        if (s.DueDate is not null && s.BalanceAmount > 0) Fact("Due date", s.DueDate.Value.ToString("dd MMM yyyy"));
                    });
                });

                // Bill to
                col.Item().PaddingTop(compact ? 4 : 10).Background(PdfBrand.Zebra).BorderLeft(3).BorderColor(PdfBrand.Navy).Padding(compact ? 4 : 7).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("BILL TO").FontSize(6.5f).Bold().FontColor(PdfBrand.Muted).LetterSpacing(0.08f);
                        c.Item().Text(s.CustomerName ?? "Walk-in customer").FontSize(10).Bold().FontColor(PdfBrand.NavyDeep);
                        if (s.CustomerMobile is not null) c.Item().Text(s.CustomerMobile).FontColor(PdfBrand.Muted);
                    });
                    if (s.VehicleNo is not null)
                        row.ConstantItem(110).AlignRight().Column(c =>
                        {
                            c.Item().AlignRight().Text("VEHICLE").FontSize(6.5f).Bold().FontColor(PdfBrand.Muted).LetterSpacing(0.08f);
                            c.Item().AlignRight().Text(s.VehicleNo).FontSize(10).Bold().FontColor(PdfBrand.NavyDeep);
                        });
                });

                // Items
                col.Item().PaddingTop(compact ? 4 : 10).Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(16); c.RelativeColumn(5); c.RelativeColumn(1.6f); c.RelativeColumn(2); c.RelativeColumn(1.6f); c.RelativeColumn(2.2f);
                    });
                    table.Header(h =>
                    {
                        void Head(string text, bool right = false)
                        {
                            var cell = h.Cell().Background(PdfBrand.Navy).PaddingVertical(4).PaddingHorizontal(3);
                            (right ? cell.AlignRight() : cell.AlignLeft()).Text(text).FontSize(7).Bold().FontColor(Colors.White);
                        }
                        Head("#"); Head("Description"); Head("Qty", true); Head("Unit price", true); Head("Disc.", true); Head("Amount", true);
                    });
                    for (var n = 0; n < s.Items.Count; n++)
                    {
                        var i = s.Items[n];
                        var bg = n % 2 == 1 ? PdfBrand.Zebra : "#FFFFFF";
                        IContainer Cell() => table.Cell().Background(bg).BorderBottom(0.4f).BorderColor(PdfBrand.Line).PaddingVertical(rowPadding).PaddingHorizontal(3);
                        Cell().Text((n + 1).ToString()).FontColor(PdfBrand.Muted);
                        Cell().Column(c =>
                        {
                            c.Item().Text(i.ProductName).SemiBold();
                            if (compact)
                                c.Item().Text(i.Sku).FontSize(dense ? 5.5f : 6f).FontColor(PdfBrand.Muted);
                            else
                                c.Item().Text(i.Sku).FontSize(6.5f).FontColor(PdfBrand.Muted);
                        });
                        Cell().AlignRight().Text(Qty(i));
                        Cell().AlignRight().Text(PdfStyles.Money(i.UnitPrice));
                        Cell().AlignRight().Text(i.Discount > 0 ? PdfStyles.Money(i.Discount) : "—").FontColor(i.Discount > 0 ? PdfBrand.Ink : PdfBrand.Muted);
                        Cell().AlignRight().Text(PdfStyles.Money(i.LineTotal)).SemiBold();
                    }
                });

                // Notes and payments on the left, totals on the right
                col.Item().PaddingTop(compact ? 5 : 10).Row(row =>
                {
                    row.RelativeItem().PaddingRight(10).Column(c =>
                    {
                        if (s.Payments.Count > 0 || LaterPayments(s) > 0)
                        {
                            c.Item().Text("PAYMENTS").FontSize(6.5f).Bold().FontColor(PdfBrand.Muted).LetterSpacing(0.08f);
                            foreach (var p in s.Payments)
                                c.Item().PaddingTop(1).Row(r =>
                                {
                                    r.RelativeItem().Text($"{Method(p.Method)}{(p.ChequeNo is null ? "" : $" #{p.ChequeNo}")}{(p.Reference is null ? "" : $" · {p.Reference}")}");
                                    r.ConstantItem(60).AlignRight().Text(PdfStyles.Money(p.Amount));
                                });
                            if (LaterPayments(s) > 0)
                                c.Item().PaddingTop(1).Row(r =>
                                {
                                    r.RelativeItem().Text("Paid later (customer payments)");
                                    r.ConstantItem(60).AlignRight().Text(PdfStyles.Money(LaterPayments(s)));
                                });
                        }
                        if (!string.IsNullOrWhiteSpace(s.Notes))
                            c.Item().PaddingTop(6).Background(PdfBrand.AmberSoft).BorderLeft(2).BorderColor(PdfBrand.Amber).Padding(5)
                                .Text(t => { t.Span("Note  ").Bold().FontColor(PdfBrand.Navy); t.Span(s.Notes); });
                        if (s.CustomerOutstanding is > 0)
                            c.Item().PaddingTop(6).Text($"Total outstanding on your account: LKR {PdfStyles.Money(s.CustomerOutstanding.Value)}")
                                .FontSize(7.5f).SemiBold().FontColor(PdfBrand.Navy);
                    });
                    row.ConstantItem(165).Column(c =>
                    {
                        void Line(string label, decimal value)
                        {
                            c.Item().PaddingVertical(1.5f).Row(r =>
                            {
                                r.RelativeItem().Text(label).FontColor(PdfBrand.Muted);
                                r.RelativeItem().AlignRight().Text(PdfStyles.Money(value));
                            });
                        }
                        Line("Subtotal", s.Subtotal);
                        if (s.Discount > 0) Line("Bill discount", -s.Discount);
                        c.Item().PaddingTop(3).Background(PdfBrand.Navy).PaddingVertical(5).PaddingHorizontal(6).Row(r =>
                        {
                            r.RelativeItem().AlignMiddle().Text("TOTAL (LKR)").FontSize(8).Bold().FontColor(Colors.White);
                            r.RelativeItem().AlignRight().Text(PdfStyles.Money(s.Total)).FontSize(12).Bold().FontColor(Colors.White);
                        });
                        Line("Paid to date", s.PaidAmount);
                        if (s.ReturnedAmount > 0) Line("Returned", -s.ReturnedAmount);
                        if (s.BalanceAmount > 0)
                            c.Item().PaddingTop(2).Background(PdfBrand.AmberSoft).Border(1).BorderColor(PdfBrand.Amber).PaddingVertical(4).PaddingHorizontal(6).Row(r =>
                            {
                                r.RelativeItem().Text("BALANCE DUE").Bold().FontColor(PdfBrand.NavyDeep);
                                r.RelativeItem().AlignRight().Text(PdfStyles.Money(s.BalanceAmount)).FontSize(10).Bold().FontColor(PdfBrand.NavyDeep);
                            });
                    });
                });

                // Signatures
                col.Item().PaddingTop(compact ? 12 : 26).Row(row =>
                {
                    void Sign(string label) => row.RelativeItem().PaddingHorizontal(10).Column(c =>
                    {
                        c.Item().Height(0.6f).Background(PdfBrand.Muted);
                        c.Item().PaddingTop(2).AlignCenter().Text(label).FontSize(7).FontColor(PdfBrand.Muted);
                    });
                    Sign("Issued by");
                    Sign("Customer signature");
                });
            });

            page.Footer().Column(col =>
            {
                col.Item().Background(PdfBrand.Navy).PaddingVertical(5).PaddingHorizontal(8).Row(r =>
                {
                    r.RelativeItem().AlignMiddle().Text(shop.ReceiptFooter).FontSize(7).FontColor(Colors.White);
                    if (!string.IsNullOrEmpty(shop.Phone))
                        r.ConstantItem(100).AlignRight().AlignMiddle().Text($"Tel {shop.Phone}").FontSize(8).Bold().FontColor(PdfBrand.Amber);
                });
                col.Item().Height(2).Background(PdfBrand.Amber);
            });
        })).GeneratePdf();
    }

    // ---------- Customer payment receipt (80 mm) ----------

    public async Task<byte[]> PaymentReceiptAsync(int paymentId, CancellationToken ct)
    {
        var shop = (await settings.GetAsync(ct)).Shop;
        PaymentDto p = await receivables.GetPaymentAsync(paymentId, ct);
        return Document.Create(doc => doc.Page(page =>
        {
            page.ContinuousSize(80, Unit.Millimetre);
            page.Margin(4, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontSize(8).FontColor(Colors.Black));
            page.Content().Column(col =>
            {
                ThermalHeader(col, shop);
                col.Item().PaddingTop(5).Background(Colors.Black).PaddingVertical(2).AlignCenter()
                    .Text("PAYMENT RECEIPT").FontSize(9).Bold().FontColor(Colors.White).LetterSpacing(0.08f);
                col.Item().PaddingTop(4).Element(c => Meta(c, [
                    ("Receipt", p.ReceiptNo), ("Date", $"{ShopClock.ToLocal(p.PaymentDate):dd MMM yyyy  HH:mm}"), ("Customer", p.CustomerName),
                    ("Method", $"{Method(p.Method)}{(p.ChequeNo is null ? "" : $" #{p.ChequeNo}")}"),
                    .. p.ReceivedBy is null ? Array.Empty<(string, string)>() : [("Received by", p.ReceivedBy)]
                ]));
                if (p.Status == RecordStatus.Reversed)
                    col.Item().PaddingTop(4).Border(1).PaddingVertical(2).AlignCenter().Text($"*** REVERSED: {p.ReverseReason} ***").Bold();
                Dashed(col);
                col.Item().Text("APPLIED TO").FontSize(7).Bold();
                foreach (var a in p.Allocations)
                    col.Item().PaddingTop(1).Row(r => { r.RelativeItem().Text(a.SaleNo); r.RelativeItem().AlignRight().Text(PdfStyles.Money(a.Amount)); });
                if (p.UnallocatedAmount > 0)
                    col.Item().PaddingTop(1).Row(r => { r.RelativeItem().Text("Kept as advance"); r.RelativeItem().AlignRight().Text(PdfStyles.Money(p.UnallocatedAmount)); });
                col.Item().PaddingTop(5).Border(1.2f).PaddingVertical(4).PaddingHorizontal(5).Row(r =>
                {
                    r.RelativeItem().Text("AMOUNT PAID  LKR").FontSize(9).Bold();
                    r.RelativeItem().AlignRight().Text(PdfStyles.Money(p.Amount)).FontSize(12).Bold();
                });
                col.Item().PaddingTop(3).Row(r => { r.RelativeItem().Text("Remaining balance"); r.RelativeItem().AlignRight().Text(PdfStyles.Money(p.BalanceAfter)).Bold(); });
                Dashed(col);
                col.Item().AlignCenter().Text("Thank you for your payment!").FontSize(7).Italic();
            });
        })).GeneratePdf();
    }
}
