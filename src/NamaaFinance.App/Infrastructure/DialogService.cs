using System.Windows;
using Microsoft.Win32;

namespace NamaaFinance.App.Infrastructure;

public interface IDialogService
{
    void ShowInfo(string message, string title = "تنبيه");
    void ShowError(string message, string title = "خطأ");
    bool Confirm(string message, string title = "تأكيد");
    string? PickSaveFile(string filter, string defaultFileName, string title);
    string? PickOpenFile(string filter, string title);
}

public sealed class WpfDialogService : IDialogService
{
    private static Window? GetActiveOwner()
    {
        var main = Application.Current?.MainWindow;
        return main is { IsVisible: true } ? main : null;
    }

    public void ShowInfo(string message, string title = "تنبيه")
    {
        var owner = GetActiveOwner();
        if (owner is not null)
        {
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
        else
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
    }

    public void ShowError(string message, string title = "خطأ")
    {
        var owner = GetActiveOwner();
        if (owner is not null)
        {
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
        else
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        }
    }

    public bool Confirm(string message, string title = "تأكيد")
    {
        var owner = GetActiveOwner();
        var result = owner is not null
            ? MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign)
            : MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No, MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        return result == MessageBoxResult.Yes;
    }

    public string? PickSaveFile(string filter, string defaultFileName, string title)
    {
        var dlg = new SaveFileDialog
        {
            Filter = filter,
            FileName = defaultFileName,
            Title = title,
            AddExtension = true
        };
        var owner = GetActiveOwner();
        return (owner is not null ? dlg.ShowDialog(owner) : dlg.ShowDialog()) == true ? dlg.FileName : null;
    }

    public string? PickOpenFile(string filter, string title)
    {
        var dlg = new OpenFileDialog
        {
            Filter = filter,
            Title = title,
            CheckFileExists = true
        };
        var owner = GetActiveOwner();
        return (owner is not null ? dlg.ShowDialog(owner) : dlg.ShowDialog()) == true ? dlg.FileName : null;
    }
}
