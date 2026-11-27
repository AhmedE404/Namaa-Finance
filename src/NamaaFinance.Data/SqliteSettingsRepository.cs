using System.Globalization;
using Microsoft.Data.Sqlite;
using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;

namespace NamaaFinance.Data;

public sealed class SqliteSettingsRepository : ISettingsRepository
{
    private const string KeyClinicName = "ClinicName";
    private const string KeyWarningDays = "ExpiringWarningDays";

    private readonly SqliteConnectionFactory _factory;

    public SqliteSettingsRepository(SqliteConnectionFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<ClinicSettings> GetAsync(CancellationToken ct = default)
    {
        var settings = new ClinicSettings();
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Key, Value, UpdatedAtUtc FROM AppSettings;";

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var key = reader.GetString(0);
            var val = reader.GetString(1);
            var updated = SqliteMapper.ParseUtc(reader.GetString(2));
            if (updated > settings.UpdatedAtUtc)
            {
                settings.UpdatedAtUtc = updated;
            }

            if (string.Equals(key, KeyClinicName, StringComparison.Ordinal))
            {
                settings.ClinicName = val;
            }
            else if (string.Equals(key, KeyWarningDays, StringComparison.Ordinal)
                     && int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days))
            {
                settings.ExpiringWarningDays = Math.Clamp(days, 1, 90);
            }
        }
        return settings;
    }

    public async Task SaveAsync(ClinicSettings settings, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        settings.ClinicName = string.IsNullOrWhiteSpace(settings.ClinicName)
            ? "عيادة نماء للتخاطب وتنمية المهارات"
            : settings.ClinicName.Trim();
        settings.ExpiringWarningDays = Math.Clamp(settings.ExpiringWarningDays, 1, 90);
        settings.UpdatedAtUtc = now;

        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);

        await UpsertAsync(conn, tx, KeyClinicName, settings.ClinicName, now, ct);
        await UpsertAsync(conn, tx, KeyWarningDays, settings.ExpiringWarningDays.ToString(CultureInfo.InvariantCulture), now, ct);

        await tx.CommitAsync(ct);
    }

    private static async Task UpsertAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string key,
        string value,
        DateTime updatedAtUtc,
        CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO AppSettings (Key, Value, UpdatedAtUtc)
            VALUES (@k, @v, @u)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value, UpdatedAtUtc = excluded.UpdatedAtUtc;
            """;
        cmd.Parameters.AddWithValue("@k", key);
        cmd.Parameters.AddWithValue("@v", value);
        cmd.Parameters.AddWithValue("@u", SqliteMapper.FormatUtc(updatedAtUtc));
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
