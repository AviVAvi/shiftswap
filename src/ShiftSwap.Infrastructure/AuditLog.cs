using System.Text.Encodings.Web;
using System.Text.Json;
using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Infrastructure;

/// <summary>Adds an entry to the current unit of work, so it is saved with the change or not at all.</summary>
public sealed class AuditLog(AppDbContext db, TimeProvider clock)
{
    // Stored as jsonb and always served as JSON, never as HTML, so å, ä and ö can stay readable.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public void Add(Employee actor, string action, string entityType, int entityId, string summary, string? comment = null) =>
        db.AuditEntries.Add(Create(actor.TeamId, actor.Id, action, entityType, entityId, clock.GetUtcNow(), summary, comment));

    public static AuditEntry Create(int teamId, int actorId, string action, string entityType, int entityId,
        DateTimeOffset at, string summary, string? comment = null) =>
        new(teamId, actorId, action, entityType, entityId, at, JsonSerializer.Serialize(new { summary, comment }, Json));
}
