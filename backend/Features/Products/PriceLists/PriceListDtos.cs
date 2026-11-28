using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Products.PriceLists;

public record PriceListImportItem(int Id, string Brand, string FileName, PriceListImportStatus Status, string? Reader, string? Edition,
    string? Error, int RowCount, DateTime CreatedAt, string? UploadedBy, DateTime? AppliedAt, string? AppliedSummary);

public record PriceListAgentInfo(bool AgentAvailable, string BuiltInReader);

// What applying the list would do
public enum PriceListChange { PriceUp, PriceDown, Same, DetailsChanged, New, Missing }

public record PriceListLinkedProduct(int Id, string Name, decimal SellingPrice, decimal? MinSellingPrice);

public record PriceListReviewRow(
    PriceListChange Change, FilterKind Kind, string Make, string PartNo, string? MakerNo, string Applications,
    decimal? OldPrice, decimal? NewPrice, decimal? ChangePercent, string? OldApplications, int? CatalogId,
    IReadOnlyList<PriceListLinkedProduct> Products);

public record PriceListSummary(int Rows, int PriceUp, int PriceDown, int Same, int DetailsChanged, int New, int Missing, int ProductsAffected);

public record PriceListReview(PriceListImportItem Import, PriceListSummary Summary, IReadOnlyList<PriceListReviewRow> Rows);

// Keep: our selling prices stay; ListPrice: our price becomes the new list price; SameChange: our price moves by the same %
public enum ProductPriceMode { Keep, ListPrice, SameChange }

public record ApplyPriceListRequest(ProductPriceMode ProductPrices = ProductPriceMode.Keep, bool UpdateMinPrice = true, bool AddNewFilters = true);
