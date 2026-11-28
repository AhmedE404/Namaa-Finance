using System.Text;
using Microsoft.Data.Sqlite;
using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.Data;

public sealed class SqliteSubscriptionRepository : ISubscriptionRepository
{
    private const string SelectJoinedColumns = """
        SELECT s.Id, s.PatientId, p.FullName, p.FileNumber, p.Shift,
               s.StartDate, s.EndDate, s.PaidAmount, s.RemainingAmount,
               s.ExcuseDays, s.ExtendedEndDate, s.Type, s.ReceptionistName,
               s.Notes, s.CreatedByUser, s.CreatedAtUtc, s.UpdatedByUser, s.UpdatedAtUtc
        FROM Subscriptions s
        INNER JOIN Patients p ON p.Id = s.PatientId
        """;

    private readonly SqliteConnectionFactory _factory;

    public SqliteSubscriptionRepository(SqliteConnectionFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<IReadOnlyList<Subscription>> GetByPatientIdAsync(long patientId, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectJoinedColumns} WHERE s.PatientId = @pid ORDER BY s.StartDate DESC, s.Id DESC;";
        cmd.Parameters.AddWithValue("@pid", patientId);

        var list = new List<Subscription>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(SqliteMapper.ReadSubscription(reader));
        }
        return list;
    }

    public async Task<IReadOnlyList<Subscription>> QueryAsync(
        ReportFilter filter,
        DateTime localToday,
        int expiringWarningDays,
        CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();

        var sql = new StringBuilder($"{SelectJoinedColumns} WHERE 1=1");
        if (filter.FromDate.HasValue)
        {
            sql.Append(" AND s.StartDate >= @fromDate");
            cmd.Parameters.AddWithValue("@fromDate", SqliteMapper.FormatDate(filter.FromDate.Value));
        }
        if (filter.ToDate.HasValue)
        {
            sql.Append(" AND s.StartDate <= @toDate");
            cmd.Parameters.AddWithValue("@toDate", SqliteMapper.FormatDate(filter.ToDate.Value));
        }
        if (filter.Shift.HasValue)
        {
            sql.Append(" AND p.Shift = @shift");
            cmd.Parameters.AddWithValue("@shift", (int)filter.Shift.Value);
        }
        if (filter.SubscriptionType.HasValue)
        {
            sql.Append(" AND s.Type = @subType");
            cmd.Parameters.AddWithValue("@subType", (int)filter.SubscriptionType.Value);
        }
        if (filter.OnlyWithRemainingBalance)
        {
            sql.Append(" AND CAST(s.RemainingAmount AS NUMERIC) > 0");
        }
        if (filter.OnlyExpiringSoon)
        {
            sql.Append(" AND s.ExtendedEndDate >= @today AND s.ExtendedEndDate <= @warnEnd");
            cmd.Parameters.AddWithValue("@today", SqliteMapper.FormatDate(localToday));
            cmd.Parameters.AddWithValue("@warnEnd", SqliteMapper.FormatDate(localToday.Date.AddDays(Math.Max(0, expiringWarningDays))));
        }
        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var escaped = ClinicValidator.EscapeLikePattern(ClinicValidator.NormalizeDigitsAndTrim(filter.SearchText));
            sql.Append(" AND (p.FullName LIKE @q ESCAPE '\\' OR p.FileNumber LIKE @q ESCAPE '\\' OR s.ReceptionistName LIKE @q ESCAPE '\\' OR COALESCE(s.Notes, '') LIKE @q ESCAPE '\\')");
            cmd.Parameters.AddWithValue("@q", $"%{escaped}%");
        }

        sql.Append(" ORDER BY s.StartDate DESC, s.Id DESC;");
        cmd.CommandText = sql.ToString();

        var list = new List<Subscription>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(SqliteMapper.ReadSubscription(reader));
        }
        return list;
    }

    public async Task<Subscription?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectJoinedColumns} WHERE s.Id = @id LIMIT 1;";
        cmd.Parameters.AddWithValue("@id", id);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? SqliteMapper.ReadSubscription(reader) : null;
    }

    public async Task<int> CountByPatientIdAsync(long patientId, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Subscriptions WHERE PatientId = @pid;";
        cmd.Parameters.AddWithValue("@pid", patientId);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
    }

    public async Task<long> CreateAsync(Subscription subscription, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Subscriptions (
                PatientId, StartDate, EndDate, PaidAmount, RemainingAmount,
                ExcuseDays, ExtendedEndDate, Type, ReceptionistName, Notes,
                CreatedByUser, CreatedAtUtc, UpdatedByUser, UpdatedAtUtc)
            VALUES (
                @patientId, @startDate, @endDate, @paid, @remaining,
                @excuseDays, @extendedEndDate, @type, @receptionist, @notes,
                @createdBy, @createdAt, @updatedBy, @updatedAt);
            SELECT last_insert_rowid();
            """;
        BindSubscriptionParameters(cmd, subscription);
        cmd.Parameters.AddWithValue("@createdBy", subscription.CreatedByUser);
        cmd.Parameters.AddWithValue("@createdAt", SqliteMapper.FormatUtc(subscription.CreatedAtUtc));

        var id = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt64(id);
    }

    public async Task UpdateAsync(Subscription subscription, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Subscriptions
            SET PatientId = @patientId,
                StartDate = @startDate,
                EndDate = @endDate,
                PaidAmount = @paid,
                RemainingAmount = @remaining,
                ExcuseDays = @excuseDays,
                ExtendedEndDate = @extendedEndDate,
                Type = @type,
                ReceptionistName = @receptionist,
                Notes = @notes,
                UpdatedByUser = @updatedBy,
                UpdatedAtUtc = @updatedAt
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", subscription.Id);
        BindSubscriptionParameters(cmd, subscription);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Subscriptions WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static void BindSubscriptionParameters(SqliteCommand cmd, Subscription sub)
    {
        cmd.Parameters.AddWithValue("@patientId", sub.PatientId);
        cmd.Parameters.AddWithValue("@startDate", SqliteMapper.FormatDate(sub.StartDate));
        cmd.Parameters.AddWithValue("@endDate", SqliteMapper.FormatDate(sub.EndDate));
        cmd.Parameters.AddWithValue("@paid", SqliteMapper.FormatDecimal(sub.PaidAmount));
        cmd.Parameters.AddWithValue("@remaining", SqliteMapper.FormatDecimal(sub.RemainingAmount));
        cmd.Parameters.AddWithValue("@excuseDays", sub.ExcuseDays);
        cmd.Parameters.AddWithValue("@extendedEndDate", SqliteMapper.FormatDate(sub.ExtendedEndDate));
        cmd.Parameters.AddWithValue("@type", (int)sub.Type);
        cmd.Parameters.AddWithValue("@receptionist", sub.ReceptionistName);
        cmd.Parameters.AddWithValue("@notes", (object?)sub.Notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@updatedBy", sub.UpdatedByUser);
        cmd.Parameters.AddWithValue("@updatedAt", SqliteMapper.FormatUtc(sub.UpdatedAtUtc));
    }
}
