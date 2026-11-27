using NamaaFinance.App.Infrastructure;
using NamaaFinance.App.Views;
using NamaaFinance.Core.Models;

namespace NamaaFinance.App.ViewModels;

public enum AppSection
{
    Patients,
    Subscriptions,
    Reports,
    Users,
    Settings
}

public sealed class MainViewModel : ObservableObject
{
    private readonly AppServices _services;
    private string _clinicName = string.Empty;
    private AppSection _activeSection;
    private object? _currentContentViewModel;
    private int _navigationVersion;

    public MainViewModel(AppServices services)
    {
        _services = services;
        _clinicName = services.CurrentSettings.ClinicName;

        PatientsVm = new PatientsViewModel(services, OpenSubscriptionsForPatientAsync);
        SubscriptionsVm = new SubscriptionsViewModel(services, ReturnToPatientsAsync);
        ReportsVm = new ReportsViewModel(services);
        UsersVm = new UsersViewModel(services, RefreshCurrentUserHeader);
        SettingsVm = new SettingsViewModel(services, RefreshClinicHeaderAndDataAsync, HandleDatabaseRestoredAsync);

        ChangePasswordCommand = new RelayCommand(OpenChangePasswordDialog);
        SwitchUserCommand = new RelayCommand(() => SwitchUserRequested?.Invoke());
    }

    public event Action? SwitchUserRequested;

    public PatientsViewModel PatientsVm { get; }
    public SubscriptionsViewModel SubscriptionsVm { get; }
    public ReportsViewModel ReportsVm { get; }
    public UsersViewModel UsersVm { get; }
    public SettingsViewModel SettingsVm { get; }

    public RelayCommand ChangePasswordCommand { get; }
    public RelayCommand SwitchUserCommand { get; }

    public UserAccount CurrentUser => _services.CurrentUser
        ?? throw new InvalidOperationException("No active user.");

    public string CurrentUserName => CurrentUser.DisplayName;
    public string CurrentUserRole => CurrentUser.RoleSummary;

    public bool CanAccessPatients => CurrentUser.HasPermission(UserPermissions.Patients);
    public bool CanAccessSubscriptions => CurrentUser.HasPermission(UserPermissions.Subscriptions);
    public bool CanAccessReports => CurrentUser.HasPermission(UserPermissions.Reports);
    public bool CanAccessUsers => CurrentUser.HasPermission(UserPermissions.UserManagement);
    public bool CanAccessSettings => CurrentUser.IsAdmin;

    public string ClinicName
    {
        get => _clinicName;
        private set => SetProperty(ref _clinicName, value);
    }

    public bool IsPatientsSelected
    {
        get => _activeSection == AppSection.Patients;
        set { if (value) _ = NavigateSafeAsync(AppSection.Patients); }
    }

    public bool IsSubscriptionsSelected
    {
        get => _activeSection == AppSection.Subscriptions;
        set { if (value) _ = NavigateSafeAsync(AppSection.Subscriptions); }
    }

    public bool IsReportsSelected
    {
        get => _activeSection == AppSection.Reports;
        set { if (value) _ = NavigateSafeAsync(AppSection.Reports); }
    }

    public bool IsUsersSelected
    {
        get => _activeSection == AppSection.Users;
        set { if (value) _ = NavigateSafeAsync(AppSection.Users); }
    }

    public bool IsSettingsSelected
    {
        get => _activeSection == AppSection.Settings;
        set { if (value) _ = NavigateSafeAsync(AppSection.Settings); }
    }

    public object? CurrentContentViewModel
    {
        get => _currentContentViewModel;
        private set => SetProperty(ref _currentContentViewModel, value);
    }

    public async Task InitializeAsync()
    {
        if (CanAccessPatients)
        {
            await NavigateToAsync(AppSection.Patients);
        }
        else if (CanAccessSubscriptions)
        {
            await NavigateToAsync(AppSection.Subscriptions);
        }
        else if (CanAccessReports)
        {
            await NavigateToAsync(AppSection.Reports);
        }
        else if (CanAccessUsers)
        {
            await NavigateToAsync(AppSection.Users);
        }
        else if (CanAccessSettings)
        {
            await NavigateToAsync(AppSection.Settings);
        }
    }

    private async Task NavigateSafeAsync(AppSection section)
    {
        try
        {
            await NavigateToAsync(section);
        }
        catch (Exception ex)
        {
            _services.DialogService.ShowError($"تعذر تحميل الشاشة المطلوبة:\n{ex.Message}");
        }
    }

