using System.Windows;
using NamaaFinance.App.ViewModels;

namespace NamaaFinance.App.Views;

public partial class LoginWindow : Window
{
    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => UsernameBox.Focus();
    }
}
