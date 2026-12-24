using System.Net.Http.Json;
using static System.Net.HttpStatusCode;

namespace ShiftSwap.ApiTests;

public class ShiftTests(ApiFixture api)
{
    private static object Input(int? employeeId, int day, int hour, int hours = 8, string position = "Barista") =>
        new { employeeId, startsAt = TestTeam.Start(day, hour), endsAt = TestTeam.Start(day, hour).AddHours(hours), position };

    [Fact]
    public async Task Manager_can_create_edit_and_delete()
    {
        var team = await api.CreateTeamAsync();
        var manager = team.Manager.Http;

        var id = (await manager.PostOkAsync("/api/shifts", Input(null, 0, 8))).GetProperty("id").GetInt32();
        Assert.Null(await team.AssigneeAsync(id));

        (await manager.PutAsJsonAsync($"/api/shifts/{id}", Input(team.Elin.Id, 0, 9))).EnsureSuccessStatusCode();
        Assert.Equal(team.Elin.Id, await team.AssigneeAsync(id));

        (await manager.DeleteAsync($"/api/shifts/{id}")).EnsureSuccessStatusCode();
        Assert.Equal(0, (await manager.GetJsonAsync("/api/shifts?from=2030-03-11&to=2030-03-17")).GetArrayLength());
        await manager.DeleteAsync($"/api/shifts/{id}").ShouldFailAsync(NotFound);

        var actions = (await manager.GetJsonAsync("/api/audit")).GetProperty("items").EnumerateArray().Select(a => a.GetProperty("action").GetString());
        Assert.Equal(["shift.deleted", "shift.updated", "shift.created"], actions);
    }

    [Fact]
    public async Task Assigning_runs_the_rules_and_returns_all_that_break()
    {
        var team = await api.CreateTeamAsync();
        for (var day = 0; day < 5; day++) await team.ShiftAsync(team.Elin, day, 13);

        // Friday 13–21, then Saturday 06–14: 9 hours' rest and 48 hours in the week.
        var problem = await team.Manager.Http.PostAsJsonAsync("/api/shifts", Input(team.Elin.Id, 5, 6)).ShouldFailAsync(Conflict);
        Assert.Equal(["rest", "weekly-hours"], problem.Rules());
    }

    [Fact]
    public async Task Moving_a_shift_is_not_compared_with_its_old_time()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.ShiftAsync(team.Elin, 0, 8);
        (await team.Manager.Http.PutAsJsonAsync($"/api/shifts/{id}", Input(team.Elin.Id, 0, 10))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Changing_or_deleting_a_shift_cancels_open_swaps_for_it()
    {
        var team = await api.CreateTeamAsync();
        var (first, second) = (await team.ShiftAsync(team.Elin, 0), await team.ShiftAsync(team.Elin, 2));
        await team.AcceptedSwapAsync(team.Elin, team.Amira, first);
        await team.SwapAsync(team.Elin, team.Amira, second);

        (await team.Manager.Http.PutAsJsonAsync($"/api/shifts/{first}", Input(team.Elin.Id, 0, 10))).EnsureSuccessStatusCode();
        (await team.Manager.Http.DeleteAsync($"/api/shifts/{second}")).EnsureSuccessStatusCode();

        var swaps = await team.Elin.Http.GetJsonAsync("/api/swap-requests");
        Assert.All(swaps.EnumerateArray(), s => Assert.Equal("Cancelled", s.GetProperty("status").GetString()));
        Assert.Equal(2, swaps.GetArrayLength());
    }

    [Fact]
    public async Task Bad_input_is_a_400()
    {
        var team = await api.CreateTeamAsync();
        var manager = team.Manager.Http;
        await manager.PostAsJsonAsync("/api/shifts", Input(null, 0, 8, hours: -1)).ShouldFailAsync(BadRequest);
        await manager.PostAsJsonAsync("/api/shifts", Input(null, 0, 8, hours: 17)).ShouldFailAsync(BadRequest);
        await manager.PostAsJsonAsync("/api/shifts", Input(null, 0, 8, position: new string('x', 41))).ShouldFailAsync(BadRequest);
        await manager.PostAsJsonAsync("/api/shifts", new { position = "Barista" }).ShouldFailAsync(BadRequest);
        await manager.PostAsync("/api/shifts", new StringContent("{oops", null, "application/json")).ShouldFailAsync(BadRequest);
        await manager.GetAsync("/api/shifts").ShouldFailAsync(BadRequest);
        await manager.GetAsync("/api/shifts?from=2030-03-11&to=2030-03-01").ShouldFailAsync(BadRequest);
        await manager.GetAsync("/api/shifts?from=2030-01-01&to=2031-01-01").ShouldFailAsync(BadRequest);
    }

    [Fact]
    public async Task Range_follows_the_teams_local_days()
    {
        var team = await api.CreateTeamAsync();
        await team.ShiftAsync(team.Elin, 0, 0); // Monday 00:00 in Stockholm is Sunday 23:00 UTC
        Assert.Equal(1, (await team.Elin.Http.GetJsonAsync("/api/shifts?from=2030-03-11&to=2030-03-11")).GetArrayLength());
        Assert.Equal(0, (await team.Elin.Http.GetJsonAsync("/api/shifts?from=2030-03-10&to=2030-03-10")).GetArrayLength());
    }
}
