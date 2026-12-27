using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace SharedExpenseTrackerApp.Domain.Shared;

public class DapperService<T>
{
    private readonly string connectionString;

    public DapperService(IConfiguration configuration)
    {
        connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
    }

    public async Task<IEnumerable<T>> QueryAsync(string query, object? data = null, CancellationToken ct = default)
    {
        using IDbConnection db = new SqlConnection(connectionString);
        var command = new CommandDefinition(query, data, cancellationToken: ct);
        return await db.QueryAsync<T>(command);
    }

    public async Task<T?> QueryFirstOrDefaultAsync(string query, object? data = null, CancellationToken ct = default)
    {
        using IDbConnection db = new SqlConnection(connectionString);
        var command = new CommandDefinition(query, data, cancellationToken: ct);
        return await db.QueryFirstOrDefaultAsync<T>(command);
    }

    public async Task<int> ExecuteAsync(string query, object? param = null, CancellationToken ct = default)
    {
        using IDbConnection db = new SqlConnection(connectionString);
        var command = new CommandDefinition(query, param, cancellationToken: ct);
        return await db.ExecuteAsync(command);
    }
}
