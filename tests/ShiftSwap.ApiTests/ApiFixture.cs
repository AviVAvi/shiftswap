using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ShiftSwap.Domain.Entities;
using ShiftSwap.Infrastructure;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ShiftSwap.ApiTests.ApiFixture))]

namespace ShiftSwap.ApiTests;

/// <summary>The real API on a real Postgres, shared by all tests. Each test makes its own team, so they can't collide.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string Password = "Test-1234!";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Monday 4 March 2030, 09:00 in Stockholm.</summary>
    public static readonly DateTimeOffset Now = new(2030, 3, 4, 8, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        Factory = CreateFactory("shiftswap_tests", demo: false, Now);
        _ = Factory.Server; // start now, so migrations run once and not inside the first test
    }

    /// <summary>An API with its own database on the shared server.</summary>
    public WebApplicationFactory<Program> CreateFactory(string database, bool demo, DateTimeOffset now) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.UseEnvironment("Testing");
            host.UseSetting("ConnectionStrings:Default", $"{_postgres.GetConnectionString()};Database={database}");
            host.UseSetting("RateLimiting:LoginsPerMinute", "100000");
            host.UseSetting("Demo:Enabled", demo.ToString());
            host.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedClock(now)));
        });

    public async Task<TestTeam> CreateTeamAsync() => await TestTeam.CreateAsync(this);

    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public Task<T> DbAsync<T>(Func<AppDbContext, Task<T>> action) => InScopeAsync(sp => action(sp.GetRequiredService<AppDbContext>()));

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

public sealed record Person(int Id, string Name, HttpClient Http);

/// <summary>A new team with two managers and three employees, all signed in.</summary>
public sealed class TestTeam
{
    private ApiFixture _api = null!;

    public int Id { get; private set; }
    public Person Manager { get; private set; } = null!;
    public Person OtherManager { get; private set; } = null!;
    public Person Elin { get; private set; } = null!;
    public Person Amira { get; private set; } = null!;
    public Person Viktor { get; private set; } = null!;

    public static async Task<TestTeam> CreateAsync(ApiFixture api)
    {
        var id = await api.DbAsync(async db =>
        {
            var team = new Team("Test team", "Europe/Stockholm");
            db.Teams.Add(team);
            await db.SaveChangesAsync();
            return team.Id;
        });
        return new TestTeam
        {
            _api = api,
            Id = id,
            Manager = await AddAsync(api, id, "Sofia", EmployeeRole.Manager),
            Elin = await AddAsync(api, id, "Elin"),
            Amira = await AddAsync(api, id, "Amira"),
            Viktor = await AddAsync(api, id, "Viktor"),
            OtherManager = await AddAsync(api, id, "Henrik", EmployeeRole.Manager),
        };
    }

    private static async Task<Person> AddAsync(ApiFixture api, int teamId, string name, EmployeeRole role = EmployeeRole.Employee)
    {
        var email = $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}@test.example";
        var id = await api.InScopeAsync(async sp =>
        {
            var user = new AppUser { UserName = email, Email = email };
            Assert.True((await sp.GetRequiredService<UserManager<AppUser>>().CreateAsync(user, ApiFixture.Password)).Succeeded);
            var db = sp.GetRequiredService<AppDbContext>();
            var employee = new Employee(user.Id, teamId, name, role, 25);
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
            return employee.Id;
        });
        var http = api.Factory.CreateClient();
        (await http.PostAsJsonAsync("/api/auth/login", new { email, password = ApiFixture.Password })).EnsureSuccessStatusCode();
        return new Person(id, name, http);
    }

    /// <summary>Puts a shift straight into the database, skipping the rules. Day 0 is Monday 11 March 2030.</summary>
    public Task<int> ShiftAsync(Person? who, int day, int startHour = 8, int hours = 8) => _api.DbAsync(async db =>
    {
        var start = Start(day, startHour);
        var shift = new Shift(Id, who?.Id, start, start.AddHours(hours), "Barista");
        db.Shifts.Add(shift);
        await db.SaveChangesAsync();
        return shift.Id;
    });

    public static DateTimeOffset Start(int day, int hour) => new DateTimeOffset(2030, 3, 11, 0, 0, 0, TimeSpan.FromHours(1)).AddDays(day).AddHours(hour);

    public async Task<int> AcceptedSwapAsync(Person from, Person to, int offeredShiftId, int? returnShiftId = null)
    {
        var id = await SwapAsync(from, to, offeredShiftId, returnShiftId);
        await to.Http.PostOkAsync($"/api/swap-requests/{id}/accept");
        return id;
    }

    public async Task<int> SwapAsync(Person from, Person to, int offeredShiftId, int? returnShiftId = null) =>
        (await from.Http.PostOkAsync("/api/swap-requests", new { colleagueId = to.Id, offeredShiftId, returnShiftId })).GetProperty("id").GetInt32();

    public async Task<int> LeaveAsync(Person who, string from, string to, string type = "Annual") =>
        (await who.Http.PostOkAsync("/api/leave-requests", new { fromDate = from, toDate = to, type })).GetProperty("id").GetInt32();

    public Task<int?> AssigneeAsync(int shiftId) => _api.DbAsync(async db => (await db.Shifts.FindAsync(shiftId))!.EmployeeId);
}

public static class HttpExtensions
{
    public static async Task<JsonElement> PostOkAsync(this HttpClient http, string url, object? body = null)
    {
        var response = await http.PostAsJsonAsync(url, body ?? new { });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"POST {url} gave {(int)response.StatusCode}: {text}");
        return JsonElement.Parse(text);
    }

    public static Task<JsonElement> GetJsonAsync(this HttpClient http, string url) => http.GetFromJsonAsync<JsonElement>(url);

    /// <summary>Checks the status and that the body is ProblemDetails, then returns it.</summary>
    public static async Task<JsonElement> ShouldFailAsync(this Task<HttpResponseMessage> call, HttpStatusCode expected)
    {
        var response = await call;
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"Expected {(int)expected} but got {(int)response.StatusCode}: {text}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return JsonElement.Parse(text);
    }

    public static string[] Rules(this JsonElement problem) =>
        [.. problem.GetProperty("violations").EnumerateArray().Select(v => v.GetProperty("rule").GetString()!)];
}
