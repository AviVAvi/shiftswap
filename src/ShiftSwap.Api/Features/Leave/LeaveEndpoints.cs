using System.ComponentModel.DataAnnotations;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;

namespace ShiftSwap.Api.Features.Leave;

/// <param name="ToDate">Last day of leave, inclusive.</param>
public record LeaveInput([Required] DateOnly? FromDate, [Required] DateOnly? ToDate, [Required, EnumDataType(typeof(LeaveType))] LeaveType? Type);

/// <param name="Violations">Rules that approving would break. Only filled in for managers, on pending requests.</param>
public record LeaveDto(
    int Id, PersonRef Employee, DateOnly FromDate, DateOnly ToDate, LeaveType Type, LeaveStatus Status,
    string? DecidedBy, string? Comment, DateTimeOffset CreatedAt, IReadOnlyList<RuleViolation>? Violations)
{
    public static LeaveDto From(LeaveRequest l, IReadOnlyDictionary<int, Employee> people, IReadOnlyList<RuleViolation>? violations) =>
        new(l.Id, new(l.EmployeeId, people[l.EmployeeId].Name), l.FromDate, l.ToDate, l.Type, l.Status,
            l.DecidedById is { } id ? people[id].Name : null, l.Comment, l.CreatedAt, violations);
}

public static class LeaveEndpoints
{
    public static void MapLeave(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/leave-requests").WithTags("Leave");
        group.MapGet("/", (LeaveService leave, CancellationToken ct) => leave.ListAsync(ct));
        group.MapPost("/", async (LeaveInput input, LeaveService leave, CancellationToken ct) =>
        {
            var created = await leave.CreateAsync(input, ct);
            return TypedResults.Created($"/api/leave-requests/{created.Id}", created);
        }).ProducesProblem(400).ProducesProblem(409);

        var change = group.MapGroup("/{id:int}").ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        change.MapPost("/cancel", (int id, LeaveService leave, CancellationToken ct) => leave.CancelAsync(id, ct));
        change.MapPost("/approve", (int id, DecisionRequest? body, LeaveService leave, CancellationToken ct) => leave.ApproveAsync(id, body?.CleanComment, ct))
            .RequireAuthorization(ManagerRequirement.Policy);
        change.MapPost("/reject", (int id, DecisionRequest? body, LeaveService leave, CancellationToken ct) => leave.RejectAsync(id, body?.CleanComment, ct))
            .RequireAuthorization(ManagerRequirement.Policy);
    }
}
