using Npgsql;

namespace ShiftSwap.Api.Setup;

public static class ConnectionStrings
{
    /// <summary>Uses <c>ConnectionStrings:Default</c>, or the <c>DATABASE_URL</c> that most hosts provide.</summary>
    public static string Resolve(IConfiguration configuration)
    {
        var resolved = configuration.GetConnectionString("Default") is { Length: > 0 } configured ? configured
            : configuration["DATABASE_URL"] is { Length: > 0 } url ? FromUrl(url)
            : throw new InvalidOperationException("Set ConnectionStrings__Default or DATABASE_URL.");

        // Kerberos is never used. Without this, Npgsql looks for its library and logs that it's missing.
        return new NpgsqlConnectionStringBuilder(resolved) { GssEncryptionMode = GssEncryptionMode.Disable }.ConnectionString;
    }

    public static string FromUrl(string url)
    {
        var uri = new Uri(url);
        var credentials = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length > 1 ? Uri.UnescapeDataString(credentials[1]) : null,
        };
        if (uri.Query.Contains("sslmode=require", StringComparison.OrdinalIgnoreCase))
            builder.SslMode = SslMode.Require;
        return builder.ConnectionString;
    }
}
