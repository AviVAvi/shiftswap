using System.ComponentModel.DataAnnotations;
using ShiftSwap.Api.Auth;
using ShiftSwap.Domain.Entities;

namespace ShiftSwap.Api.Features.Shifts;

public record ShiftDto(int Id, int? EmployeeId, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Position)
{
    public static ShiftDto From(Shift shift) => new(shift.Id, shift.EmployeeId, shift.StartsAt, shift.EndsAt, shift.Position);
}

/// <param name="EmployeeId">Leave out for an open shift.</param>
public record ShiftInput(
    int? EmployeeId,
    [Required] DateTimeOffset? StartsAt,
    [Required] DateTimeOffset? EndsAt,
    [Required, MaxLength(Shift.MaxPositionLength)] string Position);

public static class ShiftEndpoints
{
    public static void MapShifts(this IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/shifts").WithTags("Shifts");
        group.MapGet("/", (DateOnly from, DateOnly to, ShiftService shifts, CancellationToken ct) => shifts.ListAsync(from, to, ct))
            .ProducesProblem(400);

        var manage = group.MapGroup("").RequireAuthorization(ManagerRequirement.Policy).ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);
        manage.MapPost("/", async (ShiftInput input, ShiftService shifts, CancellationToken ct) =>
        {
            var shift = await shifts.CreateAsync(input, ct);
            return TypedResults.Created($"/api/shifts/{shift.Id}", shift);
        });
        manage.MapPut("/{id:int}", (int id, ShiftInput input, ShiftService shifts, CancellationToken ct) => shifts.UpdateAsync(id, input, ct));
        manage.MapDelete("/{id:int}", async (int id, ShiftService shifts, CancellationToken ct) =>
        {
            await shifts.DeleteAsync(id, ct);
            return TypedResults.NoContent();
        });
    }
}
