using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Domain.Scheduling;
using ShiftSwap.Infrastructure;
using ShiftSwap.Infrastructure.Seeding;

namespace ShiftSwap.ApiTests;

public class DemoDataTests(ApiFixture api)
{
    [Theory]
    [InlineData("2030-03-06T10:00:00Z")]  // an ordinary Wednesday
    [InlineData("2030-03-17T22:30:00Z")]  // late on a Sunday, with a clock change inside the four weeks
    [InlineData("2030-12-30T10:00:00Z")]  // over New Year
    public async Task Seeded_schedule_follows_the_rules_and_the_inbox_shows_every_case(string now)
    {
        var date = DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture);
        await using var factory = api.CreateFactory($"demo_{date:yyyyMMdd}", demo: true, date);
        var http = factory.CreateClient();
        await http.PostAsJsonAsync("/api/auth/login", new { email = DemoSeeder.ManagerEmail, password = DemoSeeder.Password });

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal((2, 10), (await db.Teams.CountAsync(), await db.Employees.CountAsync()));
        var weeks = (await db.Shifts.ToListAsync()).Select(s => TeamCalendar.WeekStart(TeamCalendar.For("Europe/Stockholm").LocalDate(s.StartsAt))).Distinct();
        Assert.Equal(4, weeks.Count());

        // Treat every shift as new, so the rules look at all of them.
        var validator = scope.ServiceProvider.GetRequiredService<ScheduleValidator>();
        var calendar = TeamCalendar.For("Europe/Stockholm");
        foreach (var employee in await db.Employees.ToListAsync())
        {
            var shifts = await db.Shifts.Where(s => s.EmployeeId == employee.Id).ToListAsync();
            var leave = await db.LeaveRequests.Where(l => l.EmployeeId == employee.Id && l.Status == LeaveStatus.Approved).ToListAsync();
            validator.EnsureValid(new EmployeeSchedule(employee.Id, employee.Name, employee.TeamId, employee.AnnualLeaveDays, calendar,
                [.. shifts.Select(s => ScheduledShift.From(s, isNew: true))], [.. leave.Select(l => ScheduledLeave.From(l))]));
        }

        var swaps = (await http.GetJsonAsync("/api/swap-requests")).EnumerateArray().ToArray();
        Assert.Equal(["rest"], swaps.SelectMany(s => s.Rules()));
        Assert.Equal((3, 1), (swaps.Count(s => s.GetProperty("status").GetString() == "Accepted"), swaps.Count(s => s.GetProperty("status").GetString() == "Pending")));
        var leaves = (await http.GetJsonAsync("/api/leave-requests")).EnumerateArray().Where(l => l.GetProperty("status").GetString() == "Pending").ToArray();
        Assert.Single(leaves, l => l.Rules().Length > 0);
        Assert.Single(leaves, l => l.Rules().Length == 0);
    }

    [Fact]
    public async Task Reset_replaces_old_demo_data_and_leaves_fresh_data_alone()
    {
        await using var factory = api.CreateFactory("demo_reset", demo: true, ApiFixture.Now);
        await using var scope = factory.Services.CreateAsyncScope();
        var (db, seeder) = (scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<DemoSeeder>());

        Assert.False(await seeder.SeedIfNeededAsync(null));
        Assert.False(await seeder.SeedIfNeededAsync(TimeSpan.FromHours(24)));

        await db.Shifts.ExecuteUpdateAsync(s => s.SetProperty(x => x.Position, "Vandalised"));
        Assert.True(await seeder.SeedIfNeededAsync(TimeSpan.Zero));
        Assert.False(await db.Shifts.AnyAsync(s => s.Position == "Vandalised"));
        Assert.Equal((10, 10), (await db.Users.CountAsync(), await db.Employees.CountAsync()));
    }

    [Fact]
    public async Task Seeder_never_touches_a_database_with_other_data()
    {
        await api.CreateTeamAsync();
        Assert.False(await api.InScopeAsync(sp => sp.GetRequiredService<DemoSeeder>().SeedIfNeededAsync(TimeSpan.Zero)));
    }
}
