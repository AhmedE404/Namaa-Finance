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
            await ShowLoginFlowAsync();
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

    private async Task ShowLoginFlowAsync()
    {
        if (_services is null)
        {
            Shutdown(1);
            return;
        }

        _services.CurrentUser = null;
        var loginVm = new LoginViewModel(_services);
        await loginVm.InitializeAsync();

        var loginWindow = new LoginWindow(loginVm);
        MainWindow = loginWindow;

        var loggedIn = false;
        loginVm.Authenticated += () =>
        {
            loggedIn = true;
            loginWindow.Close();
        };

        loginWindow.ShowDialog();

        if (!loggedIn || _services.CurrentUser is null)
        {
            Shutdown(0);
            return;
        }

        await ShowMainWorkspaceAsync();
    }

    private async Task ShowMainWorkspaceAsync()
    {
        if (_services is null || _services.CurrentUser is null)
        {
            Shutdown(1);
            return;
        }

        var switchRequested = false;
        var mainVm = new MainViewModel(_services);
        await mainVm.InitializeAsync();

        var mainWindow = new MainWindow(mainVm);
        MainWindow = mainWindow;

        mainVm.SwitchUserRequested += () =>
        {
            switchRequested = true;
            mainWindow.Close();
        };

        mainWindow.ShowDialog();

        if (switchRequested)
        {
            await ShowLoginFlowAsync();
        }
        else
        {
            Shutdown(0);
        }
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
