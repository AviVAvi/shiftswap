namespace ShiftSwap.Domain.Entities;

public class AuditEntry
{
    private AuditEntry() { }

    public AuditEntry(int teamId, int actorId, string action, string entityType, int entityId, DateTimeOffset createdAt, string details)
    {
        TeamId = teamId;
        ActorId = actorId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        CreatedAt = createdAt;
        Details = details;
    }

    public long Id { get; private set; }
    public int TeamId { get; private set; }
    public int ActorId { get; private set; }

    /// <summary>For example <c>swap.approved</c>.</summary>
    public string Action { get; private set; } = "";
    public string EntityType { get; private set; } = "";
    public int EntityId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>JSON object. Always has a readable <c>summary</c>.</summary>
    public string Details { get; private set; } = "{}";
}
