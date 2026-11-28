using System.Text;
using Microsoft.Data.Sqlite;
using NamaaFinance.Core.Abstractions;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.Data;

public sealed class SqlitePatientRepository : IPatientRepository
{
    private const string SelectColumns = """
        SELECT Id, FullName, FileNumber, Mobile1, Mobile2, Landline, TariffRegulation, Address, BirthDate, Shift, SessionTypes, Notes, IsArchived, CreatedByUser, CreatedAtUtc, UpdatedByUser, UpdatedAtUtc
        FROM Patients
        """;

    private readonly SqliteConnectionFactory _factory;

    public SqlitePatientRepository(SqliteConnectionFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<IReadOnlyList<Patient>> SearchAsync(
        string? searchText,
        ClinicShift? shift,
        bool includeArchived,
        CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();

        var sql = new StringBuilder($"{SelectColumns} WHERE 1=1");
        if (!includeArchived)
        {
            sql.Append(" AND IsArchived = 0");
        }
        if (shift.HasValue)
        {
            sql.Append(" AND Shift = @shift");
            cmd.Parameters.AddWithValue("@shift", (int)shift.Value);
        }
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var escaped = ClinicValidator.EscapeLikePattern(searchText.Trim());
            sql.Append(" AND (FullName LIKE @q ESCAPE '\\' OR FileNumber LIKE @q ESCAPE '\\' OR Mobile1 LIKE @q ESCAPE '\\' OR COALESCE(Mobile2, '') LIKE @q ESCAPE '\\')");
            cmd.Parameters.AddWithValue("@q", $"%{escaped}%");
        }
        sql.Append(" ORDER BY IsArchived ASC, FullName ASC;");
        cmd.CommandText = sql.ToString();

        var list = new List<Patient>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add(SqliteMapper.ReadPatient(reader));
        }
        return list;
    }

    public Task<Patient?> GetByIdAsync(long id, CancellationToken ct = default)
        => GetSingleAsync("Id = @val", "@val", id, ct);

    public Task<Patient?> GetByNameAsync(string fullName, CancellationToken ct = default)
        => GetSingleAsync("FullName = @val", "@val", fullName.Trim(), ct);

    public Task<Patient?> GetByFileNumberAsync(string fileNumber, CancellationToken ct = default)
        => GetSingleAsync("FileNumber = @val", "@val", fileNumber.Trim(), ct);

    private async Task<Patient?> GetSingleAsync(string whereClause, string paramName, object value, CancellationToken ct)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"{SelectColumns} WHERE {whereClause} LIMIT 1;";
        cmd.Parameters.AddWithValue(paramName, value);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? SqliteMapper.ReadPatient(reader) : null;
    }

    public async Task<long> CreateAsync(Patient patient, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Patients (
                FullName, FileNumber, Mobile1, Mobile2, Landline, TariffRegulation,
                Address, BirthDate, Shift, SessionTypes, Notes, IsArchived,
                CreatedByUser, CreatedAtUtc, UpdatedByUser, UpdatedAtUtc)
            VALUES (
                @fullName, @fileNumber, @mobile1, @mobile2, @landline, @tariff,
                @address, @birthDate, @shift, @sessionTypes, @notes, @isArchived,
                @createdBy, @createdAt, @updatedBy, @updatedAt);
            SELECT last_insert_rowid();
            """;
        BindPatientParameters(cmd, patient);
        cmd.Parameters.AddWithValue("@createdBy", patient.CreatedByUser);
        cmd.Parameters.AddWithValue("@createdAt", SqliteMapper.FormatUtc(patient.CreatedAtUtc));

        var id = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt64(id);
    }

    public async Task UpdateAsync(Patient patient, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Patients
            SET FullName = @fullName,
                FileNumber = @fileNumber,
                Mobile1 = @mobile1,
                Mobile2 = @mobile2,
                Landline = @landline,
                TariffRegulation = @tariff,
                Address = @address,
                BirthDate = @birthDate,
                Shift = @shift,
                SessionTypes = @sessionTypes,
                Notes = @notes,
                IsArchived = @isArchived,
                UpdatedByUser = @updatedBy,
                UpdatedAtUtc = @updatedAt
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", patient.Id);
        BindPatientParameters(cmd, patient);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetArchivedAsync(long id, bool isArchived, string updatedByUser, DateTime updatedAtUtc, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE Patients
            SET IsArchived = @archived, UpdatedByUser = @updatedBy, UpdatedAtUtc = @updatedAt
            WHERE Id = @id;
            """;
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@archived", isArchived ? 1 : 0);
        cmd.Parameters.AddWithValue("@updatedBy", updatedByUser);
        cmd.Parameters.AddWithValue("@updatedAt", SqliteMapper.FormatUtc(updatedAtUtc));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _factory.CreateOpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Patients WHERE Id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static void BindPatientParameters(SqliteCommand cmd, Patient patient)
    {
        cmd.Parameters.AddWithValue("@fullName", patient.FullName);
        cmd.Parameters.AddWithValue("@fileNumber", patient.FileNumber);
        cmd.Parameters.AddWithValue("@mobile1", patient.Mobile1);
        cmd.Parameters.AddWithValue("@mobile2", (object?)patient.Mobile2 ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@landline", (object?)patient.Landline ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tariff", patient.TariffRegulation);
        cmd.Parameters.AddWithValue("@address", patient.Address);
        cmd.Parameters.AddWithValue("@birthDate", SqliteMapper.FormatDate(patient.BirthDate));
        cmd.Parameters.AddWithValue("@shift", (int)patient.Shift);
        cmd.Parameters.AddWithValue("@sessionTypes", (int)patient.SessionTypes);
        cmd.Parameters.AddWithValue("@notes", (object?)patient.Notes ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@isArchived", patient.IsArchived ? 1 : 0);
        cmd.Parameters.AddWithValue("@updatedBy", patient.UpdatedByUser);
        cmd.Parameters.AddWithValue("@updatedAt", SqliteMapper.FormatUtc(patient.UpdatedAtUtc));
    }
}
