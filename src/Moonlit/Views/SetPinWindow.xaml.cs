using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Moonlit.Services;

namespace Moonlit.Views;

/// <summary>
/// Modal dialog for setting or changing the Moonlit unlock PIN.
/// Supports both initial compulsory setup and change PIN workflows with Windows Hello verification.
/// </summary>
public partial class SetPinWindow : Window
{
    private readonly ICredentialService _credentialService;
    private readonly bool _isChangeMode;
    private readonly bool _isCompulsoryMode;
    private bool _isWindowsHelloVerified;

    public SetPinWindow(ICredentialService credentialService, bool isChangeMode = false, bool isCompulsoryMode = false)
    {
        InitializeComponent();

        _credentialService = credentialService ?? throw new ArgumentNullException(nameof(credentialService));
        _isChangeMode = isChangeMode;
        _isCompulsoryMode = isCompulsoryMode;

        ConfigureUiForMode();
    }

    private void ConfigureUiForMode()
    {
        if (_isChangeMode)
        {
            WindowTitleText.Text = "Change Unlock PIN";
            WindowSubtitleText.Text = "Verify your current credentials and choose a new PIN.";
            CurrentPinPanel.Visibility = Visibility.Visible;
            SavePinButton.Content = "Update PIN";
            NewPinLabel.Text = "New PIN (minimum 4 digits):";
        }
        else
        {
            WindowTitleText.Text = "Set Unlock PIN";
            WindowSubtitleText.Text = "Set a secure PIN to unlock Moonlit and return to your desktop.";
            CurrentPinPanel.Visibility = Visibility.Collapsed;
            SavePinButton.Content = "Set PIN";
            NewPinLabel.Text = "Enter PIN (minimum 4 digits):";
        }

        if (_isCompulsoryMode)
        {
            CompulsoryNoticeText.Visibility = Visibility.Visible;
            CancelButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            CancelButton.Visibility = Visibility.Visible;
        }

        Loaded += (_, _) =>
        {
            if (_isChangeMode)
            {
                CurrentPinBox.Focus();
            }
            else
            {
                NewPinBox.Focus();
            }
        };
    }

    private void OnVerifyWindowsHelloClicked(object sender, RoutedEventArgs e)
    {
        ClearError();

        var hwnd = new WindowInteropHelper(this).Handle;
        var success = _credentialService.PromptWindowsHelloVerification(hwnd);

        if (success)
        {
            _isWindowsHelloVerified = true;
            WindowsHelloStatusText.Text = "✓ Identity verified via Windows Security";
            WindowsHelloStatusText.Foreground = (Brush)FindResource("ReadyBrush");
            VerifyWindowsHelloButton.IsEnabled = false;
            VerifyWindowsHelloButton.Content = "Verified";
            CurrentPinBox.IsEnabled = false;
            NewPinBox.Focus();
        }
        else
        {
            WindowsHelloStatusText.Text = "Verification cancelled. You can enter your current PIN below.";
            WindowsHelloStatusText.Foreground = (Brush)FindResource("WarningBrush");
        }
    }

    private void OnPinInputChanged(object sender, RoutedEventArgs e)
    {
        ClearError();
    }

    private void OnConfirmPinKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnSavePinClicked(sender, e);
        }
    }

    private void OnSavePinClicked(object sender, RoutedEventArgs e)
    {
        ClearError();

        // 1. In change mode, verify identity via Windows Hello or Current PIN
        if (_isChangeMode && !_isWindowsHelloVerified)
        {
            var currentEntered = CurrentPinBox.Password;
            if (string.IsNullOrEmpty(currentEntered))
            {
                ShowError("Please enter your current PIN or verify with Windows Security.");
                CurrentPinBox.Focus();
                return;
            }

            if (!_credentialService.VerifyPin(currentEntered))
            {
                ShowError("Current PIN is incorrect.");
                CurrentPinBox.SelectAll();
                CurrentPinBox.Focus();
                return;
            }
        }

        // 2. Validate new PIN
        var newPin = NewPinBox.Password;
        if (string.IsNullOrWhiteSpace(newPin) || newPin.Trim().Length < 4)
        {
            ShowError("PIN must be at least 4 characters.");
            NewPinBox.Focus();
            return;
        }

        // 3. Confirm PIN match
        var confirmPin = ConfirmPinBox.Password;
        if (!string.Equals(newPin.Trim(), confirmPin.Trim(), StringComparison.Ordinal))
        {
            ShowError("PINs do not match. Please re-enter.");
            ConfirmPinBox.SelectAll();
            ConfirmPinBox.Focus();
            return;
        }

        // 4. Save PIN
        var saved = _credentialService.SetPin(newPin.Trim());
        if (saved)
        {
            DialogResult = true;
            Close();
        }
        else
        {
            ShowError("Failed to save PIN. Please try again.");
        }
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        if (!_isCompulsoryMode)
        {
            DialogResult = false;
            Close();
        }
    }

    private void ShowError(string message)
    {
        ErrorMessageText.Text = message;
        ErrorBanner.Visibility = Visibility.Visible;
    }

    private void ClearError()
    {
        ErrorBanner.Visibility = Visibility.Collapsed;
    }
}
