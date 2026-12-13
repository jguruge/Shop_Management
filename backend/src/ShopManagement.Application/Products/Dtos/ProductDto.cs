namespace ShopManagement.Application.Products.Dtos;

public record ProductDto(int Id, string Name, string? Sku, decimal Price, int StockQuantity, int? CategoryId,
    string? Description = null, decimal CostPrice = 0, decimal MinimumPrice = 0, decimal MaximumPrice = 0,
    int? SupplierId = null, string? SupplierName = null);

public record CreateProductRequest(string Name, string? Sku, decimal Price, int StockQuantity, int? CategoryId,
    string? Description = null, decimal? CostPrice = null, decimal? MinimumPrice = null,
    decimal? MaximumPrice = null, int? SupplierId = null);
