using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace NamaaFinance.App.Controls;

/// <summary>
/// Password input control with a visibility toggle button and two-way MVVM binding.
/// </summary>
public partial class PasswordInputBox : UserControl
{
    public static readonly DependencyProperty PasswordProperty = DependencyProperty.Register(
        nameof(Password),
        typeof(string),
        typeof(PasswordInputBox),
        new FrameworkPropertyMetadata(
            string.Empty,
            FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            OnPasswordPropertyChanged)
        {
            DefaultUpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });

    private bool _isSyncing;

    public PasswordInputBox()
    {
        InitializeComponent();
    }

    public string Password
    {
        get => (string)GetValue(PasswordProperty);
        set => SetValue(PasswordProperty, value);
    }

    public void FocusInput()
    {
        if (ToggleRevealButton.IsChecked == true)
        {
            VisibleBox.Focus();
            VisibleBox.CaretIndex = VisibleBox.Text.Length;
        }
        else
        {
            HiddenBox.Focus();
        }
    }

    private static void OnPasswordPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordInputBox control || control._isSyncing)
        {
            return;
        }

        control._isSyncing = true;
        try
        {
            var next = e.NewValue as string ?? string.Empty;
            if (!string.Equals(control.HiddenBox.Password, next, StringComparison.Ordinal))
            {
                control.HiddenBox.Password = next;
            }
            if (!string.Equals(control.VisibleBox.Text, next, StringComparison.Ordinal))
            {
                control.VisibleBox.Text = next;
            }
            if (string.IsNullOrEmpty(next))
            {
                control.ToggleRevealButton.IsChecked = false;
            }
        }
        finally
        {
            control._isSyncing = false;
        }
    }

    private void OnHiddenPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_isSyncing)
        {
            return;
        }

        _isSyncing = true;
        try
        {
            var value = HiddenBox.Password;
            SetCurrentValue(PasswordProperty, value);
            if (!string.Equals(VisibleBox.Text, value, StringComparison.Ordinal))
            {
                VisibleBox.Text = value;
            }
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void OnVisibleTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isSyncing)
        {
            return;
        }

        _isSyncing = true;
        try
        {
            var value = VisibleBox.Text;
            SetCurrentValue(PasswordProperty, value);
            if (!string.Equals(HiddenBox.Password, value, StringComparison.Ordinal))
            {
                HiddenBox.Password = value;
            }
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void OnRevealChecked(object sender, RoutedEventArgs e)
    {
        _isSyncing = true;
        try
        {
            VisibleBox.Text = HiddenBox.Password;
            HiddenBox.Visibility = Visibility.Collapsed;
            VisibleBox.Visibility = Visibility.Visible;
            ToggleRevealButton.ToolTip = "إخفاء كلمة المرور";
        }
        finally
        {
            _isSyncing = false;
        }

        VisibleBox.Focus();
        VisibleBox.CaretIndex = VisibleBox.Text.Length;
    }

    private void OnRevealUnchecked(object sender, RoutedEventArgs e)
    {
        _isSyncing = true;
        try
        {
            HiddenBox.Password = VisibleBox.Text;
            VisibleBox.Visibility = Visibility.Collapsed;
            HiddenBox.Visibility = Visibility.Visible;
            ToggleRevealButton.ToolTip = "إظهار كلمة المرور";
        }
        finally
        {
            _isSyncing = false;
        }

        HiddenBox.Focus();
    }
}
