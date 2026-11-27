using System.Collections.ObjectModel;
using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed class UsersViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Action? _onCurrentUserUpdated;

    private UserAccount? _selectedUser;
    private bool _isEditMode;
    private long _editingUserId;

    private string _username = string.Empty;
    private string _displayName = string.Empty;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private bool _isAdmin;
    private bool _canPatients;
    private bool _canSubscriptions;
    private bool _canReports;
    private bool _canUserManagement;
    private bool _isActive = true;
    private string _errorMessage = string.Empty;

    public UsersViewModel(AppServices services, Action? onCurrentUserUpdated = null)
    {
        _services = services;
        _onCurrentUserUpdated = onCurrentUserUpdated;
        Users = new ObservableCollection<UserAccount>();

        NewUserCommand = new RelayCommand(ClearForm);
        SaveCommand = new AsyncRelayCommand(SaveAsync, onError: HandleError);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsEditMode, HandleError);
    }

    public ObservableCollection<UserAccount> Users { get; }

    public RelayCommand NewUserCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }

    public UserAccount? SelectedUser
    {
        get => _selectedUser;
        set
        {
            if (SetProperty(ref _selectedUser, value))
            {
                if (value is not null)
                {
                    LoadUserIntoForm(value);
                }
                DeleteCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool IsEditMode
    {
        get => _isEditMode;
        private set
        {
            if (SetProperty(ref _isEditMode, value))
            {
                OnPropertyChanged(nameof(FormHeaderText));
                OnPropertyChanged(nameof(SaveButtonText));
                OnPropertyChanged(nameof(PasswordHintText));
                DeleteCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string FormHeaderText => IsEditMode ? "تعديل حساب مستخدم" : "إضافة مستخدم جديد";
    public string SaveButtonText => IsEditMode ? "حفظ التعديلات" : "إضافة المستخدم";
    public string PasswordHintText => IsEditMode ? "كلمة المرور الجديدة (اتركها فارغة للإبقاء على الحالية)" : "كلمة المرور *";

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }

    public bool IsAdmin
    {
        get => _isAdmin;
        set
        {
            if (SetProperty(ref _isAdmin, value))
            {
                if (value)
                {
                    CanPatients = true;
                    CanSubscriptions = true;
                    CanReports = true;
                    CanUserManagement = true;
                }
                OnPropertyChanged(nameof(AreGranularPermissionsEnabled));
            }
        }
    }

    public bool AreGranularPermissionsEnabled => !IsAdmin;

    public bool CanPatients { get => _canPatients; set => SetProperty(ref _canPatients, value); }
    public bool CanSubscriptions { get => _canSubscriptions; set => SetProperty(ref _canSubscriptions, value); }
    public bool CanReports { get => _canReports; set => SetProperty(ref _canReports, value); }
    public bool CanUserManagement { get => _canUserManagement; set => SetProperty(ref _canUserManagement, value); }
    public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public async Task LoadAsync(long? reselectId = null)
    {
        if (_services.CurrentUser is null)
        {
            return;
        }

        var list = await _services.AuthService.GetAllUsersAsync(_services.CurrentUser);
        Users.Clear();
        foreach (var u in list)
        {
            Users.Add(u);
        }

        if (reselectId.HasValue)
        {
            SelectedUser = Users.FirstOrDefault(u => u.Id == reselectId.Value);
        }
    }

    private void LoadUserIntoForm(UserAccount user)
    {
        ErrorMessage = string.Empty;
        _editingUserId = user.Id;
        IsEditMode = true;

        Username = user.Username;
        DisplayName = user.DisplayName;
        IsActive = user.IsActive;
        IsAdmin = user.IsAdmin;
        if (!user.IsAdmin)
        {
            CanPatients = (user.Permissions & UserPermissions.Patients) == UserPermissions.Patients;
            CanSubscriptions = (user.Permissions & UserPermissions.Subscriptions) == UserPermissions.Subscriptions;
            CanReports = (user.Permissions & UserPermissions.Reports) == UserPermissions.Reports;
            CanUserManagement = (user.Permissions & UserPermissions.UserManagement) == UserPermissions.UserManagement;
        }

        Password = string.Empty;
        ConfirmPassword = string.Empty;
    }

    public void ClearForm()
    {
        ErrorMessage = string.Empty;
        _editingUserId = 0;
        SelectedUser = null;
        IsEditMode = false;

        Username = string.Empty;
        DisplayName = string.Empty;
        IsAdmin = false;
        CanPatients = true;
        CanSubscriptions = true;
        CanReports = false;
        CanUserManagement = false;
        IsActive = true;

        Password = string.Empty;
        ConfirmPassword = string.Empty;
    }

    private UserPermissions CollectPermissions()
    {
        if (IsAdmin)
        {
            return UserPermissions.All;
        }

        var perms = UserPermissions.None;
        if (CanPatients) perms |= UserPermissions.Patients;
        if (CanSubscriptions) perms |= UserPermissions.Subscriptions;
        if (CanReports) perms |= UserPermissions.Reports;
        if (CanUserManagement) perms |= UserPermissions.UserManagement;
        return perms;
    }

    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        if (_services.CurrentUser is null)
        {
            return;
        }

        try
        {
            var perms = CollectPermissions();
            if (IsEditMode)
            {
                var updated = await _services.AuthService.UpdateUserAsync(
                    _services.CurrentUser,
                    _editingUserId,
                    Username,
                    DisplayName,
                    Password,
                    ConfirmPassword,
                    IsAdmin,
                    perms,
                    IsActive);

                if (_services.CurrentUser.Id == updated.Id)
                {
                    _services.CurrentUser = updated;
                    _onCurrentUserUpdated?.Invoke();
                }

                await LoadAsync(updated.Id);
                Password = string.Empty;
                ConfirmPassword = string.Empty;
                _services.DialogService.ShowInfo("تم تعديل بيانات المستخدم بنجاح.");
            }
            else
            {
                var created = await _services.AuthService.CreateUserAsync(
                    _services.CurrentUser,
                    Username,
                    DisplayName,
                    Password,
                    ConfirmPassword,
                    IsAdmin,
                    perms);

                await LoadAsync(created.Id);
                Password = string.Empty;
                ConfirmPassword = string.Empty;
                _services.DialogService.ShowInfo("تمت إضافة المستخدم بنجاح.");
            }
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task DeleteAsync()
    {
        if (!IsEditMode || SelectedUser is null || _services.CurrentUser is null)
        {
            return;
        }

        var target = SelectedUser;
        if (!_services.DialogService.Confirm($"هل أنت متأكد من حذف حساب المستخدم \"{target.Username}\"؟"))
        {
            return;
        }

        try
        {
            await _services.AuthService.DeleteUserAsync(_services.CurrentUser, target.Id);
            await LoadAsync();
            ClearForm();
            _services.DialogService.ShowInfo("تم حذف المستخدم بنجاح.");
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private void HandleError(Exception ex)
        => ErrorMessage = ex is DomainException ? ex.Message : $"حدث خطأ: {ex.Message}";
}
