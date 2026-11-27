using System.Globalization;
using Microsoft.Data.Sqlite;
using NamaaFinance.Core.Models;

namespace NamaaFinance.Data;

internal static class SqliteMapper
{
    public static DateTime ParseDate(string text)
        => DateTime.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None);

    public static DateTime ParseUtc(string text)
        => DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    public static decimal ParseDecimal(string text)
        => decimal.Parse(text, CultureInfo.InvariantCulture);

    public static string FormatDate(DateTime dt)
        => dt.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string FormatUtc(DateTime dt)
        => dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    public static string FormatDecimal(decimal value)
        => value.ToString("0.00", CultureInfo.InvariantCulture);

    public static string? GetNullableString(SqliteDataReader reader, int ordinal)
        => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    public static UserAccount ReadUser(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Username = r.GetString(1),
        DisplayName = r.GetString(2),
        PasswordHash = (byte[])r.GetValue(3),
        PasswordSalt = (byte[])r.GetValue(4),
        IsAdmin = r.GetInt32(5) == 1,
        Permissions = (UserPermissions)r.GetInt32(6),
        IsActive = r.GetInt32(7) == 1,
        CreatedAtUtc = ParseUtc(r.GetString(8)),
        UpdatedAtUtc = ParseUtc(r.GetString(9))
    };

    public static Patient ReadPatient(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        FullName = r.GetString(1),
        FileNumber = r.GetString(2),
        Mobile1 = r.GetString(3),
        Mobile2 = GetNullableString(r, 4),
        Landline = GetNullableString(r, 5),
        TariffRegulation = r.GetString(6),
        Address = r.GetString(7),
        BirthDate = ParseDate(r.GetString(8)),
        Shift = (ClinicShift)r.GetInt32(9),
        SessionTypes = (SessionTypeFlags)r.GetInt32(10),
        Notes = GetNullableString(r, 11),
        IsArchived = r.GetInt32(12) == 1,
        CreatedByUser = r.GetString(13),
        CreatedAtUtc = ParseUtc(r.GetString(14)),
        UpdatedByUser = r.GetString(15),
        UpdatedAtUtc = ParseUtc(r.GetString(16))
    };

    public static Subscription ReadSubscription(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        PatientId = r.GetInt64(1),
        PatientName = r.GetString(2),
        PatientFileNumber = r.GetString(3),
        PatientShift = (ClinicShift)r.GetInt32(4),
        StartDate = ParseDate(r.GetString(5)),
        EndDate = ParseDate(r.GetString(6)),
        PaidAmount = ParseDecimal(r.GetString(7)),
        RemainingAmount = ParseDecimal(r.GetString(8)),
        ExcuseDays = r.GetInt32(9),
        ExtendedEndDate = ParseDate(r.GetString(10)),
        Type = (SubscriptionType)r.GetInt32(11),
        ReceptionistName = r.GetString(12),
        Notes = GetNullableString(r, 13),
        CreatedByUser = r.GetString(14),
        CreatedAtUtc = ParseUtc(r.GetString(15)),
        UpdatedByUser = r.GetString(16),
        UpdatedAtUtc = ParseUtc(r.GetString(17))
    };
}
