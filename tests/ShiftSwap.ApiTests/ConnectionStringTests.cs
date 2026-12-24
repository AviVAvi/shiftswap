using ShiftSwap.Api.Setup;

namespace ShiftSwap.ApiTests;

public class ConnectionStringTests
{
    [Fact]
    public void Reads_a_database_url_with_escaped_password() =>
        Assert.Equal("Host=db.example;Port=6432;Database=app;Username=me;Password=p@ss",
            ConnectionStrings.FromUrl("postgresql://me:p%40ss@db.example:6432/app"));
}
