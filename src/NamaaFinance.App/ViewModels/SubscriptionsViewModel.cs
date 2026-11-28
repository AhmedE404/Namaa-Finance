using System.Collections.ObjectModel;
using System.Globalization;
using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Services;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed class SubscriptionListItem
{
    public SubscriptionListItem(Subscription subscription, DateTime localToday, int expiringWarningDays)
    {
        Subscription = subscription;
        Status = subscription.GetStatus(localToday, expiringWarningDays);
        StatusLabel = subscription.GetStatusLabel(localToday, expiringWarningDays);
    }

    public Subscription Subscription { get; }
    public SubscriptionStatus Status { get; }
    public string StatusLabel { get; }
}

public sealed class SubscriptionsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly Func<Task> _returnToPatients;
    private CancellationTokenSource? _loadCts;
    private bool _isReloadingPatients;

    private Patient? _selectedPatient;
    private SubscriptionListItem? _selectedSubscriptionItem;
    private bool _isEditMode;
    private long _editingSubscriptionId;

    private SubscriptionType _subscriptionType = SubscriptionType.Regular;
    private DateTime? _startDate = DateTime.Today;
    private DateTime? _endDate = DateTime.Today.AddMonths(1);
    private string _excuseDaysText = "0";
    private bool _autoCalculateExtendedEnd = true;
    private DateTime? _extendedEndDate = DateTime.Today.AddMonths(1);
    private string _paidAmountText = string.Empty;
    private string _remainingAmountText = "0";
    private string _receptionistName = string.Empty;
    private string _notes = string.Empty;
    private string _auditInfo = string.Empty;
    private string _errorMessage = string.Empty;
    private decimal _patientTotalPaid;
    private decimal _patientTotalRemaining;

    public SubscriptionsViewModel(AppServices services, Func<Task> returnToPatients)
    {
        _services = services;
        _returnToPatients = returnToPatients;

        Patients = new ObservableCollection<Patient>();
        Subscriptions = new ObservableCollection<SubscriptionListItem>();

        NewSubscriptionCommand = new RelayCommand(ClearForm);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => SelectedPatient is not null, HandleError);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsEditMode, HandleError);
        BackToPatientsCommand = new AsyncRelayCommand(_returnToPatients, onError: HandleError);
    }

    public ObservableCollection<Patient> Patients { get; }
    public ObservableCollection<SubscriptionListItem> Subscriptions { get; }

    public RelayCommand NewSubscriptionCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand BackToPatientsCommand { get; }

    public Patient? SelectedPatient
    {
        get => _selectedPatient;
        set
        {
            if (SetProperty(ref _selectedPatient, value))
            {
                OnPropertyChanged(nameof(HasSelectedPatient));
                OnPropertyChanged(nameof(SelectedPatientHeader));
                SaveCommand.NotifyCanExecuteChanged();
                if (!_isReloadingPatients)
                {
                    _ = LoadSubscriptionsSafeAsync();
                }
            }
        }
    }

    public bool HasPatients => Patients.Count > 0;
    public bool HasNoPatients => Patients.Count == 0;
    public bool HasSelectedPatient => SelectedPatient is not null;

    public string SelectedPatientHeader => SelectedPatient is null
        ? "لم يتم اختيار مريض"
        : $"{SelectedPatient.FullName} — ملف رقم: {SelectedPatient.FileNumber} — {SelectedPatient.ShiftDisplayName}";

    public SubscriptionListItem? SelectedSubscriptionItem
    {
        get => _selectedSubscriptionItem;
        set
        {
            if (SetProperty(ref _selectedSubscriptionItem, value) && value is not null)
            {
                LoadSubscriptionIntoForm(value.Subscription);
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
                DeleteCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string FormHeaderText => IsEditMode ? "تعديل الاشتراك المحدد" : "إضافة اشتراك جديد";
    public string SaveButtonText => IsEditMode ? "حفظ التعديلات" : "إضافة الاشتراك";

    public bool IsRegularType
    {
        get => _subscriptionType == SubscriptionType.Regular;
        set { if (value) SetSubscriptionType(SubscriptionType.Regular); }
    }

    public bool IsIntensiveType
    {
        get => _subscriptionType == SubscriptionType.Intensive;
        set { if (value) SetSubscriptionType(SubscriptionType.Intensive); }
    }

    public DateTime? StartDate
    {
        get => _startDate;
        set => SetProperty(ref _startDate, value);
    }

    public DateTime? EndDate
    {
        get => _endDate;
        set
        {
            if (SetProperty(ref _endDate, value))
            {
                RecalculateExtendedEndIfEnabled();
            }
        }
    }

    public string ExcuseDaysText
    {
        get => _excuseDaysText;
        set
        {
            if (SetProperty(ref _excuseDaysText, value))
            {
                RecalculateExtendedEndIfEnabled();
            }
        }
    }

    public bool AutoCalculateExtendedEnd
    {
        get => _autoCalculateExtendedEnd;
        set
        {
            if (SetProperty(ref _autoCalculateExtendedEnd, value))
            {
                OnPropertyChanged(nameof(IsManualExtendedEndEnabled));
                RecalculateExtendedEndIfEnabled();
            }
        }
    }

    public bool IsManualExtendedEndEnabled => !AutoCalculateExtendedEnd;

    public DateTime? ExtendedEndDate
    {
        get => _extendedEndDate;
        set => SetProperty(ref _extendedEndDate, value);
    }

    public string PaidAmountText
    {
        get => _paidAmountText;
        set
        {
            if (SetProperty(ref _paidAmountText, value))
            {
                OnPropertyChanged(nameof(FormTotalAmount));
            }
        }
    }

    public string RemainingAmountText
    {
        get => _remainingAmountText;
        set
        {
            if (SetProperty(ref _remainingAmountText, value))
            {
                OnPropertyChanged(nameof(FormTotalAmount));
            }
        }
    }

    public decimal FormTotalAmount
    {
        get
        {
            var paid = ClinicValidator.TryParseNonNegativeAmount(PaidAmountText, out var p) ? p : 0m;
            var remaining = ClinicValidator.TryParseNonNegativeAmount(RemainingAmountText, out var r) ? r : 0m;
            return paid + remaining;
        }
    }

    public string ReceptionistName { get => _receptionistName; set => SetProperty(ref _receptionistName, value); }
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public string AuditInfo { get => _auditInfo; private set => SetProperty(ref _auditInfo, value); }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }

    public decimal PatientTotalPaid
    {
        get => _patientTotalPaid;
        private set => SetProperty(ref _patientTotalPaid, value);
    }

    public decimal PatientTotalRemaining
    {
        get => _patientTotalRemaining;
        private set => SetProperty(ref _patientTotalRemaining, value);
    }

    public Task LoadAsync() => LoadPatientsListAsync(SelectedPatient?.Id);

    public Task LoadForPatientAsync(long patientId) => LoadPatientsListAsync(patientId);

    private async Task LoadPatientsListAsync(long? selectPatientId)
    {
        var previousPatientId = selectPatientId ?? _selectedPatient?.Id;
        var activePatients = await _services.PatientService.SearchAsync(null, null, includeArchived: false);

        _isReloadingPatients = true;
        try
        {
            Patients.Clear();
            foreach (var p in activePatients)
            {
                Patients.Add(p);
            }
            OnPropertyChanged(nameof(HasPatients));
            OnPropertyChanged(nameof(HasNoPatients));

            Patient? nextPatient = null;
            if (previousPatientId.HasValue)
            {
                nextPatient = Patients.FirstOrDefault(p => p.Id == previousPatientId.Value);
            }
            if (nextPatient is null && Patients.Count > 0)
            {
                nextPatient = Patients[0];
            }

            _selectedPatient = nextPatient;
            OnPropertyChanged(nameof(SelectedPatient));
            OnPropertyChanged(nameof(HasSelectedPatient));
            OnPropertyChanged(nameof(SelectedPatientHeader));
            SaveCommand.NotifyCanExecuteChanged();
        }
        finally
        {
            _isReloadingPatients = false;
        }

        if (string.IsNullOrWhiteSpace(ReceptionistName))
        {
            ReceptionistName = _services.CurrentUser?.DisplayName ?? string.Empty;
        }

        await LoadSubscriptionsForSelectedPatientAsync();
    }

    private async Task LoadSubscriptionsSafeAsync()
    {
        try
        {
            await LoadSubscriptionsForSelectedPatientAsync();
        }
        catch (Exception ex)
        {
            HandleError(ex);
        }
    }

    private async Task LoadSubscriptionsForSelectedPatientAsync(long? reselectSubId = null)
    {
        var previousCts = _loadCts;
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        previousCts?.Cancel();
        var ct = cts.Token;

        Subscriptions.Clear();
        PatientTotalPaid = 0;
        PatientTotalRemaining = 0;

        if (SelectedPatient is null)
        {
            ClearForm();
            if (ReferenceEquals(_loadCts, cts)) _loadCts = null;
            cts.Dispose();
            return;
        }

        try
        {
            var list = await _services.SubscriptionService.GetByPatientIdAsync(SelectedPatient.Id, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            var today = DateTime.Today;
            var warnDays = _services.CurrentSettings.ExpiringWarningDays;

            foreach (var sub in list)
            {
                Subscriptions.Add(new SubscriptionListItem(sub, today, warnDays));
            }

            PatientTotalPaid = list.Sum(s => s.PaidAmount);
            PatientTotalRemaining = list.Sum(s => s.RemainingAmount);

            if (reselectSubId.HasValue)
            {
                SelectedSubscriptionItem = Subscriptions.FirstOrDefault(x => x.Subscription.Id == reselectSubId.Value);
            }
            else
            {
                ClearForm();
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_loadCts, cts))
            {
                _loadCts = null;
            }
            cts.Dispose();
        }
    }

    private void SetSubscriptionType(SubscriptionType type)
    {
        _subscriptionType = type;
        OnPropertyChanged(nameof(IsRegularType));
        OnPropertyChanged(nameof(IsIntensiveType));
    }

    private void RecalculateExtendedEndIfEnabled()
    {
        if (!AutoCalculateExtendedEnd || !EndDate.HasValue)
        {
            return;
        }

        var daysText = ClinicValidator.NormalizeDigitsAndTrim(ExcuseDaysText);
        var days = int.TryParse(daysText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0
            ? parsed
            : 0;
        ExtendedEndDate = SubscriptionService.CalculateExtendedEndDate(EndDate.Value, days);
    }

    private void LoadSubscriptionIntoForm(Subscription sub)
    {
        ErrorMessage = string.Empty;
        _editingSubscriptionId = sub.Id;
        IsEditMode = true;

        SetSubscriptionType(sub.Type);
        _autoCalculateExtendedEnd = false;
        OnPropertyChanged(nameof(AutoCalculateExtendedEnd));
        OnPropertyChanged(nameof(IsManualExtendedEndEnabled));

        StartDate = sub.StartDate;
        EndDate = sub.EndDate;
        ExcuseDaysText = sub.ExcuseDays.ToString(CultureInfo.InvariantCulture);
        ExtendedEndDate = sub.ExtendedEndDate;
        PaidAmountText = sub.PaidAmount.ToString("0.##", CultureInfo.InvariantCulture);
        RemainingAmountText = sub.RemainingAmount.ToString("0.##", CultureInfo.InvariantCulture);
        ReceptionistName = sub.ReceptionistName;
        Notes = sub.Notes ?? string.Empty;
        AuditInfo = $"أُضيف بواسطة {sub.CreatedByUser} ({sub.CreatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}) | آخر تعديل بواسطة {sub.UpdatedByUser} ({sub.UpdatedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm})";
    }

    public void ClearForm()
    {
        ErrorMessage = string.Empty;
        _editingSubscriptionId = 0;
        _selectedSubscriptionItem = null;
        OnPropertyChanged(nameof(SelectedSubscriptionItem));
        IsEditMode = false;

        SetSubscriptionType(SubscriptionType.Regular);
        _autoCalculateExtendedEnd = true;
        OnPropertyChanged(nameof(AutoCalculateExtendedEnd));
        OnPropertyChanged(nameof(IsManualExtendedEndEnabled));

        StartDate = DateTime.Today;
        EndDate = DateTime.Today.AddMonths(1);
        ExcuseDaysText = "0";
        ExtendedEndDate = EndDate;
        PaidAmountText = string.Empty;
        RemainingAmountText = "0";
        ReceptionistName = _services.CurrentUser?.DisplayName ?? string.Empty;
        Notes = string.Empty;
        AuditInfo = string.Empty;
    }

    private async Task SaveAsync()
    {
        ErrorMessage = string.Empty;
        if (_services.CurrentUser is null || SelectedPatient is null)
        {
            return;
        }

        if (!StartDate.HasValue)
        {
            ErrorMessage = "يرجى تحديد تاريخ بداية الاشتراك.";
            return;
        }
        if (!EndDate.HasValue)
        {
            ErrorMessage = "يرجى تحديد تاريخ نهاية الاشتراك.";
            return;
        }
        if (!ExtendedEndDate.HasValue)
        {
            ErrorMessage = "يرجى تحديد تاريخ النهاية بعد الاعتذارات.";
            return;
        }

        if (!ClinicValidator.TryParseNonNegativeAmount(PaidAmountText, out var paid))
        {
            ErrorMessage = "أدخل قيمة صحيحة للمبلغ المدفوع.";
            return;
        }
        if (!ClinicValidator.TryParseNonNegativeAmount(RemainingAmountText, out var remaining))
        {
            ErrorMessage = "أدخل قيمة صحيحة للمبلغ الباقي.";
            return;
        }
        if (!ClinicValidator.TryParseNonNegativeInt(ExcuseDaysText, emptyAsZero: true, out var excuseDays))
        {
            ErrorMessage = "أدخل عدداً صحيحاً لأيام الاعتذارات.";
            return;
        }

        var sub = new Subscription
        {
            Id = _editingSubscriptionId,
            PatientId = SelectedPatient.Id,
            StartDate = StartDate.Value,
            EndDate = EndDate.Value,
            PaidAmount = paid,
            RemainingAmount = remaining,
            ExcuseDays = excuseDays,
            ExtendedEndDate = ExtendedEndDate.Value,
            Type = _subscriptionType,
            ReceptionistName = ReceptionistName,
            Notes = Notes
        };

        try
        {
            if (IsEditMode)
            {
                var updated = await _services.SubscriptionService.UpdateAsync(_services.CurrentUser, sub);
                await LoadSubscriptionsForSelectedPatientAsync(updated.Id);
                _services.DialogService.ShowInfo("تم تعديل الاشتراك بنجاح.");
            }
            else
            {
                var created = await _services.SubscriptionService.CreateAsync(_services.CurrentUser, sub);
                await LoadSubscriptionsForSelectedPatientAsync(created.Id);
                _services.DialogService.ShowInfo("تمت إضافة الاشتراك بنجاح.");
            }
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private async Task DeleteAsync()
    {
        if (!IsEditMode || SelectedSubscriptionItem is null || _services.CurrentUser is null)
        {
            return;
        }

        if (!_services.DialogService.Confirm("هل أنت متأكد من حذف هذا الاشتراك؟"))
        {
            return;
        }

        try
        {
            await _services.SubscriptionService.DeleteAsync(_services.CurrentUser, SelectedSubscriptionItem.Subscription.Id);
            await LoadSubscriptionsForSelectedPatientAsync();
            _services.DialogService.ShowInfo("تم حذف الاشتراك بنجاح.");
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private void HandleError(Exception ex)
        => ErrorMessage = ex is DomainException ? ex.Message : $"حدث خطأ: {ex.Message}";
}
