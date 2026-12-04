using ForeverSky.Data;
using Npgsql;

namespace ForeverSky.Tests.Data;

public class ConnectionStringsTests
{
    [Fact]
    public void Supabase_style_uri_becomes_a_driver_connection_string_with_ssl()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionStrings.Normalize(
            "postgresql://postgres.abcd:p%40ss%3Aword@aws-0-us-east-1.pooler.supabase.com:5432/postgres"));

        Assert.Equal("aws-0-us-east-1.pooler.supabase.com", result.Host);
        Assert.Equal(5432, result.Port);
        Assert.Equal("postgres", result.Database);
        Assert.Equal("postgres.abcd", result.Username);
        Assert.Equal("p@ss:word", result.Password);
        Assert.Equal(SslMode.Require, result.SslMode);
        Assert.Equal(GssEncryptionMode.Disable, result.GssEncryptionMode);
    }

    [Fact]
    public void Local_database_keeps_plain_connection()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionStrings.Normalize(
            "Host=localhost;Port=5433;Database=foreversky;Username=foreversky;Password=x"));

        Assert.Equal("localhost", result.Host);
        Assert.NotEqual(SslMode.Require, result.SslMode);
    }

    [Fact]
    public void Remote_key_value_string_is_forced_to_ssl()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionStrings.Normalize(
            "Host=db.example.com;Database=app;Username=u;Password=p"));

        Assert.Equal(SslMode.Require, result.SslMode);
    }

    [Fact]
    public void Explicit_stricter_ssl_is_kept()
    {
        var result = new NpgsqlConnectionStringBuilder(ConnectionStrings.Normalize(
            "Host=db.example.com;Database=app;Username=u;Password=p;SSL Mode=VerifyFull"));

        Assert.Equal(SslMode.VerifyFull, result.SslMode);
    }
}
