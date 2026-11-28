using System.Text.Json;
using Anthropic;
using Anthropic.Models.Beta.Messages;

namespace ShopManagement.Api.Features.Purchasing.Ocr;

// Vision LLM provider (srs/08 §8.7): sends the invoice image/PDF to Claude and gets JSON matching OcrSchema
public class ClaudeInvoiceOcrProvider(IConfiguration configuration, ILogger<ClaudeInvoiceOcrProvider> logger) : IInvoiceOcrProvider
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string Instructions = """
        You read photos and scans of supplier invoices for a Sri Lankan vehicle spare parts and Caltex lubricant shop.
        Extract the printed invoice into the JSON schema.

        Rules:
        - Copy every date exactly as printed (e.g. "11/07/2026" or "November 07, 2026"). Do not reorder day and month.
        - Numbers: plain numbers without thousands separators or currency ("291,000.01" -> 291000.01). Use null when not printed.
        - Lines: one entry per invoice item. Lubricant invoices often print pack quantity, a pack unit code (DR = drum,
          CN = can, BT = bottle, PL = pail) and litres on a second row under the description; put them in packQty,
          packUnit and litres. ratePerPack is the price per pack; lineTotal is the printed line amount.
        - supplier is the company that issued the invoice (letterhead / "Supplier's Name"), not the purchaser.
        - ourCustomerCode is the buyer's account code printed by the supplier (e.g. "Customer Code").
        - paymentBoxesTicked: names of payment-mode boxes that are visibly ticked or marked; [] when none are ticked.
        - Ignore handwriting, signatures, rubber stamps (e.g. "ISSUED"), "Checked by"/"Approved by" marks and the
          Sinhala/Tamil delivery stamp block. They are not invoice values.
        - confidence: 0..1 per field for how sure you are the value was read correctly (lower for blurry or overlapped text).
        """;

    public string Name => "Claude";

    public async Task<OcrInvoice> ExtractAsync(byte[] content, string contentType, CancellationToken ct)
    {
        var apiKey = configuration["ANTHROPIC_API_KEY"] ?? configuration["Ocr:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new OcrNotConfiguredException("Invoice OCR is not configured. Set ANTHROPIC_API_KEY in backend/.env, or enter the invoice manually.");

        var client = new AnthropicClient { ApiKey = apiKey };
        var model = configuration["Ocr:Model"] ?? "claude-opus-5-5";
        var effort = configuration["Ocr:Effort"]?.ToLowerInvariant() switch
        {
            "low" => Effort.Low,
            "high" => Effort.High,
            _ => Effort.Medium
        };
        var data = Convert.ToBase64String(content);

        BetaContentBlockParam file = contentType == "application/pdf"
            ? new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = data } }
            : new BetaImageBlockParam
            {
                Source = new BetaBase64ImageSource
                {
                    Data = data,
                    MediaType = contentType switch
                    {
                        "image/png" => MediaType.ImagePng,
                        "image/webp" => MediaType.ImageWebP,
                        _ => MediaType.ImageJpeg
                    }
                }
            };

        var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(OcrSchema.Json)!;
        var response = await client.Beta.Messages.Create(new MessageCreateParams
        {
            Model = model,
            MaxTokens = 16000,
            // Refusal fallback: the server re-serves a declined request on a suitable model
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            System = Instructions,
            OutputConfig = new BetaOutputConfig
            {
                Effort = effort,
                Format = new BetaJsonOutputFormat { Schema = schema }
            },
            Messages =
            [
                new BetaUserMessageParam
                {
                    Content = new List<BetaContentBlockParam> { file, new BetaTextBlockParam { Text = "Extract this supplier invoice." } }
                }
            ]
        }, ct);

        if (response.StopReason == "refusal")
            throw new InvalidOperationException("The OCR service declined to read this image. Enter the invoice manually.");
        if (response.StopReason == "max_tokens")
            throw new InvalidOperationException("The invoice is too long to read in one pass. Split it into pages.");

        var text = string.Concat(response.Content.Select(b => b.TryPickText(out var t) ? t.Text : ""));
        logger.LogInformation("OCR extracted {Chars} chars with {Model} ({Input} in / {Output} out tokens)",
            text.Length, model, response.Usage.InputTokens, response.Usage.OutputTokens);

        return JsonSerializer.Deserialize<OcrInvoice>(text, Json)
               ?? throw new InvalidOperationException("The OCR result could not be read.");
    }
}
