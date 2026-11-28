namespace ShopManagement.Api.Domain;

public enum FilterKind { Oil, Fuel, Air, Cabin, Hydraulic, FuelWater, Other }

// One line of a filter maker's price list: its codes and the vehicles it fits (e.g. Sakura SC-101 / C-1121)
public class FilterCatalogItem : BaseEntity
{
    public required string Brand { get; set; }
    public FilterKind Kind { get; set; }
    // Distributor's part number, e.g. SC-101
    public required string PartNo { get; set; }
    // Maker's own number, e.g. C-1121
    public string? MakerNo { get; set; }
    public string? CrossReference { get; set; }
    // Make heading in the list, e.g. "Toyota" or "Isuzu / Hino"
    public required string MakeGroup { get; set; }
    public required string Applications { get; set; }
    public decimal? ListPrice { get; set; }
    public required string Source { get; set; }
}

public enum PriceListImportStatus { Reading, Ready, Applied, Failed, Discarded }

// An uploaded price list PDF: read in the background, reviewed, then applied to FilterCatalog (and optionally our prices)
public class PriceListImport : BaseEntity
{
    public required string Brand { get; set; }
    public required string FileName { get; set; }
    public required string StorageKey { get; set; }
    public required string FileHash { get; set; }
    public PriceListImportStatus Status { get; set; } = PriceListImportStatus.Reading;
    // "auto", "agent" or "builtin"
    public string ReaderChoice { get; set; } = "auto";
    public string? Reader { get; set; }
    public string? Edition { get; set; }
    public string? Error { get; set; }
    public string? RowsJson { get; set; }
    public int RowCount { get; set; }
    public DateTime? AppliedAt { get; set; }
    public string? AppliedSummary { get; set; }
}