    private async Task NavigateToAsync(AppSection section)
    {
        var version = Interlocked.Increment(ref _navigationVersion);
        SetActiveSection(section);

        switch (section)
        {
            case AppSection.Patients:
                await PatientsVm.LoadAsync();
                if (version == _navigationVersion) CurrentContentViewModel = PatientsVm;
                break;
            case AppSection.Subscriptions:
                await SubscriptionsVm.LoadAsync();
                if (version == _navigationVersion) CurrentContentViewModel = SubscriptionsVm;
                break;
            case AppSection.Reports:
                await ReportsVm.LoadAsync();
                if (version == _navigationVersion) CurrentContentViewModel = ReportsVm;
                break;
            case AppSection.Users:
                await UsersVm.LoadAsync();
                if (version == _navigationVersion) CurrentContentViewModel = UsersVm;
                break;
            case AppSection.Settings:
                await SettingsVm.LoadAsync();
                if (version == _navigationVersion) CurrentContentViewModel = SettingsVm;
                break;
        }
    }

    private async Task OpenSubscriptionsForPatientAsync(Patient patient)
    {
        if (!CanAccessSubscriptions)
        {
            _services.DialogService.ShowError("ليست لديك صلاحية فتح شاشة الاشتراكات.", "الصلاحيات");
            return;
        }

        var version = Interlocked.Increment(ref _navigationVersion);
        SetActiveSection(AppSection.Subscriptions);

        await SubscriptionsVm.LoadForPatientAsync(patient.Id);
        if (version == _navigationVersion)
        {
            CurrentContentViewModel = SubscriptionsVm;
        }
    }

    private void SetActiveSection(AppSection section)
    {
        _activeSection = section;
        OnPropertyChanged(nameof(IsPatientsSelected));
        OnPropertyChanged(nameof(IsSubscriptionsSelected));
        OnPropertyChanged(nameof(IsReportsSelected));
        OnPropertyChanged(nameof(IsUsersSelected));
        OnPropertyChanged(nameof(IsSettingsSelected));
    }

    private Task ReturnToPatientsAsync()
        => CanAccessPatients ? NavigateToAsync(AppSection.Patients) : Task.CompletedTask;

    private void OpenChangePasswordDialog()
    {
        var vm = new ChangePasswordViewModel(_services);
        var dlg = new ChangePasswordWindow(vm);
        if (System.Windows.Application.Current.MainWindow is { } owner && owner != dlg)
        {
            dlg.Owner = owner;
        }
        dlg.ShowDialog();
    }

    private async Task RefreshClinicHeaderAndDataAsync()
    {
        _services.CurrentSettings = await _services.SettingsRepository.GetAsync();
        ClinicName = _services.CurrentSettings.ClinicName;
    }

    private async Task<bool> HandleDatabaseRestoredAsync()
    {
        await _services.DatabaseInitializer.InitializeAsync();
        await RefreshClinicHeaderAndDataAsync();

        PatientsVm.ClearForm();
        SubscriptionsVm.ClearForm();
        UsersVm.ClearForm();

        var restoredUser = await _services.UserRepository.GetByUsernameAsync(CurrentUser.Username);
        if (restoredUser is null || !restoredUser.IsActive || !restoredUser.IsAdmin)
        {
            _services.DialogService.ShowInfo(
                "تمت استعادة النسخة الاحتياطية بنجاح. يرجى تسجيل الدخول مجدداً بحساب من النسخة المستعادة.",
                "استعادة البيانات");
            SwitchUserRequested?.Invoke();
            return false;
        }

        _services.CurrentUser = restoredUser;
        RefreshCurrentUserHeader();
        await SettingsVm.LoadAsync();
        return true;
    }

    private void RefreshCurrentUserHeader()
    {
        OnPropertyChanged(nameof(CurrentUser));
        OnPropertyChanged(nameof(CurrentUserName));
        OnPropertyChanged(nameof(CurrentUserRole));
        OnPropertyChanged(nameof(CanAccessPatients));
        OnPropertyChanged(nameof(CanAccessSubscriptions));
        OnPropertyChanged(nameof(CanAccessReports));
        OnPropertyChanged(nameof(CanAccessUsers));
        OnPropertyChanged(nameof(CanAccessSettings));
    }
}
