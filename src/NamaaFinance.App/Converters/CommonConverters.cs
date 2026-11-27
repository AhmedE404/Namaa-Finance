using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using NamaaFinance.Core.Models;

namespace NamaaFinance.App.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
        {
            flag = !flag;
        }
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var hasText = !string.IsNullOrWhiteSpace(value as string);
        if (string.Equals(parameter as string, "Invert", StringComparison.OrdinalIgnoreCase))
        {
            hasText = !hasText;
        }
        return hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ClinicShiftDisplayConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not ClinicShift shift)
        {
            return string.Empty;
        }
        return string.Equals(parameter as string, "Short", StringComparison.OrdinalIgnoreCase)
            ? ClinicCatalog.GetShiftShortCode(shift)
            : ClinicCatalog.GetShiftDisplayName(shift);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class SubscriptionTypeDisplayConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is SubscriptionType t ? ClinicCatalog.GetSubscriptionTypeDisplayName(t) : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ActiveStateTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? "نشط" : "معطل";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ArchivedStateTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is bool b && b ? "مؤرشف" : "نشط";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class SubscriptionStatusBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush ActiveBg = CreateFrozenBrush(0xEC, 0xFD, 0xF5);
    private static readonly SolidColorBrush ActiveFg = CreateFrozenBrush(0x04, 0x78, 0x57);
    private static readonly SolidColorBrush WarnBg = CreateFrozenBrush(0xFF, 0xFB, 0xEB);
    private static readonly SolidColorBrush WarnFg = CreateFrozenBrush(0xB4, 0x53, 0x09);
    private static readonly SolidColorBrush ExpiredBg = CreateFrozenBrush(0xFF, 0xF1, 0xF2);
    private static readonly SolidColorBrush ExpiredFg = CreateFrozenBrush(0xBE, 0x12, 0x3C);

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isForeground = string.Equals(parameter as string, "Fg", StringComparison.OrdinalIgnoreCase);
        if (value is SubscriptionStatus status)
        {
            return status switch
            {
                SubscriptionStatus.Active => isForeground ? ActiveFg : ActiveBg,
                SubscriptionStatus.ExpiringSoon => isForeground ? WarnFg : WarnBg,
                SubscriptionStatus.Expired => isForeground ? ExpiredFg : ExpiredBg,
                _ => isForeground ? ActiveFg : ActiveBg
            };
        }
        return isForeground ? ActiveFg : ActiveBg;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
