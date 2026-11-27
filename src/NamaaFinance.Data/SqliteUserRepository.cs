using Microsoft.Data.Sqlite;
using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;

namespace NamaaFinance.Data;

public sealed class SqliteUserRepository : IUserRepository
{
    private const string SelectColumns = """
        SELECT Id, Username, DisplayName, PasswordHash, PasswordSalt, IsAdmin, Permissions, IsActive, CreatedAtUtc, UpdatedAtUtc
        FROM Users
        """;

    private readonly SqliteConnectionFactory _factory;

    public SqliteUserRepository(SqliteConnectionFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Users;";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
    }

    public async Task<IReadOnlyList<UserAccount>> GetAllAsync(CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectColumns} ORDER BY IsAdmin DESC, Username ASC;";

        var list = new List<UserAccount>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(SqliteMapper.ReadUser(reader));
        }
        return list;
    }

    public async Task<UserAccount?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectColumns} WHERE Id = @id LIMIT 1;";
        cmd.Parameters.AddWithValue("@id", id);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? SqliteMapper.ReadUser(reader) : null;
    }

    public async Task<UserAccount?> GetByUsernameAsync(string username, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectColumns} WHERE Username = @username LIMIT 1;";
        cmd.Parameters.AddWithValue("@username", username.Trim());

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? SqliteMapper.ReadUser(reader) : null;
    }

    public async Task<long> CreateAsync(UserAccount user, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Users (Username, DisplayName, PasswordHash, PasswordSalt, IsAdmin, Permissions, IsActive, CreatedAtUtc, UpdatedAtUtc)
            VALUES (@username, @displayName, @hash, @salt, @isAdmin, @permissions, @isActive, @created, @updated);
            SELECT last_insert_rowid();
            """;
        BindUserParameters(cmd, user);
        cmd.Parameters.AddWithValue("@created", SqliteMapper.FormatUtc(user.CreatedAtUtc));

        var id = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt64(id);
    }

    public async Task UpdateAsync(UserAccount user, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Users
            SET Username = @username,
                DisplayName = @displayName,
                PasswordHash = @hash,
                PasswordSalt = @salt,
                IsAdmin = @isAdmin,
                Permissions = @permissions,
                IsActive = @isActive,
                UpdatedAtUtc = @updated
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", user.Id);
        BindUserParameters(cmd, user);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Users WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static void BindUserParameters(SqliteCommand cmd, UserAccount user)
    {
        cmd.Parameters.AddWithValue("@username", user.Username);
        cmd.Parameters.AddWithValue("@displayName", user.DisplayName);
        cmd.Parameters.AddWithValue("@hash", user.PasswordHash);
        cmd.Parameters.AddWithValue("@salt", user.PasswordSalt);
        cmd.Parameters.AddWithValue("@isAdmin", user.IsAdmin ? 1 : 0);
        cmd.Parameters.AddWithValue("@permissions", (int)user.Permissions);
        cmd.Parameters.AddWithValue("@isActive", user.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("@updated", SqliteMapper.FormatUtc(user.UpdatedAtUtc));
    }
}
