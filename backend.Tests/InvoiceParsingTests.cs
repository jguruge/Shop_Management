using ShopManagement.Api.Features.Purchasing.Ocr;

namespace ShopManagement.Api.Tests;

public class InvoiceParsingTests
{
    private static readonly DateOnly Today = new(2026, 11, 11);

    [Fact]
    public void Sbd_invoice_date_is_month_first_when_due_date_is_written_out()
    {
        // IMG_8334: "Date of Invoice: 11/07/2026" next to "Invoice Due Date: November 07, 2026"
        var due = InvoiceParsing.ParseDate("November 07, 2026", "dd/MM/yyyy", [], Today);
        var invoice = InvoiceParsing.ParseDate("11/07/2026", "dd/MM/yyyy", [due.Value!.Value], Today);

        Assert.Equal(new DateOnly(2026, 11, 7), due.Value);
        Assert.Equal(new DateOnly(2026, 11, 7), invoice.Value);
        Assert.False(invoice.Ambiguous);
    }

    [Fact]
    public void Ambiguous_date_uses_supplier_format_and_is_flagged()
    {
        var result = InvoiceParsing.ParseDate("03/04/2026", "MM/dd/yyyy", [], Today);
        Assert.Equal(new DateOnly(2026, 3, 4), result.Value);
        Assert.True(result.Ambiguous);
        Assert.NotNull(result.Note);
    }

    [Fact]
    public void Future_reading_of_ambiguous_date_is_swapped()
    {
        var result = InvoiceParsing.ParseDate("10/12/2026", "dd/MM/yyyy", [], Today);
        // 10 Dec 2026 is in the future, 12 Oct 2026 is not
        Assert.Equal(new DateOnly(2026, 10, 12), result.Value);
    }

    [Theory]
    [InlineData("31/01/2026", "MM/dd/yyyy", 2026, 1, 31)]
    [InlineData("2026-11-07", "dd/MM/yyyy", 2026, 11, 7)]
    [InlineData("7-Nov-26", "dd/MM/yyyy", 2026, 11, 7)]
    [InlineData("07.11.26", "dd/MM/yyyy", 2026, 11, 7)]
    public void Unambiguous_dates(string text, string format, int y, int m, int d) =>
        Assert.Equal(new DateOnly(y, m, d), InvoiceParsing.ParseDate(text, format, [], Today).Value);

    [Theory]
    [InlineData("TWO HUNDRED NINETY ONE THOUSAND ONLY", 291000)]
    [InlineData("Rupees One Lakh Twenty Five Thousand and Fifty Only", 125050)]
    [InlineData("Five Thousand Rupees and Cents Fifty Only", 5000.50)]
    [InlineData("One Million Two Hundred Thousand", 1200000)]
    public void Amount_in_words(string words, double expected) =>
        Assert.Equal((decimal)expected, InvoiceParsing.WordsToAmount(words));

    [Fact]
    public void Unknown_words_return_null() => Assert.Null(InvoiceParsing.WordsToAmount("Paid by cheque"));

    [Theory]
    [InlineData("Lanka Super DS SAE 15W-40 (210LM)", 210)]
    [InlineData("Havoline ProDS 5W-30 4L", 4)]
    [InlineData("Delo 400 5 Ltr", 5)]
    public void Litres_in_description(string description, double litres) =>
        Assert.Equal((decimal)litres, InvoiceParsing.LitresInDescription(description));

    [Fact]
    public void Pack_codes_map_to_names()
    {
        Assert.Equal("Drum", InvoiceParsing.PackUnitName("DR"));
        Assert.Equal("Can", InvoiceParsing.PackUnitName("cn"));
    }

    [Fact]
    public void Description_similarity_ignores_pack_code()
    {
        var score = InvoiceParsing.Similarity("Lanka Super DS SAE 15W-40 (210LM)", "Lanka Super DS 15W-40 (loose)");
        Assert.True(score >= 0.6, $"score {score}");
    }
}
