using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace ShiftSwap.ApiTests;

/// <summary>
/// Each pair of requests is fine alone and broken together. Without the row locks both can pass the rules
/// before either saves. Several rounds make sure the timing really overlaps.
/// </summary>
public class ConcurrencyTests(ApiFixture api)
{
    private const int Rounds = 15;

    [Fact]
    public async Task Two_clashing_swap_approvals_exactly_one_succeeds()
    {
        var team = await api.CreateTeamAsync();
        for (var round = 0; round < Rounds; round++)
        {
            // Amira has 32 hours. Either extra shift makes 40, both make 48.
            var monday = round * 7;
            for (var day = 0; day < 4; day++) await team.ShiftAsync(team.Amira, monday + day);
            var friday = await team.ShiftAsync(team.Elin, monday + 4);
            var saturday = await team.ShiftAsync(team.Viktor, monday + 5);
            var a = await team.AcceptedSwapAsync(team.Elin, team.Amira, friday);
            var b = await team.AcceptedSwapAsync(team.Viktor, team.Amira, saturday);

            await ExactlyOneSucceeds(
                team.Manager.Http.PostAsJsonAsync($"/api/swap-requests/{a}/approve", new { }),
                team.OtherManager.Http.PostAsJsonAsync($"/api/swap-requests/{b}/approve", new { }));

            int?[] owners = [await team.AssigneeAsync(friday), await team.AssigneeAsync(saturday)];
            Assert.Single(owners, id => id == team.Amira.Id);
        }
    }

    [Fact]
    public async Task Leave_and_a_shift_on_the_same_day_exactly_one_succeeds()
    {
        var team = await api.CreateTeamAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var day = new DateOnly(2030, 3, 11).AddDays(round * 7).ToString("O");
            var leave = await team.LeaveAsync(team.Elin, day, day);
            var start = TestTeam.Start(round * 7, 9);

            await ExactlyOneSucceeds(
                team.Manager.Http.PostAsJsonAsync($"/api/leave-requests/{leave}/approve", new { }),
                team.OtherManager.Http.PostAsJsonAsync("/api/shifts", new { employeeId = team.Elin.Id, startsAt = start, endsAt = start.AddHours(8), position = "Barista" }));
        }
    }

    [Fact]
    public async Task Two_open_shifts_at_the_same_time_only_one_can_be_assigned()
    {
        var team = await api.CreateTeamAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var start = TestTeam.Start(round * 7, 9);
            int[] ids = [await team.ShiftAsync(null, round * 7, 9), await team.ShiftAsync(null, round * 7, 9)];
            var body = new { employeeId = team.Elin.Id, startsAt = start, endsAt = start.AddHours(8), position = "Barista" };

            await ExactlyOneSucceeds(
                team.Manager.Http.PutAsJsonAsync($"/api/shifts/{ids[0]}", body),
                team.OtherManager.Http.PutAsJsonAsync($"/api/shifts/{ids[1]}", body));
        }
    }

    [Fact]
    public async Task Approving_the_same_swap_twice_only_counts_once()
    {
        var team = await api.CreateTeamAsync();
        for (var round = 0; round < Rounds; round++)
        {
            var id = await team.AcceptedSwapAsync(team.Elin, team.Amira, await team.ShiftAsync(team.Elin, round * 7));
            var url = $"/api/swap-requests/{id}/approve";
            await ExactlyOneSucceeds(team.Manager.Http.PostAsJsonAsync(url, new { }), team.OtherManager.Http.PostAsJsonAsync(url, new { }));
            Assert.Equal(1, await api.DbAsync(db => db.AuditEntries.CountAsync(e => e.Action == "swap.approved" && e.EntityId == id)));
        }
    }

    [Fact]
    public async Task Swaps_in_opposite_directions_do_not_deadlock()
    {
        var team = await api.CreateTeamAsync();
        for (var round = 0; round < Rounds; round++)
        {
            // Includes the approving managers themselves: their audit entries touch the rows the other call locks.
            var a = await team.AcceptedSwapAsync(team.Elin, team.OtherManager, await team.ShiftAsync(team.Elin, round * 7));
            var b = await team.AcceptedSwapAsync(team.Manager, team.Elin, await team.ShiftAsync(team.Manager, round * 7 + 2));
            var results = await Task.WhenAll(
                team.Manager.Http.PostAsJsonAsync($"/api/swap-requests/{a}/approve", new { }),
                team.OtherManager.Http.PostAsJsonAsync($"/api/swap-requests/{b}/approve", new { }));
            Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        }
    }

    private static async Task ExactlyOneSucceeds(params Task<HttpResponseMessage>[] calls)
    {
        var results = await Task.WhenAll(calls);
        Assert.Single(results, r => r.IsSuccessStatusCode);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Conflict);
    }
}
