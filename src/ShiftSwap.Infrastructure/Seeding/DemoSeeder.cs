using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;

namespace ShiftSwap.Infrastructure.Seeding;

/// <summary>
/// Demo data for "Tall &amp; Kopp", an invented café chain: 2 teams, 10 people, and 4 weeks of shifts
/// starting last week. Dates follow today's date so the demo always looks current.
/// </summary>
public sealed class DemoSeeder(AppDbContext db, UserManager<AppUser> users, TimeProvider clock)
{
    /// <summary>Public on purpose. The login page signs in with it. Only ever used for seeded demo accounts.</summary>
    public const string Password = "Demo-2026!";
    public const string EmployeeEmail = "elin@tallochkopp.example";
    public const string ManagerEmail = "sofia@tallochkopp.example";

    private const string TimeZone = "Europe/Stockholm";
    private readonly TeamCalendar _calendar = TeamCalendar.For(TimeZone);

    private enum Slot { Open, Mid, Close, Night }

    /// <summary>Seeds an empty database, or one whose demo data is older than <paramref name="maxAge"/>.</summary>
    public async Task<bool> SeedIfNeededAsync(TimeSpan? maxAge, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var state = await db.DemoStates.SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        if (state is not null && (maxAge is null || now - state.SeededAt < maxAge)) return false;

        // Never touch a database that holds data this seeder didn't write.
        if (state is null && await db.Teams.AnyAsync(ct)) return false;

        if (state is null)
        {
            state = new DemoState();
            db.DemoStates.Add(state);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(
                """TRUNCATE "AuditEntries", "SwapRequests", "LeaveRequests", "Shifts", "Employees", "Teams" RESTART IDENTITY""", ct);
        }
        state.SeededAt = now;

        await WriteAsync(now, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task WriteAsync(DateTimeOffset now, CancellationToken ct)
    {
        var sodermalm = new Team("Tall & Kopp Södermalm", TimeZone);
        var vasastan = new Team("Tall & Kopp Vasastan", TimeZone);
        db.Teams.AddRange(sodermalm, vasastan);
        await db.SaveChangesAsync(ct);

        var elin = await AddPersonAsync("Elin Sjögren", EmployeeEmail, sodermalm);
        var oskar = await AddPersonAsync("Oskar Lindqvist", "oskar@tallochkopp.example", sodermalm);
        var amira = await AddPersonAsync("Amira Haddad", "amira@tallochkopp.example", sodermalm);
        var viktor = await AddPersonAsync("Viktor Ek", "viktor@tallochkopp.example", sodermalm);
        var sofia = await AddPersonAsync("Sofia Berg", ManagerEmail, sodermalm, EmployeeRole.Manager);
        var henrik = await AddPersonAsync("Henrik Dahl", "henrik@tallochkopp.example", sodermalm, EmployeeRole.Manager);

        var noor = await AddPersonAsync("Noor Rahimi", "noor@tallochkopp.example", vasastan);
        var emil = await AddPersonAsync("Emil Forsberg", "emil@tallochkopp.example", vasastan);
        var saga = await AddPersonAsync("Saga Nyström", "saga@tallochkopp.example", vasastan);
        var linnea = await AddPersonAsync("Linnea Holm", "linnea@tallochkopp.example", vasastan, EmployeeRole.Manager);
        await db.SaveChangesAsync(ct);

        var monday = TeamCalendar.WeekStart(_calendar.LocalDate(now));
        var shifts = new Dictionary<(int Week, int? EmployeeId, DayOfWeek Day), Shift>();
        for (var week = -1; week <= 2; week++)
        {
            void Add(Team team, Employee? who, string position, params (DayOfWeek Day, Slot Slot)[] pattern)
            {
                foreach (var (day, slot) in pattern)
                {
                    var shift = CreateShift(team, who, monday.AddDays(week * 7 + ((int)day + 6) % 7), slot, position);
                    shifts.Add((week, who?.Id, day), shift);
                }
            }

            Add(sodermalm, elin, "Barista", (DayOfWeek.Monday, Slot.Open), (DayOfWeek.Tuesday, Slot.Open), (DayOfWeek.Thursday, Slot.Open), (DayOfWeek.Friday, Slot.Open));
            Add(sodermalm, oskar, "Barista", (DayOfWeek.Monday, Slot.Close), (DayOfWeek.Wednesday, Slot.Close), (DayOfWeek.Friday, Slot.Close), (DayOfWeek.Saturday, Slot.Close));
            Add(sodermalm, amira, "Kitchen", (DayOfWeek.Tuesday, Slot.Mid), (DayOfWeek.Wednesday, Slot.Open), (DayOfWeek.Saturday, Slot.Open), (DayOfWeek.Sunday, Slot.Open));
            Add(sodermalm, viktor, "Counter", (DayOfWeek.Monday, Slot.Mid), (DayOfWeek.Thursday, Slot.Close), (DayOfWeek.Friday, Slot.Mid), (DayOfWeek.Sunday, Slot.Mid));
            Add(sodermalm, sofia, "Shift lead", (DayOfWeek.Wednesday, Slot.Mid), (DayOfWeek.Thursday, Slot.Mid));
            Add(sodermalm, henrik, "Shift lead", (DayOfWeek.Tuesday, Slot.Close), (DayOfWeek.Saturday, Slot.Mid));
            Add(sodermalm, null, "Counter", (DayOfWeek.Saturday, Slot.Mid), (DayOfWeek.Sunday, Slot.Close));

            Add(vasastan, noor, "Barista", (DayOfWeek.Monday, Slot.Open), (DayOfWeek.Tuesday, Slot.Open), (DayOfWeek.Wednesday, Slot.Open), (DayOfWeek.Saturday, Slot.Open));
            Add(vasastan, emil, "Baker", (DayOfWeek.Tuesday, Slot.Night), (DayOfWeek.Friday, Slot.Night), (DayOfWeek.Sunday, Slot.Mid));
            Add(vasastan, saga, "Counter", (DayOfWeek.Wednesday, Slot.Close), (DayOfWeek.Thursday, Slot.Close), (DayOfWeek.Friday, Slot.Close), (DayOfWeek.Sunday, Slot.Open));
            Add(vasastan, linnea, "Shift lead", (DayOfWeek.Monday, Slot.Mid), (DayOfWeek.Thursday, Slot.Mid));
            Add(vasastan, null, "Barista", (DayOfWeek.Friday, Slot.Open));
        }
        db.Shifts.AddRange(shifts.Values);
        await db.SaveChangesAsync(ct);

        // --- Södermalm swaps, all for next week. The manager inbox is built to show one of each case. ---

        // Breaks the rest rule: Oskar closes on Monday night and would open on Tuesday.
        await SwapAsync(elin, oskar, shifts[(1, elin.Id, DayOfWeek.Tuesday)], null, TimeSpan.FromHours(30), accepted: true);

        // These two are each fine, but together they put Amira on 48 hours. Approve one and the other gets blocked.
        await SwapAsync(elin, amira, shifts[(1, elin.Id, DayOfWeek.Monday)], null, TimeSpan.FromHours(26), accepted: true);
        await SwapAsync(viktor, amira, shifts[(1, viktor.Id, DayOfWeek.Friday)], null, TimeSpan.FromHours(20), accepted: true);

        // Waiting for the demo employee to answer.
        await SwapAsync(oskar, elin, shifts[(1, oskar.Id, DayOfWeek.Saturday)], null, TimeSpan.FromHours(5), accepted: false);

        // --- Leave ---
        await LeaveAsync(viktor, monday.AddDays(28), monday.AddDays(32), LeaveType.Annual, TimeSpan.FromHours(48));
        // Clashes with Oskar's own shifts on Wednesday and Friday.
        await LeaveAsync(oskar, monday.AddDays(16), monday.AddDays(18), LeaveType.Annual, TimeSpan.FromHours(9));

        var elinLeave = await LeaveAsync(elin, monday.AddDays(35), monday.AddDays(37), LeaveType.Annual, TimeSpan.FromHours(96));
        elinLeave.Approve(henrik.Id, "Enjoy the break!");
        Audit(henrik, "leave.approved", nameof(LeaveRequest), elinLeave.Id, TimeSpan.FromHours(90),
            $"Approved annual leave for {elin.Name}, {TeamCalendar.Describe(elinLeave.FromDate, elinLeave.ToDate)}", elinLeave.Comment);

        // --- Vasastan ---
        await SwapAsync(noor, saga, shifts[(1, noor.Id, DayOfWeek.Tuesday)], shifts[(1, saga.Id, DayOfWeek.Thursday)], TimeSpan.FromHours(12), accepted: true);
        await LeaveAsync(emil, monday.AddDays(29), monday.AddDays(30), LeaveType.Parental, TimeSpan.FromHours(7));

        await db.SaveChangesAsync(ct);
        return;

        async Task<Employee> AddPersonAsync(string name, string email, Team team, EmployeeRole role = EmployeeRole.Employee)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
                var result = await users.CreateAsync(user, Password);
                if (!result.Succeeded)
                    throw new InvalidOperationException($"Could not create {email}: {string.Join(" ", result.Errors.Select(e => e.Description))}");
            }
            var employee = new Employee(user.Id, team.Id, name, role, annualLeaveDays: 25);
            db.Employees.Add(employee);
            return employee;
        }

        async Task<SwapRequest> SwapAsync(Employee requester, Employee colleague, Shift offered, Shift? returned, TimeSpan age, bool accepted)
        {
            var swap = new SwapRequest(requester.Id, colleague.Id, offered.Id, returned?.Id, now - age);
            if (accepted) swap.Accept(colleague.Id);
            db.SwapRequests.Add(swap);
            await db.SaveChangesAsync(ct);

            var shift = _calendar.Describe(offered.StartsAt, offered.EndsAt);
            var what = returned is null
                ? $"take {shift}"
                : $"trade {_calendar.Describe(returned.StartsAt, returned.EndsAt)} for {shift}";
            Audit(requester, "swap.requested", nameof(SwapRequest), swap.Id, age, $"Asked {colleague.Name} to {what}");
            if (accepted)
                Audit(colleague, "swap.accepted", nameof(SwapRequest), swap.Id, age - TimeSpan.FromHours(2), $"Accepted {requester.Name}'s request to {what}");
            return swap;
        }

        async Task<LeaveRequest> LeaveAsync(Employee employee, DateOnly from, DateOnly to, LeaveType type, TimeSpan age)
        {
            var leave = new LeaveRequest(employee.Id, from, to, type, now - age);
            db.LeaveRequests.Add(leave);
            await db.SaveChangesAsync(ct);
            Audit(employee, "leave.requested", nameof(LeaveRequest), leave.Id, age,
                $"Asked for {type.ToString().ToLowerInvariant()} leave, {TeamCalendar.Describe(from, to)}");
            return leave;
        }

        void Audit(Employee actor, string action, string entity, int id, TimeSpan age, string summary, string? comment = null) =>
            db.AuditEntries.Add(AuditLog.Create(actor.TeamId, actor.Id, action, entity, id, now - age, summary, comment));
    }

    private Shift CreateShift(Team team, Employee? employee, DateOnly date, Slot slot, string position)
    {
        var (start, end) = slot switch
        {
            Slot.Open => (new TimeOnly(6, 30), new TimeOnly(14, 30)),
            Slot.Mid => (new TimeOnly(10, 0), new TimeOnly(18, 0)),
            Slot.Close => (new TimeOnly(13, 30), new TimeOnly(21, 30)),
            _ => (new TimeOnly(22, 0), new TimeOnly(6, 0)),
        };
        var endDate = end < start ? date.AddDays(1) : date;
        return new Shift(team.Id, employee?.Id, _calendar.ToUtc(date, start), _calendar.ToUtc(endDate, end), position);
    }
}
