using System.Diagnostics;
using System.Globalization;
using System.IO;
using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Func<Task> _onSettingsSaved;
    private readonly Func<Task<bool>> _onDatabaseRestored;

    private string _clinicName = string.Empty;
    private string _warningDaysText = "7";
    private string _errorMessage = string.Empty;

    public SettingsViewModel(AppServices services, Func<Task> onSettingsSaved, Func<Task<bool>> onDatabaseRestored)
    {
        _services = services;
        _onSettingsSaved = onSettingsSaved;
        _onDatabaseRestored = onDatabaseRestored;

        SaveCommand = new AsyncRelayCommand(SaveAsync, onError: HandleError);
        BackupCommand = new AsyncRelayCommand(CreateBackupAsync, onError: HandleError);
        RestoreCommand = new AsyncRelayCommand(RestoreBackupAsync, onError: HandleError);
        OpenDatabaseFolderCommand = new RelayCommand(OpenDatabaseFolder);
    }

    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand BackupCommand { get; }
    public AsyncRelayCommand RestoreCommand { get; }
    public RelayCommand OpenDatabaseFolderCommand { get; }

    public string DatabasePath => _services.BackupService.DatabasePath;
    public string ClinicName { get => _clinicName; set => SetProperty(ref _clinicName, value); }
    public string WarningDaysText { get => _warningDaysText; set => SetProperty(ref _warningDaysText, value); }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public async Task LoadAsync()
    {
        ErrorMessage = string.Empty;
        var current = await _services.SettingsRepository.GetAsync();
        ClinicName = current.ClinicName;
        WarningDaysText = current.ExpiringWarningDays.ToString(CultureInfo.InvariantCulture);
    }

    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        if (!ClinicValidator.TryParseNonNegativeInt(WarningDaysText, emptyAsZero: false, out var days) || days < 1 || days > 90)
        {
            ErrorMessage = "عدد أيام التنبيه قبل انتهاء الاشتراك يجب أن يكون بين 1 و 90 يوماً.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ClinicName))
        {
            ErrorMessage = "لا يمكن ترك اسم العيادة فارغاً.";
            return;
        }

        await _services.SettingsRepository.SaveAsync(new ClinicSettings
        {
            ClinicName = ClinicName.Trim(),
            ExpiringWarningDays = days
        });

        await _onSettingsSaved();
        _services.DialogService.ShowInfo("تم حفظ إعدادات العيادة بنجاح.");
    }

    private async Task CreateBackupAsync()
    {
        ErrorMessage = string.Empty;
        var dest = _services.DialogService.PickSaveFile(
            "ملف نسخة احتياطية (*.db)|*.db",
            $"namaa-backup-{DateTime.Today:yyyy-MM-dd}.db",
            "حفظ نسخة احتياطية");

        if (string.IsNullOrWhiteSpace(dest))
        {
            return;
        }

        try
        {
            await _services.BackupService.CreateBackupAsync(dest);
            _services.DialogService.ShowInfo("تم إنشاء النسخة الاحتياطية بنجاح.", "النسخ الاحتياطي");
        }
        catch (IOException)
        {
            ErrorMessage = "تعذر حفظ النسخة الاحتياطية. تأكد من صلاحية المسار أو إغلاق أي برنامج يستخدم الملف.";
        }
    }

    private async Task RestoreBackupAsync()
    {
        ErrorMessage = string.Empty;
        if (!_services.DialogService.Confirm(
                "سيتم استبدال قاعدة البيانات الحالية بالنسخة الاحتياطية المختارة (مع الاحتفاظ بنسخة أمان تلقائية قبل الاستبدال). هل تريد المتابعة؟",
                "تحذير استعادة النسخة الاحتياطية"))
        {
            return;
        }

        var src = _services.DialogService.PickOpenFile(
            "ملف نسخة احتياطية (*.db)|*.db",
            "اختر ملف النسخة الاحتياطية");

        if (string.IsNullOrWhiteSpace(src))
        {
            return;
        }

        try
        {
            await _services.BackupService.RestoreBackupAsync(src);
            if (await _onDatabaseRestored())
            {
                _services.DialogService.ShowInfo("تمت استعادة النسخة الاحتياطية بنجاح.", "استعادة البيانات");
            }
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (IOException)
        {
            ErrorMessage = "تعذر الوصول إلى ملف النسخة الاحتياطية. تأكد أن الملف غير مفتوح في برنامج آخر.";
        }
    }

    private void OpenDatabaseFolder()
    {
        var folder = Path.GetDirectoryName(DatabasePath);
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void HandleError(Exception ex)
        => ErrorMessage = ex is DomainException ? ex.Message : $"حدث خطأ: {ex.Message}";
}
