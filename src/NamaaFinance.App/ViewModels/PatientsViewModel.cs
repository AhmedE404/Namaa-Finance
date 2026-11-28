using System.Collections.ObjectModel;
using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed class SelectableSessionItem : ObservableObject
{
    private bool _isSelected;

    public SelectableSessionItem(SessionTypeFlags flag, string displayName)
    {
        Flag = flag;
        DisplayName = displayName;
    }

    public SessionTypeFlags Flag { get; }
    public string DisplayName { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class PatientsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Func<Patient, Task> _openSubscriptions;
    private CancellationTokenSource? _searchCts;
    private bool _isUpdatingList;

    private string _searchText = string.Empty;
    private ClinicShift? _filterShift;
    private bool _includeArchived;
    private Patient? _selectedPatient;
    private bool _isEditMode;
    private long _editingPatientId;

    private string _fullName = string.Empty;
    private string _fileNumber = string.Empty;
    private string _mobile1 = string.Empty;
    private string _mobile2 = string.Empty;
    private string _landline = string.Empty;
    private string _tariffRegulation = string.Empty;
    private string _address = string.Empty;
    private DateTime? _birthDate = DateTime.Today.AddYears(-6);
    private ClinicShift? _formShift;
    private string _notes = string.Empty;
    private string _auditInfo = string.Empty;
    private string _errorMessage = string.Empty;

    public PatientsViewModel(AppServices services, Func<Patient, Task> openSubscriptions)
    {
        _services = services;
        _openSubscriptions = openSubscriptions;

        Patients = new ObservableCollection<Patient>();
        SessionOptions = new ObservableCollection<SelectableSessionItem>(
            ClinicCatalog.SessionTypes.Select(s => new SelectableSessionItem(s.Value, s.DisplayName)));

        NewPatientCommand = new RelayCommand(ClearForm);
        SaveCommand = new AsyncRelayCommand(SaveAsync, onError: HandleError);
        ArchiveToggleCommand = new AsyncRelayCommand(ToggleArchiveAsync, () => IsEditMode, HandleError);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsEditMode, HandleError);
        OpenSubscriptionsCommand = new AsyncRelayCommand(
            OpenSubscriptionsAsync,
            () => IsEditMode && SelectedPatient is not null && !SelectedPatient.IsArchived && _services.CurrentUser?.HasPermission(UserPermissions.Subscriptions) == true,
            HandleError);
        RefreshCommand = new AsyncRelayCommand(() => LoadAsync(), onError: HandleError);
    }

    public ObservableCollection<Patient> Patients { get; }
    public ObservableCollection<SelectableSessionItem> SessionOptions { get; }

    public RelayCommand NewPatientCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand ArchiveToggleCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand OpenSubscriptionsCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                _ = DebounceSearchAsync();
            }
        }
    }

    public bool IncludeArchived
    {
        get => _includeArchived;
        set
        {
            if (SetProperty(ref _includeArchived, value))
            {
                _ = LoadSafeAsync();
            }
        }
    }

    public bool IsFilterAll
    {
        get => _filterShift is null;
        set { if (value) SetShiftFilter(null); }
    }

    public bool IsFilterSatMorning
    {
        get => _filterShift == ClinicShift.SaturdayMorning;
        set { if (value) SetShiftFilter(ClinicShift.SaturdayMorning); }
    }

    public bool IsFilterSatEvening
    {
        get => _filterShift == ClinicShift.SaturdayEvening;
        set { if (value) SetShiftFilter(ClinicShift.SaturdayEvening); }
    }

    public bool IsFilterSunMorning
    {
        get => _filterShift == ClinicShift.SundayMorning;
        set { if (value) SetShiftFilter(ClinicShift.SundayMorning); }
    }

    public bool IsFilterSunEvening
    {
        get => _filterShift == ClinicShift.SundayEvening;
        set { if (value) SetShiftFilter(ClinicShift.SundayEvening); }
    }

    public Patient? SelectedPatient
    {
        get => _selectedPatient;
        set
        {
            if (SetProperty(ref _selectedPatient, value))
            {
                if (!_isUpdatingList && value is not null)
                {
                    LoadPatientIntoForm(value);
                }
                OnPropertyChanged(nameof(IsSelectedPatientArchived));
                ArchiveToggleCommand.NotifyCanExecuteChanged();
                DeleteCommand.NotifyCanExecuteChanged();
                OpenSubscriptionsCommand.NotifyCanExecuteChanged();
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
                OnPropertyChanged(nameof(ArchiveButtonText));
                OnPropertyChanged(nameof(IsSelectedPatientArchived));
                ArchiveToggleCommand.NotifyCanExecuteChanged();
                DeleteCommand.NotifyCanExecuteChanged();
                OpenSubscriptionsCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool IsSelectedPatientArchived => IsEditMode && SelectedPatient?.IsArchived == true;

    public string FormHeaderText => IsEditMode ? "تعديل بيانات المريض" : "إضافة مريض جديد";
    public string SaveButtonText => IsEditMode ? "حفظ التعديلات" : "إضافة المريض";
    public string ArchiveButtonText => SelectedPatient?.IsArchived == true ? "استعادة من الأرشيف" : "أرشفة الملف";
    public string PatientsCountText => $"عدد الحالات المعروضة: {Patients.Count}";

    public string FullName { get => _fullName; set => SetProperty(ref _fullName, value); }
    public string FileNumber { get => _fileNumber; set => SetProperty(ref _fileNumber, value); }
    public string Mobile1 { get => _mobile1; set => SetProperty(ref _mobile1, value); }
    public string Mobile2 { get => _mobile2; set => SetProperty(ref _mobile2, value); }
    public string Landline { get => _landline; set => SetProperty(ref _landline, value); }
    public string TariffRegulation { get => _tariffRegulation; set => SetProperty(ref _tariffRegulation, value); }
    public string Address { get => _address; set => SetProperty(ref _address, value); }
    public DateTime? BirthDate { get => _birthDate; set => SetProperty(ref _birthDate, value); }
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public string AuditInfo { get => _auditInfo; private set => SetProperty(ref _auditInfo, value); }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public bool IsFormShiftSatMorning
    {
        get => _formShift == ClinicShift.SaturdayMorning;
        set { if (value) SetFormShift(ClinicShift.SaturdayMorning); }
    }

    public bool IsFormShiftSatEvening
    {
        get => _formShift == ClinicShift.SaturdayEvening;
        set { if (value) SetFormShift(ClinicShift.SaturdayEvening); }
    }

    public bool IsFormShiftSunMorning
    {
        get => _formShift == ClinicShift.SundayMorning;
        set { if (value) SetFormShift(ClinicShift.SundayMorning); }
    }

    public bool IsFormShiftSunEvening
    {
        get => _formShift == ClinicShift.SundayEvening;
        set { if (value) SetFormShift(ClinicShift.SundayEvening); }
    }

    public Task LoadAsync(long? reselectId = null) => ExecuteSearchAsync(reselectId, delayMs: 0);

    private Task DebounceSearchAsync() => ExecuteSearchAsync(null, delayMs: 180);

    private async Task LoadSafeAsync()
    {
        try
        {
            await LoadAsync();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
    }

    private async Task ExecuteSearchAsync(long? reselectId, int delayMs)
    {
        var previousCts = _searchCts;
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        previousCts?.Cancel();
        var ct = cts.Token;

        try
        {
            if (delayMs > 0)
            {
                await Task.Delay(delayMs, ct);
            }

            var list = await _services.PatientService.SearchAsync(SearchText, _filterShift, IncludeArchived, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var targetId = reselectId ?? _selectedPatient?.Id;
            _isUpdatingList = true;
            try
            {
                Patients.Clear();
                foreach (var p in list)
                {
                    Patients.Add(p);
                }
            }
            finally
            {
                _isUpdatingList = false;
            }

            OnPropertyChanged(nameof(PatientsCountText));

            if (targetId.HasValue)
            {
                var match = Patients.FirstOrDefault(p => p.Id == targetId.Value);
                if (match is not null)
                {
                    SelectedPatient = match;
                }
                else if (reselectId.HasValue || IsEditMode)
                {
                    ClearForm();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
        finally
        {
            if (ReferenceEquals(_searchCts, cts))
            {
                _searchCts = null;
            }
            cts.Dispose();
        }
    }

    private void SetShiftFilter(ClinicShift? shift)
    {
        _filterShift = shift;
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterSatMorning));
        OnPropertyChanged(nameof(IsFilterSatEvening));
        OnPropertyChanged(nameof(IsFilterSunMorning));
        OnPropertyChanged(nameof(IsFilterSunEvening));
        _ = LoadSafeAsync();
    }

    private void SetFormShift(ClinicShift? shift)
    {
        _formShift = shift;
        OnPropertyChanged(nameof(IsFormShiftSatMorning));
        OnPropertyChanged(nameof(IsFormShiftSatEvening));
        OnPropertyChanged(nameof(IsFormShiftSunMorning));
        OnPropertyChanged(nameof(IsFormShiftSunEvening));
    }

    private void LoadPatientIntoForm(Patient patient)
    {
        ErrorMessage = string.Empty;
        _editingPatientId = patient.Id;
        IsEditMode = true;

        FullName = patient.FullName;
        FileNumber = patient.FileNumber;
        Mobile1 = patient.Mobile1;
        Mobile2 = patient.Mobile2 ?? string.Empty;
        Landline = patient.Landline ?? string.Empty;
        TariffRegulation = patient.TariffRegulation;
        Address = patient.Address;
        BirthDate = patient.BirthDate;
        Notes = patient.Notes ?? string.Empty;
        SetFormShift(patient.Shift);

        foreach (var item in SessionOptions)
        {
            item.IsSelected = (patient.SessionTypes & item.Flag) == item.Flag;
        }

        AuditInfo = $"أُضيف بواسطة {patient.CreatedByUser} ({patient.CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}) | آخر تعديل بواسطة {patient.UpdatedByUser} ({patient.UpdatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm})";
        OnPropertyChanged(nameof(ArchiveButtonText));
        OnPropertyChanged(nameof(IsSelectedPatientArchived));
    }

    public void ClearForm()
    {
        ErrorMessage = string.Empty;
        _editingPatientId = 0;
        SelectedPatient = null;
        IsEditMode = false;

        FullName = string.Empty;
        FileNumber = string.Empty;
        Mobile1 = string.Empty;
        Mobile2 = string.Empty;
        Landline = string.Empty;
        TariffRegulation = string.Empty;
        Address = string.Empty;
        BirthDate = DateTime.Today.AddYears(-6);
        Notes = string.Empty;
        AuditInfo = string.Empty;
        SetFormShift(null);

        foreach (var item in SessionOptions)
        {
            item.IsSelected = false;
        }
    }

    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        if (_services.CurrentUser is null)
        {
            return;
        }

        if (!BirthDate.HasValue)
        {
            ErrorMessage = "يرجى تحديد تاريخ الميلاد.";
            return;
        }

        if (_formShift is null)
        {
            ErrorMessage = "يجب تحديد الشيفت.";
            return;
        }

        var selectedSessions = SessionTypeFlags.None;
        foreach (var item in SessionOptions)
        {
            if (item.IsSelected)
            {
                selectedSessions |= item.Flag;
            }
        }

        var patient = new Patient
        {
            Id = _editingPatientId,
            FullName = FullName,
            FileNumber = FileNumber,
            Mobile1 = Mobile1,
            Mobile2 = Mobile2,
            Landline = Landline,
            TariffRegulation = TariffRegulation,
            Address = Address,
            BirthDate = BirthDate.Value,
            Shift = _formShift.Value,
            SessionTypes = selectedSessions,
            Notes = Notes
        };

        try
        {
            if (IsEditMode)
            {
                var updated = await _services.PatientService.UpdateAsync(_services.CurrentUser, patient);
                await LoadAsync(updated.Id);
                _services.DialogService.ShowInfo("تم تعديل بيانات المريض بنجاح.");
            }
            else
            {
                var created = await _services.PatientService.CreateAsync(_services.CurrentUser, patient);
                await LoadAsync(created.Id);
                _services.DialogService.ShowInfo("تمت إضافة المريض بنجاح.");
            }
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task ToggleArchiveAsync()
    {
        if (!IsEditMode || SelectedPatient is null || _services.CurrentUser is null)
        {
            return;
        }

        var patient = SelectedPatient;
        var actionText = patient.IsArchived ? "استعادة" : "أرشفة";
        if (!_services.DialogService.Confirm($"هل تريد {actionText} ملف المريض \"{patient.FullName}\"؟"))
        {
            return;
        }

        try
        {
            if (patient.IsArchived)
            {
                await _services.PatientService.RestoreAsync(_services.CurrentUser, patient.Id);
            }
            else
            {
                await _services.PatientService.ArchiveAsync(_services.CurrentUser, patient.Id);
            }

            await LoadAsync();
            ClearForm();
            _services.DialogService.ShowInfo($"تمت {actionText} الملف بنجاح.");
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task DeleteAsync()
    {
        if (!IsEditMode || SelectedPatient is null || _services.CurrentUser is null)
        {
            return;
        }

        var patient = SelectedPatient;
        if (!_services.DialogService.Confirm($"هل أنت متأكد من حذف ملف المريض \"{patient.FullName}\" نهائياً؟"))
        {
            return;
        }

        try
        {
            await _services.PatientService.DeleteAsync(_services.CurrentUser, patient.Id);
            await LoadAsync();
            ClearForm();
            _services.DialogService.ShowInfo("تم حذف ملف المريض بنجاح.");
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task OpenSubscriptionsAsync()
    {
        if (SelectedPatient is not null)
        {
            await _openSubscriptions(SelectedPatient);
        }
    }

    private void HandleError(Exception ex)
        => ErrorMessage = ex is DomainException ? ex.Message : $"حدث خطأ: {ex.Message}";
}
