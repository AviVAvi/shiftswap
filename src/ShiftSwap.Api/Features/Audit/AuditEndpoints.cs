using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Features.Audit;

public record AuditEntryDto(long Id, string Actor, string Action, string EntityType, int EntityId, DateTimeOffset CreatedAt, JsonElement Details);

public record AuditPage(IReadOnlyList<AuditEntryDto> Items, int Page, int PageSize, int Total);

public static class AuditEndpoints
{
    private const int PageSize = 20;

    public static void MapAudit(this IEndpointRouteBuilder api) =>
        api.MapGet("/audit", async (CurrentEmployee current, AppDbContext db, CancellationToken ct, int page = 1) =>
        {
            if (page is < 1 or > 100_000) throw new InvalidInputException("'page' starts at 1.");
            var me = await current.GetAsync(ct);
            var entries = db.AuditEntries.AsNoTracking().Where(a => a.TeamId == me.TeamId);
            var total = await entries.CountAsync(ct);
            var rows = await entries
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Skip((page - 1) * PageSize).Take(PageSize)
                .Join(db.Employees, a => a.ActorId, e => e.Id, (entry, actor) => new { entry, actor.Name })
                .OrderByDescending(x => x.entry.CreatedAt).ThenByDescending(x => x.entry.Id)
                .ToListAsync(ct);
            var items = rows.Select(x => new AuditEntryDto(x.entry.Id, x.Name, x.entry.Action, x.entry.EntityType, x.entry.EntityId,
                x.entry.CreatedAt, JsonElement.Parse(x.entry.Details))).ToArray();
            return new AuditPage(items, page, PageSize, total);
        })
        .WithTags("Audit").RequireAuthorization(ManagerRequirement.Policy).ProducesProblem(400).ProducesProblem(403);
}
