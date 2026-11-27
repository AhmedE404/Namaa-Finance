using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed class ChangePasswordViewModel : ObservableObject
{
    private readonly AppServices _services;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmNewPassword = string.Empty;
    private string _errorMessage = string.Empty;

    public ChangePasswordViewModel(AppServices services)
    {
        _services = services;
        SaveCommand = new AsyncRelayCommand(SaveAsync, onError: HandleError);
    }

    public event Action? Succeeded;

    public string Username => _services.CurrentUser?.Username ?? string.Empty;

    public string CurrentPassword
    {
        get => _currentPassword;
        set
        {
            if (SetProperty(ref _currentPassword, value))
            {
                ErrorMessage = string.Empty;
            }
        }
    }

    public string NewPassword
    {
        get => _newPassword;
        set
        {
            if (SetProperty(ref _newPassword, value))
            {
                ErrorMessage = string.Empty;
            }
        }
    }

    public string ConfirmNewPassword
    {
        get => _confirmNewPassword;
        set
        {
            if (SetProperty(ref _confirmNewPassword, value))
            {
                ErrorMessage = string.Empty;
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public AsyncRelayCommand SaveCommand { get; }

    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        if (_services.CurrentUser is null)
        {
            ErrorMessage = "لا يوجد مستخدم مسجل حالياً.";
            return;
        }

        try
        {
            await _services.AuthService.ChangeOwnPasswordAsync(
                _services.CurrentUser.Id,
                CurrentPassword,
                NewPassword,
                ConfirmNewPassword);

            _services.DialogService.ShowInfo("تم تغيير كلمة المرور بنجاح.", "إعدادات الحساب");
            Succeeded?.Invoke();
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private void HandleError(Exception ex)
        => ErrorMessage = ex is DomainException ? ex.Message : $"تعذر تغيير كلمة المرور: {ex.Message}";
}
