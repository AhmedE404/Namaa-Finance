using System.Collections.ObjectModel;
using System.IO;
using NamaaFinance.App.Infrastructure;
using NamaaFinance.Core.Models;
using NamaaFinance.Core.Services;
using NamaaFinance.Core.Validation;

namespace NamaaFinance.App.ViewModels;

public sealed record FilterOption<T>(string Label, T Value);

public sealed class ReportsViewModel : ObservableObject
{
    private readonly AppServices _services;
    private CancellationTokenSource? _queryCts;
    private bool _isResetting;

    private DateTime? _fromDate;
    private DateTime? _toDate;
    private FilterOption<ClinicShift?> _selectedShiftOption;
    private FilterOption<SubscriptionType?> _selectedTypeOption;
    private bool _onlyWithRemainingBalance;
    private bool _onlyExpiringSoon;
    private string _searchText = string.Empty;
    private string _errorMessage = string.Empty;
    private FinancialSummary _summary = new();

    public ReportsViewModel(AppServices services)
    {
        _services = services;

        var shifts = new List<FilterOption<ClinicShift?>> { new("كل الشيفتات", null) };
        shifts.AddRange(ClinicCatalog.Shifts.Select(s => new FilterOption<ClinicShift?>(s.DisplayName, s.Value)));
        ShiftOptions = shifts;
        _selectedShiftOption = ShiftOptions[0];

        var types = new List<FilterOption<SubscriptionType?>> { new("كل الأنواع", null) };
        types.AddRange(ClinicCatalog.SubscriptionTypes.Select(t => new FilterOption<SubscriptionType?>(t.DisplayName, t.Value)));
        SubscriptionTypeOptions = types;
        _selectedTypeOption = SubscriptionTypeOptions[0];

        Subscriptions = new ObservableCollection<SubscriptionListItem>();
        ByShift = new ObservableCollection<BreakdownRow>();
        BySubscriptionType = new ObservableCollection<BreakdownRow>();

        RefreshCommand = new AsyncRelayCommand(LoadAsync, onError: HandleError);
        ResetFiltersCommand = new AsyncRelayCommand(ResetFiltersAsync, onError: HandleError);
        ExportCsvCommand = new AsyncRelayCommand(ExportCsvAsync, () => Subscriptions.Count > 0, HandleError);
    }

    public IReadOnlyList<FilterOption<ClinicShift?>> ShiftOptions { get; }
    public IReadOnlyList<FilterOption<SubscriptionType?>> SubscriptionTypeOptions { get; }
    public ObservableCollection<SubscriptionListItem> Subscriptions { get; }
    public ObservableCollection<BreakdownRow> ByShift { get; }
    public ObservableCollection<BreakdownRow> BySubscriptionType { get; }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ResetFiltersCommand { get; }
    public AsyncRelayCommand ExportCsvCommand { get; }

    public DateTime? FromDate
    {
        get => _fromDate;
        set { if (SetProperty(ref _fromDate, value) && !_isResetting) _ = LoadSafeAsync(); }
    }

    public DateTime? ToDate
    {
        get => _toDate;
        set { if (SetProperty(ref _toDate, value) && !_isResetting) _ = LoadSafeAsync(); }
    }

    public FilterOption<ClinicShift?> SelectedShiftOption
    {
        get => _selectedShiftOption;
        set { if (SetProperty(ref _selectedShiftOption, value) && !_isResetting) _ = LoadSafeAsync(); }
    }

    public FilterOption<SubscriptionType?> SelectedTypeOption
    {
        get => _selectedTypeOption;
        set { if (SetProperty(ref _selectedTypeOption, value) && !_isResetting) _ = LoadSafeAsync(); }
    }

    public bool OnlyWithRemainingBalance
    {
        get => _onlyWithRemainingBalance;
        set { if (SetProperty(ref _onlyWithRemainingBalance, value) && !_isResetting) _ = LoadSafeAsync(); }
    }

