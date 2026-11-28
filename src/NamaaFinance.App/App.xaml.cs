using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using NamaaFinance.App.ViewModels;
using NamaaFinance.App.Views;

namespace NamaaFinance.App;

public partial class App : Application
{
    private AppServices? _services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var arCulture = new CultureInfo("ar-EG");
        CultureInfo.DefaultThreadCurrentCulture = arCulture;
        CultureInfo.DefaultThreadCurrentUICulture = arCulture;
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(arCulture.IetfLanguageTag)));

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            _services = new AppServices();
            await _services.DatabaseInitializer.InitializeAsync();
            _services.CurrentSettings = await _services.SettingsRepository.GetAsync();
            await RunSessionLoopAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"تعذر تشغيل البرنامج:\n{ex.Message}",
                "خطأ في التشغيل",
                MessageBoxButton.OK,
                MessageBoxImage.Error,
                MessageBoxResult.OK,
                MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
            Shutdown(1);
        }
    }

    private async Task RunSessionLoopAsync()
    {
        if (_services is null)
        {
            Shutdown(1);
            return;
        }

        while (true)
        {
            _services.CurrentUser = null;
            var loggedIn = await ShowLoginDialogAsync(_services);
            if (!loggedIn || _services.CurrentUser is null)
            {
                Shutdown(0);
                return;
            }

            var switchRequested = await ShowMainWorkspaceDialogAsync(_services);
            if (!switchRequested)
            {
                Shutdown(0);
                return;
            }
        }
    }

    private static async Task<bool> ShowLoginDialogAsync(AppServices services)
    {
        var loginVm = new LoginViewModel(services);
        await loginVm.InitializeAsync();

        var loginWindow = new LoginWindow(loginVm);
        Current.MainWindow = loginWindow;

        var loggedIn = false;
        loginVm.Authenticated += () =>
        {
            loggedIn = true;
            loginWindow.Close();
        };

        loginWindow.ShowDialog();
        return loggedIn;
    }

    private static async Task<bool> ShowMainWorkspaceDialogAsync(AppServices services)
    {
        var switchRequested = false;
        var mainVm = new MainViewModel(services);
        await mainVm.InitializeAsync();

        var mainWindow = new MainWindow(mainVm);
        Current.MainWindow = mainWindow;

        mainVm.SwitchUserRequested += () =>
        {
            switchRequested = true;
            mainWindow.Close();
        };

        mainWindow.ShowDialog();
        return switchRequested;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"حدث خطأ غير متوقع:\n{e.Exception.Message}",
            "تنبيه",
            MessageBoxButton.OK,
            MessageBoxImage.Error,
            MessageBoxResult.OK,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);
        e.Handled = true;
    }
}
