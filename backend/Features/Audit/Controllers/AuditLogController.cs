using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Audit.Controllers;

public class AuditQuery : PageQuery
{
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public int? UserId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/audit-log")]
public class AuditLogController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AuditLogEntry>> List([FromQuery] AuditQuery query, CancellationToken ct)
    {
        var q = db.AuditLog.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.EntityType)) q = q.Where(a => a.EntityType == query.EntityType);
        if (!string.IsNullOrWhiteSpace(query.EntityId)) q = q.Where(a => a.EntityId == query.EntityId);
        if (query.UserId is not null) q = q.Where(a => a.UserId == query.UserId);
        if (query.From is not null) q = q.Where(a => a.OccurredAt >= query.From.Value.ToUniversalTime());
        if (query.To is not null) q = q.Where(a => a.OccurredAt <= query.To.Value.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(query.Search))
            q = q.Where(a => a.EntityType.Contains(query.Search) || (a.Username != null && a.Username.Contains(query.Search)));
        return q.OrderByDescending(a => a.Id).ToPagedAsync(query, ct);
    }
}