    public bool OnlyExpiringSoon
    {
        get => _onlyExpiringSoon;
        set { if (SetProperty(ref _onlyExpiringSoon, value) && !_isResetting) _ = LoadSafeAsync(); }
    }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value) && !_isResetting) _ = DebounceLoadAsync(); }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public FinancialSummary Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public Task LoadAsync() => ExecuteLoadAsync(delayMs: 0);

    private Task DebounceLoadAsync() => ExecuteLoadAsync(delayMs: 180);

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

    private async Task ExecuteLoadAsync(int delayMs)
    {
        var previousCts = _queryCts;
        var cts = new CancellationTokenSource();
        _queryCts = cts;
        previousCts?.Cancel();
        var ct = cts.Token;

        ErrorMessage = string.Empty;
        try
        {
            if (delayMs > 0)
            {
                await Task.Delay(delayMs, ct);
            }

            var filter = BuildFilter();
            var today = DateTime.Today;
            var warnDays = _services.CurrentSettings.ExpiringWarningDays;

            var rows = await _services.SubscriptionService.QueryReportsAsync(filter, today, warnDays, ct);
            var summary = await _services.SubscriptionService.BuildSummaryFromSubscriptionsAsync(rows, today, warnDays, ct);
            if (ct.IsCancellationRequested)
            {
                return;
            }

            Subscriptions.Clear();
            foreach (var r in rows)
            {
                Subscriptions.Add(new SubscriptionListItem(r, today, warnDays));
            }

            ByShift.Clear();
            foreach (var row in summary.ByShift)
            {
                ByShift.Add(row);
            }

            BySubscriptionType.Clear();
            foreach (var row in summary.BySubscriptionType)
            {
                BySubscriptionType.Add(row);
            }

            Summary = summary;
            ExportCsvCommand.NotifyCanExecuteChanged();
        }
        catch (OperationCanceledException)
        {
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_queryCts, cts))
            {
                _queryCts = null;
            }
            cts.Dispose();
        }
    }

    private ReportFilter BuildFilter() => new()
    {
        FromDate = FromDate,
        ToDate = ToDate,
        Shift = SelectedShiftOption.Value,
        SubscriptionType = SelectedTypeOption.Value,
        OnlyWithRemainingBalance = OnlyWithRemainingBalance,
        OnlyExpiringSoon = OnlyExpiringSoon,
        SearchText = SearchText
    };

    private async Task ResetFiltersAsync()
    {
        _isResetting = true;
        try
        {
            FromDate = null;
            ToDate = null;
            SelectedShiftOption = ShiftOptions[0];
            SelectedTypeOption = SubscriptionTypeOptions[0];
            OnlyWithRemainingBalance = false;
            OnlyExpiringSoon = false;
            SearchText = string.Empty;
        }
        finally
        {
            _isResetting = false;
        }

        await LoadAsync();
    }

    private async Task ExportCsvAsync()
    {
        var path = _services.DialogService.PickSaveFile(
            "ملف جدول بيانات (*.csv)|*.csv",
            $"تقرير-نماء-{DateTime.Today:yyyy-MM-dd}.csv",
            "تصدير التقرير المالي");

        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            await CsvReportExporter.WriteSubscriptionsCsvAsync(
                path,
                Subscriptions.Select(s => s.Subscription),
                DateTime.Today,
                _services.CurrentSettings.ExpiringWarningDays);

            _services.DialogService.ShowInfo("تم تصدير التقرير بنجاح.", "تصدير التقرير");
        }
        catch (IOException)
        {
            _services.DialogService.ShowError("تعذر حفظ ملف التقرير. تأكد أن الملف غير مفتوح في برنامج آخر وحاول مرة أخرى.", "تصدير التقرير");
        }
    }

    private void HandleError(Exception ex)
    {
        if (ex is DomainException)
        {
            ErrorMessage = ex.Message;
        }
        else
        {
            _services.DialogService.ShowError(ex.Message);
        }
    }
}
