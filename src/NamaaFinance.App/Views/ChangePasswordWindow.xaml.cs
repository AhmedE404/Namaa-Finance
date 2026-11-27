using System.Windows;
using NamaaFinance.App.ViewModels;

namespace NamaaFinance.App.Views;

public partial class ChangePasswordWindow : Window
{
    public ChangePasswordWindow(ChangePasswordViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Succeeded += () => Close();
        Loaded += (_, _) => CurrentPassBox.FocusInput();
    }
}
