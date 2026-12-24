using ShiftSwap.Api.Auth;
using ShiftSwap.Api.Features.Shifts;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;

namespace ShiftSwap.Api.Features.Swaps;

/// <param name="ReturnShiftId">The colleague's shift you'd take in return. Leave out to ask them to cover.</param>
public record SwapInput(int ColleagueId, int OfferedShiftId, int? ReturnShiftId);

/// <param name="Violations">Rules that approving would break. Only filled in for managers, on open requests.</param>
public record SwapDto(
    int Id, PersonRef Requester, PersonRef Colleague, ShiftDto OfferedShift, ShiftDto? ReturnShift, SwapStatus Status,
    string? DecidedBy, string? Comment, DateTimeOffset CreatedAt, IReadOnlyList<RuleViolation>? Violations)
{
    public static SwapDto From(SwapRequest s, IReadOnlyDictionary<int, Employee> people, IReadOnlyDictionary<int, Shift> shifts, IReadOnlyList<RuleViolation>? violations) =>
        new(s.Id, new(s.RequesterId, people[s.RequesterId].Name), new(s.ColleagueId, people[s.ColleagueId].Name),
            ShiftDto.From(shifts[s.OfferedShiftId]), s.ReturnShiftId is { } r ? ShiftDto.From(shifts[r]) : null, s.Status,
            s.DecidedById is { } id ? people[id].Name : null, s.Comment, s.CreatedAt, violations);
}

public static class SwapEndpoints
{
    public static void MapSwaps(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/swap-requests").WithTags("Swaps");
        group.MapGet("/", (SwapService swaps, CancellationToken ct) => swaps.ListAsync(ct));
        group.MapPost("/", async (SwapInput input, SwapService swaps, CancellationToken ct) =>
        {
            var created = await swaps.CreateAsync(input, ct);
            return TypedResults.Created($"/api/swap-requests/{created.Id}", created);
        }).ProducesProblem(400).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);

        var change = group.MapGroup("/{id:int}").ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        change.MapPost("/accept", (int id, SwapService swaps, CancellationToken ct) => swaps.AcceptAsync(id, ct));
        change.MapPost("/decline", (int id, SwapService swaps, CancellationToken ct) => swaps.DeclineAsync(id, ct));
        change.MapPost("/cancel", (int id, SwapService swaps, CancellationToken ct) => swaps.CancelAsync(id, ct));
        change.MapPost("/approve", (int id, DecisionRequest? body, SwapService swaps, CancellationToken ct) => swaps.ApproveAsync(id, body?.CleanComment, ct))
            .RequireAuthorization(ManagerRequirement.Policy);
        change.MapPost("/reject", (int id, DecisionRequest? body, SwapService swaps, CancellationToken ct) => swaps.RejectAsync(id, body?.CleanComment, ct))
            .RequireAuthorization(ManagerRequirement.Policy);
    }
}
