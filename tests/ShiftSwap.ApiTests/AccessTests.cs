using System.Net;
using System.Net.Http.Json;
using static System.Net.HttpStatusCode;

namespace ShiftSwap.ApiTests;

public class AccessTests(ApiFixture api)
{
    [Theory]
    [InlineData("/api/me")]
    [InlineData("/api/employees")]
    [InlineData("/api/shifts?from=2030-03-04&to=2030-03-10")]
    [InlineData("/api/leave-requests")]
    [InlineData("/api/swap-requests")]
    [InlineData("/api/audit")]
    public async Task Nothing_is_visible_without_signing_in(string url) =>
        await api.Factory.CreateClient().GetAsync(url).ShouldFailAsync(Unauthorized);

    [Fact]
    public async Task Wrong_password_is_401() =>
        await api.Factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "nobody@test.example", password = "nope" }).ShouldFailAsync(Unauthorized);

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var team = await api.CreateTeamAsync();
        (await team.Elin.Http.PostAsync("/api/auth/logout", null)).EnsureSuccessStatusCode();
        await team.Elin.Http.GetAsync("/api/me").ShouldFailAsync(Unauthorized);
    }

    [Fact]
    public async Task Employee_cannot_use_manager_endpoints()
    {
        var team = await api.CreateTeamAsync();
        var shift = await team.ShiftAsync(team.Elin, 0);
        var swap = await team.AcceptedSwapAsync(team.Elin, team.Amira, shift);
        var leave = await team.LeaveAsync(team.Viktor, "2030-05-06", "2030-05-07");
        var input = new { employeeId = team.Elin.Id, startsAt = TestTeam.Start(3, 8), endsAt = TestTeam.Start(3, 16), position = "Barista" };
        var elin = team.Elin.Http;

        await elin.PostAsJsonAsync($"/api/swap-requests/{swap}/approve", new { }).ShouldFailAsync(Forbidden);
        await elin.PostAsJsonAsync($"/api/swap-requests/{swap}/reject", new { }).ShouldFailAsync(Forbidden);
        await elin.PostAsJsonAsync($"/api/leave-requests/{leave}/approve", new { }).ShouldFailAsync(Forbidden);
        await elin.PostAsJsonAsync($"/api/leave-requests/{leave}/reject", new { }).ShouldFailAsync(Forbidden);
        await elin.PostAsJsonAsync("/api/shifts", input).ShouldFailAsync(Forbidden);
        await elin.PutAsJsonAsync($"/api/shifts/{shift}", input).ShouldFailAsync(Forbidden);
        await elin.DeleteAsync($"/api/shifts/{shift}").ShouldFailAsync(Forbidden);
        await elin.GetAsync("/api/audit").ShouldFailAsync(Forbidden);
    }

    [Fact]
    public async Task Another_teams_data_looks_like_it_does_not_exist()
    {
        var ours = await api.CreateTeamAsync();
        var theirs = await api.CreateTeamAsync();
        var shift = await theirs.ShiftAsync(theirs.Elin, 0);
        var swap = await theirs.AcceptedSwapAsync(theirs.Elin, theirs.Amira, shift);
        var leave = await theirs.LeaveAsync(theirs.Viktor, "2030-05-06", "2030-05-07");
        var ourShift = await ours.ShiftAsync(ours.Elin, 0);
        var manager = ours.Manager.Http;
        object Input(int employeeId) => new { employeeId, startsAt = TestTeam.Start(3, 8), endsAt = TestTeam.Start(3, 16), position = "Barista" };

        await manager.PostAsJsonAsync($"/api/swap-requests/{swap}/approve", new { }).ShouldFailAsync(NotFound);
        await manager.PostAsJsonAsync($"/api/leave-requests/{leave}/reject", new { }).ShouldFailAsync(NotFound);
        await manager.PutAsJsonAsync($"/api/shifts/{shift}", Input(ours.Elin.Id)).ShouldFailAsync(NotFound);
        await manager.DeleteAsync($"/api/shifts/{shift}").ShouldFailAsync(NotFound);
        await manager.PostAsJsonAsync("/api/shifts", Input(theirs.Elin.Id)).ShouldFailAsync(NotFound);
        await ours.Elin.Http.PostAsJsonAsync("/api/swap-requests", new { colleagueId = theirs.Amira.Id, offeredShiftId = ourShift }).ShouldFailAsync(NotFound);

        Assert.Equal(1, (await manager.GetJsonAsync("/api/shifts?from=2030-03-11&to=2030-03-17")).GetArrayLength());
        Assert.Equal(0, (await manager.GetJsonAsync("/api/swap-requests")).GetArrayLength());
        Assert.Equal(0, (await manager.GetJsonAsync("/api/leave-requests")).GetArrayLength());
        Assert.Equal(0, (await manager.GetJsonAsync("/api/audit")).GetProperty("total").GetInt32());
        Assert.Equal(5, (await manager.GetJsonAsync("/api/employees")).GetArrayLength());
    }

    [Fact]
    public async Task Employees_only_see_their_own_requests_and_no_rule_warnings()
    {
        var team = await api.CreateTeamAsync();
        await team.LeaveAsync(team.Viktor, "2030-05-06", "2030-05-07");
        await team.SwapAsync(team.Elin, team.Amira, await team.ShiftAsync(team.Elin, 0));

        Assert.Equal(0, (await team.Elin.Http.GetJsonAsync("/api/leave-requests")).GetArrayLength());
        Assert.Equal(0, (await team.Viktor.Http.GetJsonAsync("/api/swap-requests")).GetArrayLength());
        var seenByColleague = Assert.Single((await team.Amira.Http.GetJsonAsync("/api/swap-requests")).EnumerateArray());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, seenByColleague.GetProperty("violations").ValueKind);
    }

    [Fact]
    public async Task Unknown_api_route_is_a_404_and_not_the_web_app() =>
        await api.Factory.CreateClient().GetAsync("/api/nope").ShouldFailAsync(NotFound);

    [Fact]
    public async Task OpenApi_document_is_published() =>
        Assert.True((await api.Factory.CreateClient().GetJsonAsync("/openapi/v1.json")).GetProperty("paths").TryGetProperty("/api/swap-requests/{id}/approve", out _));
}
