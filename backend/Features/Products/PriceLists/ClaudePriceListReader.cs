using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Products.PriceLists;

public class PriceListAgentNotConfiguredException(string message) : Exception(message);

// AI agent: Claude reads a filter maker's price list PDF in any layout and returns every filter as JSON
public class ClaudePriceListReader(IConfiguration configuration, ILogger<ClaudePriceListReader> logger) : IPriceListReader
{
    public string Name => "AI agent (Claude)";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
    private string? ApiKey => configuration["ANTHROPIC_API_KEY"] ?? configuration["Ocr:ApiKey"];

    private const string Instructions = """
        You read filter price lists from Sri Lankan auto-parts distributors (for example the Sakura list from
        Serendib International). Return every filter line in the document as JSON matching the schema.

        Rules:
        - One item per printed filter line, on every page. Do not skip, merge or invent lines.
        - kind comes from the section heading: Oil, Fuel, Air, Cabin (aircon / A/C filters), Hydraulic,
          FuelWater (fuel water separators) or Other (power steering, blow-by, oil-air separators).
          Skip anything that is not a filter (e.g. radiator coolant).
        - make is the vehicle-make heading the line sits under, written as printed in Title Case
          (e.g. "Toyota", "Isuzu / Hino", "Mitsubishi"). Use "Various Makes" for sections with no make heading.
        - partNo is the distributor's part number column (e.g. "SC-101"); makerNo is the maker's own number
          (e.g. "C-1121"), or null. crossRef is any extra code printed beside the applications, e.g. "(F-193)" -> "F-193".
        - applications: the vehicle text exactly as printed, joined into one line when it wraps.
        - price: the price as a plain number without commas or currency ("1,620" -> 1620); null when shown as "-".
        - edition: the date the list applies from, as printed (e.g. "25 April 2024"), or null.
        """;

    private const string Schema = """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["edition", "items"],
          "properties": {
            "edition": { "type": ["string", "null"] },
            "items": {
              "type": "array",
              "items": {
                "type": "object",
                "additionalProperties": false,
                "required": ["kind", "make", "partNo", "makerNo", "crossRef", "applications", "price"],
                "properties": {
                  "kind": { "type": "string", "enum": ["Oil", "Fuel", "Air", "Cabin", "Hydraulic", "FuelWater", "Other"] },
                  "make": { "type": "string" },
                  "partNo": { "type": "string" },
                  "makerNo": { "type": ["string", "null"] },
                  "crossRef": { "type": ["string", "null"] },
                  "applications": { "type": "string" },
                  "price": { "type": ["number", "null"] }
                }
              }
            }
          }
        }
        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private record AgentResult(string? Edition, List<PriceListRow> Items);

    public async Task<PriceListReadResult> ReadAsync(byte[] pdf, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new PriceListAgentNotConfiguredException("The AI agent is not set up. Add ANTHROPIC_API_KEY to backend/.env to read any price-list layout.");

        var client = new AnthropicClient { ApiKey = ApiKey };
        var model = configuration["PriceLists:Model"] ?? configuration["Ocr:Model"] ?? "claude-opus-5-5";
        var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Schema)!;
        var parameters = new MessageCreateParams
        {
            Model = model,
            // A full list is ~500 lines; stream so the long answer doesn't time out
            MaxTokens = 64000,
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            System = Instructions,
            OutputConfig = new BetaOutputConfig { Effort = Effort.Medium, Format = new BetaJsonOutputFormat { Schema = schema } },
            Messages =
            [
                new BetaUserMessageParam
                {
                    Content = new List<BetaContentBlockParam>
                    {
                        new BetaRequestDocumentBlock { Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(pdf) } },
                        new BetaTextBlockParam { Text = "Extract every filter line from this price list." }
                    }
                }
            ]
        };

        var text = new StringBuilder();
        string? stopReason = null;
        await foreach (var e in client.Beta.Messages.CreateStreaming(parameters, ct))
        {
            if (e.TryPickContentBlockDelta(out var block) && block.Delta.TryPickText(out var t)) text.Append(t.Text);
            // "max_tokens" / "MaxTokens" → "maxtokens"
            else if (e.TryPickDelta(out var message) && message.Delta.StopReason is { } reason) stopReason = reason.ToString()?.Replace("_", "").ToLowerInvariant();
        }

        if (stopReason == "refusal")
            throw new InvalidOperationException("The AI agent declined to read this file.");
        if (stopReason == "maxtokens")
            throw new InvalidOperationException("The price list is too long for one pass. Upload it in parts (e.g. a few pages at a time).");

        logger.LogInformation("Price list agent returned {Chars} chars with {Model}", text.Length, model);
        var result = JsonSerializer.Deserialize<AgentResult>(text.ToString(), Json)
                     ?? throw new InvalidOperationException("The AI agent's answer could not be read.");
        var rows = result.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.PartNo))
            .Select(i => i with { PartNo = i.PartNo.Trim(), Make = SakuraPriceListReader.NiceMake(i.Make), Applications = i.Applications.Trim() })
            .ToList();
        return new PriceListReadResult(Name, result.Edition, rows);
    }
}
