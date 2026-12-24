using Npgsql;
using Parcels.Api.Features.ParcelSearch.Models;
using Testcontainers.PostgreSql;

namespace Parcels.Api.Tests.Support;

public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await ExecuteAsync(await File.ReadAllTextAsync(RepoFile.Find("docker/initdb/01-schema.sql")));
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public async Task ResetAsync(params Parcel[] parcels)
    {
        await ExecuteAsync("TRUNCATE parcels");
        foreach (var p in parcels)
        {
            await ExecuteAsync(
                """
                INSERT INTO parcels (gid, parcelno, cadastremapno, owner_check, geom, area, district)
                VALUES ($1, $2, $3, $4, $5, $6, $7)
                """,
                p.Gid, p.Parcelno, p.Cadastremapno, p.OwnerCheck, p.Geom, p.Area, p.District);
        }
    }

    private async Task ExecuteAsync(string sql, params string?[] values)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var value in values)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = (object?)value ?? DBNull.Value });
        }

        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "database";
}
