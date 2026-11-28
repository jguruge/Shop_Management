using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Reports.Services;
using ShopManagement.Api.Features.Shared.Auth;

namespace ShopManagement.Api.Features.Reports.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController(ReportService reports) : ControllerBase
{
    [HttpGet]
    public IReadOnlyList<ReportInfo> List() => reports.Available();

    // Options for the "Seller" report filter
    [HttpGet("sellers"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<IReadOnlyList<ReportLookup>> Sellers(CancellationToken ct) => reports.SellersAsync(ct);

    // format = json | pdf | csv
    [HttpGet("{code}")]
    public async Task<IActionResult> Run(string code, [FromQuery] ReportParams parameters, [FromQuery] string format = "json", CancellationToken ct = default)
    {
        var result = await reports.RunAsync(code, parameters, ct);
        var name = $"{code}-{DateTime.Now:yyyyMMdd}";
        return format switch
        {
            "pdf" => File(await reports.ToPdfAsync(result, ct), "application/pdf", name + ".pdf"),
            "csv" => File(ReportService.ToCsv(result), "text/csv", name + ".csv"),
            _ => Ok(result)
        };
    }
}
