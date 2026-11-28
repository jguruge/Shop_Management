using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Products.Services;
using ShopManagement.Api.Features.Shared.Auth;

namespace ShopManagement.Api.Features.Products.Controllers;

// Generate price list: the chosen products and columns as a branded PDF
[ApiController]
[Authorize(Roles = AppRoles.ManagerOrAdmin)]
[Route("api/price-sheets")]
public class PriceSheetsController(PriceSheetService sheets) : ControllerBase
{
    [HttpPost("pdf")]
    public async Task<IActionResult> Pdf(PriceSheetRequest request, CancellationToken ct)
    {
        var (pdf, name) = await sheets.PdfAsync(request, ct);
        return File(pdf, "application/pdf", name);
    }
}
