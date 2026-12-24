using System.Net.Http.Json;
using static System.Net.HttpStatusCode;

namespace ShiftSwap.ApiTests;

public class SwapTests(ApiFixture api)
{
    [Fact]
    public async Task Cover_moves_the_shift_to_the_colleague_and_is_logged()
    {
        var team = await api.CreateTeamAsync();
        var shift = await team.ShiftAsync(team.Elin, 0);
        var id = await team.AcceptedSwapAsync(team.Elin, team.Amira, shift);
        Assert.Equal(team.Elin.Id, await team.AssigneeAsync(shift));

        var swap = await team.Manager.Http.PostOkAsync($"/api/swap-requests/{id}/approve", new { comment = "Fine" });
        Assert.Equal("Approved", swap.GetProperty("status").GetString());
        Assert.Equal(team.Amira.Id, await team.AssigneeAsync(shift));

        var latest = (await team.Manager.Http.GetJsonAsync("/api/audit")).GetProperty("items")[0];
        Assert.Equal(("swap.approved", "Sofia"), (latest.GetProperty("action").GetString(), latest.GetProperty("actor").GetString()));
        Assert.Contains("Amira", latest.GetProperty("details").GetProperty("summary").GetString());
    }

    [Fact]
    public async Task Trade_exchanges_both_shifts()
    {
        var team = await api.CreateTeamAsync();
        var (mine, theirs) = (await team.ShiftAsync(team.Elin, 0, 6), await team.ShiftAsync(team.Amira, 0, 13));
        var id = await team.AcceptedSwapAsync(team.Elin, team.Amira, mine, theirs);
        await team.Manager.Http.PostOkAsync($"/api/swap-requests/{id}/approve");
        Assert.Equal((team.Amira.Id, team.Elin.Id), (await team.AssigneeAsync(mine), await team.AssigneeAsync(theirs)));
    }

    [Fact]
    public async Task Approval_that_breaks_a_rule_changes_nothing()
    {
        var team = await api.CreateTeamAsync();
        var shift = await team.ShiftAsync(team.Elin, 1, 6);
        await team.ShiftAsync(team.Amira, 0, 13);
        var id = await team.AcceptedSwapAsync(team.Elin, team.Amira, shift);

        Assert.Equal(["rest"], (await team.Manager.Http.GetJsonAsync("/api/swap-requests"))[0].Rules());
        var problem = await team.Manager.Http.PostAsJsonAsync($"/api/swap-requests/{id}/approve", new { }).ShouldFailAsync(Conflict);
        Assert.Equal(["rest"], problem.Rules());

        Assert.Equal(team.Elin.Id, await team.AssigneeAsync(shift));
        Assert.Equal("Accepted", (await team.Manager.Http.GetJsonAsync("/api/swap-requests"))[0].GetProperty("status").GetString());
        await team.Manager.Http.PostOkAsync($"/api/swap-requests/{id}/reject", new { comment = "Not enough rest" });
    }

    [Fact]
    public async Task Status_moves_outside_the_flow_are_409()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.SwapAsync(team.Elin, team.Amira, await team.ShiftAsync(team.Elin, 0));
        var url = $"/api/swap-requests/{id}";

        await team.Manager.Http.PostAsJsonAsync($"{url}/approve", new { }).ShouldFailAsync(Conflict); // not accepted yet
        await team.Viktor.Http.PostAsync($"{url}/accept", null).ShouldFailAsync(Forbidden);
        await team.Elin.Http.PostAsync($"{url}/accept", null).ShouldFailAsync(Forbidden);
        await team.Amira.Http.PostAsync($"{url}/cancel", null).ShouldFailAsync(Forbidden);

        await team.Amira.Http.PostOkAsync($"{url}/decline");
        await team.Amira.Http.PostAsync($"{url}/accept", null).ShouldFailAsync(Conflict);
        await team.Elin.Http.PostAsync($"{url}/cancel", null).ShouldFailAsync(Conflict);
    }

    [Fact]
    public async Task Requester_can_cancel_after_the_colleague_accepted()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.AcceptedSwapAsync(team.Elin, team.Amira, await team.ShiftAsync(team.Elin, 0));
        await team.Elin.Http.PostOkAsync($"/api/swap-requests/{id}/cancel");
        await team.Manager.Http.PostAsJsonAsync($"/api/swap-requests/{id}/approve", new { }).ShouldFailAsync(Conflict);
    }

    [Fact]
    public async Task Only_your_own_future_shift_can_be_offered_and_only_once()
    {
        var team = await api.CreateTeamAsync();
        var (mine, theirs, started) = (await team.ShiftAsync(team.Elin, 0), await team.ShiftAsync(team.Amira, 1), await team.ShiftAsync(team.Elin, -7, 8));
        Task<HttpResponseMessage> Ask(int offered, int? back = null) =>
            team.Elin.Http.PostAsJsonAsync("/api/swap-requests", new { colleagueId = team.Viktor.Id, offeredShiftId = offered, returnShiftId = back });

        await Ask(theirs).ShouldFailAsync(Forbidden);
        await Ask(started).ShouldFailAsync(Conflict);
        await Ask(mine, theirs).ShouldFailAsync(BadRequest); // Amira's shift, but Viktor was asked
        await Ask(999_999).ShouldFailAsync(NotFound);
        (await Ask(mine)).EnsureSuccessStatusCode();
        await Ask(mine).ShouldFailAsync(Conflict);
    }

    [Fact]
    public async Task A_manager_in_the_swap_cannot_approve_it()
    {
        var team = await api.CreateTeamAsync();
        var id = await team.AcceptedSwapAsync(team.Elin, team.Manager, await team.ShiftAsync(team.Elin, 0));
        await team.Manager.Http.PostAsJsonAsync($"/api/swap-requests/{id}/approve", new { }).ShouldFailAsync(Forbidden);
        await team.OtherManager.Http.PostOkAsync($"/api/swap-requests/{id}/approve");
    }

    [Fact]
    public async Task Approving_cancels_other_open_swaps_for_the_same_shift()
    {
        var team = await api.CreateTeamAsync();
        var (elins, amiras, viktors) = (await team.ShiftAsync(team.Elin, 0), await team.ShiftAsync(team.Amira, 2), await team.ShiftAsync(team.Viktor, 4));
        var first = await team.AcceptedSwapAsync(team.Elin, team.Amira, elins, amiras);
        var second = await team.AcceptedSwapAsync(team.Viktor, team.Amira, viktors, amiras);

        await team.Manager.Http.PostOkAsync($"/api/swap-requests/{first}/approve");
        await team.Manager.Http.PostAsJsonAsync($"/api/swap-requests/{second}/approve", new { }).ShouldFailAsync(Conflict);
        Assert.Equal("Cancelled", (await team.Viktor.Http.GetJsonAsync("/api/swap-requests"))[0].GetProperty("status").GetString());
    }
}
