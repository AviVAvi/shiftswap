using System.Net.Http.Json;
using static System.Net.HttpStatusCode;

namespace ShiftSwap.ApiTests;

public class LeaveTests(ApiFixture api)
{
    private static object Input(string from, string to, string type = "Annual") => new { fromDate = from, toDate = to, type };

    [Fact]
    public async Task Approved_leave_comes_off_the_balance()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.LeaveAsync(team.Elin, "2030-05-06", "2030-05-10");
        var before = (await team.Elin.Http.GetJsonAsync("/api/me")).GetProperty("leaveBalances")[0];
        Assert.Equal((5, 25), (before.GetProperty("pending").GetInt32(), before.GetProperty("remaining").GetInt32()));

        var decided = await team.Manager.Http.PostOkAsync($"/api/leave-requests/{id}/approve", new { comment = "Enjoy!" });
        Assert.Equal(("Approved", "Sofia", "Enjoy!"),
            (decided.GetProperty("status").GetString(), decided.GetProperty("decidedBy").GetString(), decided.GetProperty("comment").GetString()));

        var after = (await team.Elin.Http.GetJsonAsync("/api/me")).GetProperty("leaveBalances")[0];
        Assert.Equal((0, 20), (after.GetProperty("pending").GetInt32(), after.GetProperty("remaining").GetInt32()));
    }

    [Fact]
    public async Task Asking_for_more_than_the_balance_is_refused()
    {
        var team = await api.CreateTeamAsync();
        var problem = await team.Elin.Http.PostAsJsonAsync("/api/leave-requests", Input("2030-05-06", "2030-06-10")).ShouldFailAsync(Conflict);
        Assert.Equal(["leave-balance"], problem.Rules());
    }

    [Fact]
    public async Task Clash_with_a_shift_warns_the_manager_and_blocks_approval()
    {
        var team = await api.CreateTeamAsync();
        var shift = await team.ShiftAsync(team.Elin, 1);
        var id = await team.LeaveAsync(team.Elin, "2030-03-11", "2030-03-13");

        Assert.Equal(["leave"], (await team.Manager.Http.GetJsonAsync("/api/leave-requests"))[0].Rules());
        Assert.Equal(["leave"], (await team.Manager.Http.PostAsJsonAsync($"/api/leave-requests/{id}/approve", new { }).ShouldFailAsync(Conflict)).Rules());

        (await team.Manager.Http.DeleteAsync($"/api/shifts/{shift}")).EnsureSuccessStatusCode();
        await team.Manager.Http.PostOkAsync($"/api/leave-requests/{id}/approve");
    }

    [Fact]
    public async Task Owner_can_cancel_only_while_pending()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.LeaveAsync(team.Elin, "2030-05-06", "2030-05-07");
        await team.Amira.Http.PostAsync($"/api/leave-requests/{id}/cancel", null).ShouldFailAsync(Forbidden);
        await team.Elin.Http.PostOkAsync($"/api/leave-requests/{id}/cancel");
        await team.Elin.Http.PostAsync($"/api/leave-requests/{id}/cancel", null).ShouldFailAsync(Conflict);
        await team.Manager.Http.PostAsJsonAsync($"/api/leave-requests/{id}/approve", new { }).ShouldFailAsync(Conflict);
    }

    [Fact]
    public async Task Managers_cannot_approve_their_own_leave_but_another_manager_can()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.LeaveAsync(team.Manager, "2030-05-06", "2030-05-07");
        await team.Manager.Http.PostAsJsonAsync($"/api/leave-requests/{id}/approve", new { }).ShouldFailAsync(Forbidden);
        await team.OtherManager.Http.PostOkAsync($"/api/leave-requests/{id}/approve");
    }

    [Fact]
    public async Task Invalid_requests_are_refused()
    {
        var team = await api.CreateTeamAsync();
        var elin = team.Elin.Http;
        await elin.PostAsJsonAsync("/api/leave-requests", Input("2030-05-07", "2030-05-06")).ShouldFailAsync(BadRequest);
        await elin.PostAsJsonAsync("/api/leave-requests", Input("2030-03-01", "2030-03-08")).ShouldFailAsync(BadRequest);
        await elin.PostAsJsonAsync("/api/leave-requests", Input("2030-05-06", "2030-05-07", "Holiday")).ShouldFailAsync(BadRequest);
        await elin.PostAsJsonAsync("/api/leave-requests", new { type = "Annual" }).ShouldFailAsync(BadRequest);
        await team.LeaveAsync(team.Elin, "2030-03-01", "2030-03-04", "Sick"); // may start in the past
        await team.LeaveAsync(team.Elin, "2030-05-06", "2030-05-10");
        await elin.PostAsJsonAsync("/api/leave-requests", Input("2030-05-10", "2030-05-13")).ShouldFailAsync(Conflict);
    }

    [Fact]
    public async Task Too_long_a_comment_is_a_400()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.LeaveAsync(team.Elin, "2030-05-06", "2030-05-07");
        await team.Manager.Http.PostAsJsonAsync($"/api/leave-requests/{id}/reject", new { comment = new string('x', 501) }).ShouldFailAsync(BadRequest);
    }
}
