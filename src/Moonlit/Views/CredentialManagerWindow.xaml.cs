using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Moonlit.Services;

namespace Moonlit.Views;

/// <summary>
/// Credential management dialog allowing users to view configured authentication methods,
/// launch initial PIN creation, or change an existing PIN with Windows Hello verification.
/// </summary>
public partial class CredentialManagerWindow : Window
{
    private readonly ICredentialService _credentialService;
    private readonly DispatcherTimer _feedbackTimer;

    public CredentialManagerWindow(ICredentialService credentialService)
    {
        InitializeComponent();

        _credentialService = credentialService ?? throw new ArgumentNullException(nameof(credentialService));

        _feedbackTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _feedbackTimer.Tick += (_, _) =>
        {
            NotificationText.Visibility = Visibility.Collapsed;
            _feedbackTimer.Stop();
        };

        Loaded += (_, _) => RefreshState();
    }

    private void RefreshState()
    {
        var hasPin = _credentialService.HasConfiguredPin();

        CredentialTypeNameText.Text = _credentialService.GetCredentialTypeName();

        if (hasPin)
        {
            StatusBadgeBorder.Background = (Brush)FindResource("ReadyBgBrush");
            StatusBadgeBorder.BorderBrush = (Brush)FindResource("ReadyBrush");
            StatusBadgeLabel.Text = "Configured";
            StatusBadgeLabel.Foreground = (Brush)FindResource("ReadyBrush");

            CredentialDescriptionText.Text = "Your personal unlock PIN is active and required to dismiss Moonlit and access your desktop.";
            CredentialDetailsSubtext.Text = "Configured authentication: 4+ digit numeric PIN.";
            ActionPinButton.Content = "Change PIN";
        }
        else
        {
            StatusBadgeBorder.Background = (Brush)FindResource("ErrorBgBrush");
            StatusBadgeBorder.BorderBrush = (Brush)FindResource("ErrorBrush");
            StatusBadgeLabel.Text = "Not Set";
            StatusBadgeLabel.Foreground = (Brush)FindResource("ErrorBrush");

            CredentialDescriptionText.Text = "No unlock PIN is currently configured. Setting a PIN is required to unlock Moonlit.";
            CredentialDetailsSubtext.Text = "Please click 'Set New PIN' to create your unlock PIN.";
            ActionPinButton.Content = "Set New PIN";
        }
    }

    private void OnActionPinClicked(object sender, RoutedEventArgs e)
    {
        var hasPin = _credentialService.HasConfiguredPin();
        var setPinDialog = new SetPinWindow(_credentialService, isChangeMode: hasPin, isCompulsoryMode: false)
        {
            Owner = this
        };

        var result = setPinDialog.ShowDialog();
        if (result == true)
        {
            RefreshState();
            NotificationText.Text = hasPin ? "PIN updated successfully." : "PIN set successfully.";
            NotificationText.Visibility = Visibility.Visible;
            _feedbackTimer.Stop();
            _feedbackTimer.Start();
        }
    }

    private void OnDoneClicked(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
