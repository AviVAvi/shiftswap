using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ShiftSwap.Domain;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Infrastructure;

namespace ShiftSwap.Api.Auth;

/// <summary>
/// Who is calling, looked up from the login cookie once per request. Endpoints take the person and team from
/// here and never from the request. Reading the database means a role change applies straight away.
/// </summary>
public sealed class CurrentEmployee(IHttpContextAccessor http, AppDbContext db)
{
    private (Employee Employee, Team Team)? _loaded;

    public async Task<Employee> GetAsync(CancellationToken ct) => (await LoadAsync(ct)).Employee;

    public async Task<Team> GetTeamAsync(CancellationToken ct) => (await LoadAsync(ct)).Team;

    public async Task<TeamCalendar> GetCalendarAsync(CancellationToken ct) =>
        TeamCalendar.For((await LoadAsync(ct)).Team.TimeZone);

    private async Task<(Employee Employee, Team Team)> LoadAsync(CancellationToken ct)
    {
        if (_loaded is { } loaded) return loaded;

        var userId = Guid.Parse(http.HttpContext!.User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var row = await db.Employees.AsNoTracking()
            .Where(e => e.UserId == userId)
            .Join(db.Teams.AsNoTracking(), e => e.TeamId, t => t.Id, (employee, team) => new { employee, team })
            .SingleOrDefaultAsync(ct)
            ?? throw new NotAllowedException("This login isn't linked to an employee.");

        _loaded = (row.employee, row.team);
        return _loaded.Value;
    }
}
