using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed class LoginViewModel : ObservableObject
{
    private readonly AppServices _services;
    private bool _isFirstRunSetup;
    private string _username = string.Empty;
    private string _displayName = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private string _errorMessage = string.Empty;

    public LoginViewModel(AppServices services)
    {
        _services = services;
        SubmitCommand = new AsyncRelayCommand(SubmitAsync, onError: HandleError);
    }

    public event Action? Authenticated;

    public string ClinicName => _services.CurrentSettings.ClinicName;

    public bool IsFirstRunSetup
    {
        get => _isFirstRunSetup;
        private set
        {
            if (SetProperty(ref _isFirstRunSetup, value))
            {
                OnPropertyChanged(nameof(TitleText));
                OnPropertyChanged(nameof(SubtitleText));
                OnPropertyChanged(nameof(ActionButtonText));
            }
        }
    }

    public string TitleText => IsFirstRunSetup ? "إعداد حساب المشرف الرئيسي" : "تسجيل الدخول";

    public string SubtitleText => IsFirstRunSetup
        ? "مرحباً بك في نظام إدارة عيادة نماء. أنشئ حساب المشرف الرئيسي للبدء."
        : "أدخل اسم المستخدم وكلمة المرور للمتابعة.";

    public string ActionButtonText => IsFirstRunSetup ? "إنشاء حساب المشرف والدخول" : "تسجيل الدخول";

    public string Username
    {
        get => _username;
        set
        {
            if (SetProperty(ref _username, value))
            {
                ErrorMessage = string.Empty;
            }
        }
    }

    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (SetProperty(ref _displayName, value))
            {
                ErrorMessage = string.Empty;
            }
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
            {
                ErrorMessage = string.Empty;
            }
        }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (SetProperty(ref _confirmPassword, value))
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

    public AsyncRelayCommand SubmitCommand { get; }

    public async Task InitializeAsync()
    {
        IsFirstRunSetup = !await _services.AuthService.HasAnyUsersAsync();
        Password = string.Empty;
        ConfirmPassword = string.Empty;
        ErrorMessage = string.Empty;
    }

    private async Task SubmitAsync()
    {
        ErrorMessage = string.Empty;
        try
        {
            if (IsFirstRunSetup)
            {
                var admin = await _services.AuthService.RegisterFirstAdminAsync(
                    Username,
                    DisplayName,
                    Password,
                    ConfirmPassword);
                _services.CurrentUser = admin;
            }
            else
            {
                var user = await _services.AuthService.AuthenticateAsync(Username, Password);
                _services.CurrentUser = user;
            }

            Authenticated?.Invoke();
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private void HandleError(Exception ex)
        => ErrorMessage = ex is DomainException ? ex.Message : $"حدث خطأ غير متوقع: {ex.Message}";
}
