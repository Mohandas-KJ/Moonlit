using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Moonlit.Integration;
using Moonlit.Models;
using Moonlit.Services;
using Moonlit.Themes;

namespace Moonlit;

/// <summary>
/// Interaction logic for MainWindow.xaml — Moonlit Settings & Atmosphere Dashboard
/// </summary>
public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly VideoService _videoService;
    private readonly StartupService _startupService;
    private readonly LockSessionManager _lockSessionManager;
    private readonly DiagnosticsService _diagnosticsService;
    private readonly StatusService _statusService;
    private readonly ICredentialService _credentialService;
    private readonly ThemeManager _themeManager;

    private AppSettings _currentSettings;
    private bool _isPreviewPlaying;
    private bool _isInitializing = true;
    private bool _isUpdatingThemeControls;
    private bool _isAdaptiveLightDetected;
    private string? _loadedCustomizeVideoPath;
    private IClockThemeView? _customizeThemeView;
    private readonly DispatcherTimer _feedbackTimer;
    private readonly DispatcherTimer _adaptiveSampleTimer;

    public MainWindow()
    {
        InitializeComponent();

        _settingsService = App.SettingsService;
        _credentialService = App.CredentialService;
        _themeManager = App.ThemeManager;
        _videoService = new VideoService();
        _startupService = new StartupService();
        _lockSessionManager = App.LockSessionManager;
        _diagnosticsService = new DiagnosticsService(_videoService, _settingsService, _startupService);
        _statusService = new StatusService(_videoService);

        _currentSettings = new AppSettings();

        _feedbackTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _feedbackTimer.Tick += (_, _) =>
        {
            FooterFeedbackText.Visibility = Visibility.Collapsed;
            _feedbackTimer.Stop();
        };

        _adaptiveSampleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1200)
        };
        _adaptiveSampleTimer.Tick += (_, _) => SampleAdaptiveBackdropLuminance();

        StartupDiagnosticsTracker.RecordWindowCreated();
        Loaded += OnWindowLoaded;
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        StartupDiagnosticsTracker.RecordWindowFirstDisplayed();
        LoadAndApplySettings();
        _isInitializing = false;
        RefreshStatus();
    }

    private void LoadAndApplySettings()
    {
        _currentSettings = _settingsService.LoadSettings();

        // 1. Video Path
        if (!string.IsNullOrWhiteSpace(_currentSettings.VideoPath))
        {
            ApplyVideoSelection(_currentSettings.VideoPath, autoPlayPreview: false);
        }
        else
        {
            SelectedFilePathText.Text = "No video selected";
            SelectedFilePathText.Foreground = (Brush)FindResource("MutedTextBrush");
            PreviewToggleButton.IsEnabled = false;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            FileInfoPanel.Visibility = Visibility.Collapsed;
        }

        // 2. Clock & Date Options
        Format24HourCheckBox.IsChecked = _currentSettings.Use24HourFormat;
        ShowSecondsCheckBox.IsChecked = _currentSettings.ShowSeconds;

        ClockPreviewOverlay.Use24HourFormat = _currentSettings.Use24HourFormat;
        ClockPreviewOverlay.ShowSeconds = _currentSettings.ShowSeconds;
        ClockPreviewOverlay.ClockAlignment = _currentSettings.ClockAlignment;
        ClockPreviewOverlay.DimmingOpacity = _currentSettings.DimmingOpacity;

        SelectAlignmentItem(_currentSettings.ClockAlignment);
        DimmingSlider.Value = _currentSettings.DimmingOpacity * 100.0;
        DimmingValueText.Text = $"{Math.Round(DimmingSlider.Value)}%";

        // 3. Lock Integration & Engine Preferences
        var isActuallyEnabled = _startupService.IsStartupEnabled();
        var isEngineEnabled = _currentSettings.LockExperienceEnabled && _currentSettings.UseMoonlitPinScreen;
        MoonlitEngineCheckBox.IsChecked = isEngineEnabled;

        LoopCheckBox.IsChecked = _currentSettings.LoopPlayback;
        MuteAudioCheckBox.IsChecked = _currentSettings.IsMuted;
        PreviewPlayer.IsMuted = _currentSettings.IsMuted;

        UpdateWinLStatusText();

        // 4. Startup Registration Check
        _currentSettings.LaunchAtSignIn = isActuallyEnabled;

        if (isActuallyEnabled)
        {
            StartupStatusHintText.Text = "Verified in Windows Task Scheduler (At Log On, zero delay).";
            StartupStatusHintText.Foreground = (Brush)FindResource("ReadyBrush");
        }
        else
        {
            StartupStatusHintText.Text = "Starts only when manually opened.";
            StartupStatusHintText.Foreground = (Brush)FindResource("SecondaryTextBrush");
        }

        // 5. Security & Unlock PIN Status
        UpdateSecurityStatus();

        // 6. Customize Theme Infrastructure Initialization
        InitializeCustomizeThemeSection();

        // Inform background session manager of loaded settings
        _lockSessionManager.UpdateSettings(_currentSettings);
    }

    private void UpdateSecurityStatus()
    {
        var hasPin = _credentialService.HasConfiguredPin();
        if (hasPin)
        {
            SecurityStatusBadge.Background = (Brush)FindResource("ReadyBgBrush");
            SecurityStatusBadge.BorderBrush = (Brush)FindResource("ReadyBrush");
            SecurityStatusBadgeText.Text = "PIN Configured";
            SecurityStatusBadgeText.Foreground = (Brush)FindResource("ReadyBrush");
            SecurityDescriptionText.Text = "Your personal unlock PIN is active and required to dismiss Moonlit and access your desktop.";
            MoonlitPinStatusHintText.Text = "Unlock PIN configured and active";
            MoonlitPinStatusHintText.Foreground = (Brush)FindResource("ReadyBrush");
            CompulsoryPinOverlay.Visibility = Visibility.Collapsed;
        }
        else
        {
            SecurityStatusBadge.Background = (Brush)FindResource("ErrorBgBrush");
            SecurityStatusBadge.BorderBrush = (Brush)FindResource("ErrorBrush");
            SecurityStatusBadgeText.Text = "Not Configured";
            SecurityStatusBadgeText.Foreground = (Brush)FindResource("ErrorBrush");
            SecurityDescriptionText.Text = "No unlock PIN is configured. Setting a PIN is required before using Moonlit.";
            MoonlitPinStatusHintText.Text = "No PIN configured — required to unlock";
            MoonlitPinStatusHintText.Foreground = (Brush)FindResource("ErrorBrush");
            CompulsoryPinOverlay.Visibility = Visibility.Visible;
        }
    }

    private void UpdateWinLStatusText()
    {
        var isWinLConfigured = WindowsIntegration.IsLockWorkstationDisabled();
        var isNoLockScreenConfigured = WindowsIntegration.IsNoLockScreenConfigured();

        // 1. Win+L policy indicator
        if (isWinLConfigured)
        {
            WinLPolicyStatusLabel.Text = "Configured (Active)";
            WinLPolicyStatusLabel.Foreground = (Brush)FindResource("ReadyBrush");
        }
        else
        {
            WinLPolicyStatusLabel.Text = "Not Configured";
            WinLPolicyStatusLabel.Foreground = (Brush)FindResource("WarningBrush");
        }

        // 2. NoLockScreen indicator
        if (isNoLockScreenConfigured)
        {
            NoLockScreenStatusLabel.Text = "Configured (Bypassing Curtain)";
            NoLockScreenStatusLabel.Foreground = (Brush)FindResource("ReadyBrush");
        }
        else
        {
            NoLockScreenStatusLabel.Text = "Not Configured";
            NoLockScreenStatusLabel.Foreground = (Brush)FindResource("WarningBrush");
        }

        // 3. Netplwiz DevicePasswordLessBuildVersion indicator
        var isNetplwizUnlocked = WindowsIntegration.IsNetplwizCheckboxUnlocked();
        if (isNetplwizUnlocked)
        {
            NetplwizStatusLabel.Text = "Unlocked (Checkbox Visible)";
            NetplwizStatusLabel.Foreground = (Brush)FindResource("ReadyBrush");
        }
        else
        {
            NetplwizStatusLabel.Text = "Hidden (Default: 2)";
            NetplwizStatusLabel.Foreground = (Brush)FindResource("WarningBrush");
        }

        // 4. Hotkey status text
        if (isWinLConfigured)
        {
            WinLStatusText.Text = "Active: Win+L and Ctrl+Alt+L directly launch Moonlit.";
            WinLStatusText.Foreground = (Brush)FindResource("ReadyBrush");
        }
        else
        {
            WinLStatusText.Text = "Active for Ctrl+Alt+L, Win+Alt+L, and Ctrl+Shift+L. (Click 1-Click Setup to enable Win+L).";
            WinLStatusText.Foreground = (Brush)FindResource("SecondaryTextBrush");
        }
    }

    private void OnConfigureAllPoliciesClicked(object sender, RoutedEventArgs e)
    {
        var success = WindowsIntegration.ConfigurePoliciesElevated();
        UpdateWinLStatusText();
        RefreshStatus();

        if (success)
        {
            ShowTemporaryFeedback("System policies configured! Win+L and curtain bypass are now active.");
            MessageBox.Show(
                "Moonlit system integration policies have been successfully configured!\n\n" +
                "• Win+L is now directly routed to Moonlit.\n" +
                "• The static Windows clock curtain is bypassed to jump straight to your PIN/password prompt.\n" +
                "• DevicePasswordLessBuildVersion is set to 0: Netplwiz will now display the checkbox to allow automatic boot logon without entering credentials manually.\n" +
                "• Full permissions have been granted to toggle locking seamlessly.",
                "System Integration Ready",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
        else
        {
            MessageBox.Show(
                "Unable to apply system policies. Administrator privileges were cancelled or restricted.",
                "Policy Notice",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
        }
    }

    private void OnRevertPoliciesClicked(object sender, RoutedEventArgs e)
    {
        var (success, message) = WindowsIntegration.ClearAllMoonlitRegistryPolicies();
        UpdateWinLStatusText();
        RefreshStatus();

        if (success)
        {
            ShowTemporaryFeedback("Windows 11 defaults restored! All Moonlit registry policies cleared.");
            MessageBox.Show(
                "Windows 11 Defaults Fully Restored!\n\n" +
                "• All Moonlit registry entries (DisableLockWorkstation, NoLockScreen, DoNotDisplayLockScreen) have been removed.\n" +
                "• DevicePasswordLessBuildVersion has been restored to Windows 11 default (2).\n" +
                "• Windows default lock screen curtain and widgets are restored.\n" +
                "• Standard Windows Win+L lock behavior is restored.",
                "Windows Defaults Restored",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
        else
        {
            MessageBox.Show(
                $"Notice: {message}",
                "Registry Restoration",
                MessageBoxButton.OK,
                MessageBoxImage.Warning
            );
        }
    }

    private void OnCreateShortcutsClicked(object sender, RoutedEventArgs e)
    {
        var success = StartupService.CreateLockShortcuts();
        if (success)
        {
            ShowTemporaryFeedback("Created 'Lock PC with Moonlit' shortcuts on Desktop & Start Menu!");
            MessageBox.Show(
                "Shortcuts successfully created!\n\n" +
                "• 'Lock PC with Moonlit' is now on your Desktop.\n" +
                "• 'Lock PC with Moonlit' is now in your Start Menu Programs.\n\n" +
                "You can click either shortcut anytime to instantly display your cinematic lock screen.",
                "Shortcuts Created",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
        else
        {
            ShowTemporaryFeedback("Failed to create shortcuts.");
        }
    }

    private void OnOpenAutoLogonClicked(object sender, RoutedEventArgs e)
    {
        var success = WindowsIntegration.OpenAutoLogonUtility();
        if (success)
        {
            ShowTemporaryFeedback("Opened Windows Netplwiz (User Accounts).");
            MessageBox.Show(
                "Windows Netplwiz (User Accounts) has opened.\n\n" +
                "To have your PC boot directly into Moonlit's cinematic lock screen:\n" +
                "1. Select your user account.\n" +
                "2. Uncheck 'Users must enter a user name and password to use this computer'.\n" +
                "3. Click 'Apply' and confirm your password.\n\n" +
                "When your PC powers on, it will boot directly into Moonlit, and touching any key/mouse will require your PIN/Password to unlock!",
                "Auto-Logon Guidance",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
        else
        {
            ShowTemporaryFeedback("Unable to launch Netplwiz.");
        }
    }

    private void ApplyVideoSelection(string filePath, bool autoPlayPreview)
    {
        var validation = _videoService.ValidateVideoFile(filePath);
        SelectedFilePathText.Text = filePath;

        if (validation.IsValid)
        {
            _currentSettings.VideoPath = filePath;
            SelectedFilePathText.Foreground = (Brush)FindResource("PrimaryTextBrush");
            PreviewToggleButton.IsEnabled = true;
            FileInfoPanel.Visibility = Visibility.Visible;
            FileSizeText.Text = VideoService.FormatFileSize(validation.FileSizeBytes);
            FileFormatText.Text = Path.GetExtension(filePath).ToUpperInvariant();

            try
            {
                PreviewPlayer.IsLooping = _currentSettings.LoopPlayback;
                PreviewPlayer.Source = new Uri(filePath, UriKind.Absolute);
                PreviewPlayer.IsMuted = _currentSettings.IsMuted;
                PreviewPlaceholder.Visibility = Visibility.Collapsed;

                if (autoPlayPreview)
                {
                    StartPlayback();
                }
            }
            catch (Exception ex)
            {
                _settingsService.LogMessage($"Preview load error: {ex.Message}");
            }
        }
        else
        {
            SelectedFilePathText.Foreground = (Brush)FindResource("ErrorBrush");
            PreviewToggleButton.IsEnabled = false;
            FileInfoPanel.Visibility = Visibility.Collapsed;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            StopPlayback();
        }
    }

    private void OnChooseVideoClicked(object sender, RoutedEventArgs e)
    {
        var openFileDialog = new OpenFileDialog
        {
            Title = "Select Video for Cinematic Lock Screen Background",
            Filter = VideoService.FileDialogFilter,
            CheckFileExists = true,
            CheckPathExists = true,
            Multiselect = false
        };

        if (openFileDialog.ShowDialog(this) == true)
        {
            ApplyVideoSelection(openFileDialog.FileName, autoPlayPreview: true);
            RefreshStatus();
            ShowTemporaryFeedback("Video selected.");
        }
    }

    private void OnPreviewToggleClicked(object sender, RoutedEventArgs e)
    {
        if (_isPreviewPlaying)
        {
            PausePlayback();
        }
        else
        {
            StartPlayback();
        }
    }

    private void StartPlayback()
    {
        if (PreviewPlayer.Source == null) return;
        PreviewPlayer.Play();
        _isPreviewPlaying = true;
        PreviewToggleButton.Content = "Pause";
        PreviewPlaceholder.Visibility = Visibility.Collapsed;
    }

    private void PausePlayback()
    {
        PreviewPlayer.Pause();
        _isPreviewPlaying = false;
        PreviewToggleButton.Content = "Play Preview";
    }

    private void StopPlayback()
    {
        PreviewPlayer.Stop();
        _isPreviewPlaying = false;
        PreviewToggleButton.Content = "Play Preview";
    }

    private void OnMediaEnded(object? sender, EventArgs e)
    {
        if (LoopCheckBox.IsChecked == true)
        {
            PreviewPlayer.Position = TimeSpan.Zero;
            PreviewPlayer.Play();
        }
        else
        {
            StopPlayback();
        }
    }

    private void OnMediaFailed(object? sender, string errorMessage)
    {
        _settingsService.LogMessage($"Media preview failed: {errorMessage}");
        StopPlayback();
        PreviewPlaceholder.Visibility = Visibility.Visible;
        MessageBox.Show(
            $"Unable to preview media:\n{errorMessage}",
            "Playback Error",
            MessageBoxButton.OK,
            MessageBoxImage.Warning
        );
    }

    private void OnClockOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _currentSettings.Use24HourFormat = Format24HourCheckBox.IsChecked ?? false;
        _currentSettings.ShowSeconds = ShowSecondsCheckBox.IsChecked ?? false;

        ClockPreviewOverlay.Use24HourFormat = _currentSettings.Use24HourFormat;
        ClockPreviewOverlay.ShowSeconds = _currentSettings.ShowSeconds;
        ApplyCustomizeThemeContext();
    }

    private void OnAlignmentSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;

        if (AlignmentComboBox.SelectedItem is ComboBoxItem item)
        {
            var alignmentName = item.Content.ToString()?.Replace("-", "") ?? "Center";
            _currentSettings.ClockAlignment = alignmentName;
            ClockPreviewOverlay.ClockAlignment = alignmentName;
            ApplyCustomizeThemeContext();
        }
    }

    private void SelectAlignmentItem(string alignment)
    {
        var targetText = alignment switch
        {
            "BottomLeft" => "Bottom-Left",
            "TopLeft" => "Top-Left",
            "BottomRight" => "Bottom-Right",
            _ => "Center"
        };

        foreach (var item in AlignmentComboBox.Items)
        {
            if (item is ComboBoxItem cbi && cbi.Content.ToString() == targetText)
            {
                AlignmentComboBox.SelectedItem = cbi;
                break;
            }
        }
    }

    private void OnDimmingSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isInitializing) return;

        var fraction = e.NewValue / 100.0;
        _currentSettings.DimmingOpacity = fraction;
        DimmingValueText.Text = $"{Math.Round(e.NewValue)}%";
        ClockPreviewOverlay.DimmingOpacity = fraction;
        ApplyCustomizeThemeContext();
    }

    private void ApplyEnginePreferences(bool isEnabled)
    {
        _currentSettings.UseMoonlitPinScreen = isEnabled;
        _currentSettings.InterceptWinL = isEnabled;
        _currentSettings.JumpToPasswordPrompt = isEnabled;
        _currentSettings.StartOnBootAsLockScreen = isEnabled;
        _currentSettings.LockExperienceEnabled = isEnabled;
    }

    private void OnMoonlitEngineToggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        var isEnabled = MoonlitEngineCheckBox.IsChecked ?? true;
        ApplyEnginePreferences(isEnabled);

        var result = _startupService.SetStartupEnabled(isEnabled);
        _currentSettings.LaunchAtSignIn = result.IsEnabled;
        StartupStatusHintText.Text = result.Message;
        StartupStatusHintText.Foreground = result.Success
            ? (Brush)FindResource("ReadyBrush")
            : (Brush)FindResource("ErrorBrush");

        _settingsService.LogMessage($"Moonlit Engine toggled ({isEnabled}). Startup task: {result.Message}");
        _lockSessionManager.UpdateSettings(_currentSettings);
        RefreshStatus();
    }

    private void OnPreferenceChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        _currentSettings.LoopPlayback = LoopCheckBox.IsChecked ?? true;
        _currentSettings.IsMuted = MuteAudioCheckBox.IsChecked ?? false;

        if (PreviewPlayer != null)
        {
            PreviewPlayer.IsMuted = _currentSettings.IsMuted;
            PreviewPlayer.IsLooping = _currentSettings.LoopPlayback;
        }

        _lockSessionManager.UpdateSettings(_currentSettings);
        RefreshStatus();
    }

    private void OnManageCredentialsClicked(object sender, RoutedEventArgs e)
    {
        var credentialManagerWindow = new Views.CredentialManagerWindow(_credentialService)
        {
            Owner = this
        };

        credentialManagerWindow.ShowDialog();
        LoadAndApplySettings();
        RefreshStatus();
    }

    private void OnSetupPinNowClicked(object sender, RoutedEventArgs e)
    {
        var setPinWindow = new Views.SetPinWindow(_credentialService, isChangeMode: false, isCompulsoryMode: true)
        {
            Owner = this
        };

        var result = setPinWindow.ShowDialog();
        if (result == true)
        {
            ShowTemporaryFeedback("Unlock PIN configured successfully.");
        }

        LoadAndApplySettings();
        RefreshStatus();
    }

    private void OnTestLockExperienceClicked(object sender, RoutedEventArgs e)
    {
        if (!_credentialService.HasConfiguredPin())
        {
            CompulsoryPinOverlay.Visibility = Visibility.Visible;
            return;
        }

        // Save current preferences before testing
        SyncCurrentSettings();
        StopCustomizeVideoPreview();

        // Launch in test mode: dismisses back to desktop without locking workstation
        _lockSessionManager.LaunchLockExperience(_currentSettings, lockOnDismiss: false);
    }

    private void OnLockPcClicked(object sender, RoutedEventArgs e)
    {
        if (!_credentialService.HasConfiguredPin())
        {
            CompulsoryPinOverlay.Visibility = Visibility.Visible;
            return;
        }

        // Save current preferences before locking
        SyncCurrentSettings();
        StopCustomizeVideoPreview();

        // Launch in live lock mode: dismisses into genuine Windows lock screen (PIN/Hello)
        _lockSessionManager.LaunchLockExperience(_currentSettings, lockOnDismiss: true);
    }

    private async void OnSaveSettingsClicked(object sender, RoutedEventArgs e)
    {
        SyncCurrentSettings();

        var success = await _settingsService.SaveSettingsAsync(_currentSettings);
        if (success)
        {
            _lockSessionManager.UpdateSettings(_currentSettings);
            ShowTemporaryFeedback("Settings saved successfully.");
            RefreshStatus();
        }
        else
        {
            MessageBox.Show(
                "Failed to save settings. Please inspect application logs.",
                "Save Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error
            );
        }
    }

    private void SyncCurrentSettings()
    {
        _currentSettings.VideoPath = SelectedFilePathText.Text != "No video selected" ? SelectedFilePathText.Text : null;
        _currentSettings.LoopPlayback = LoopCheckBox.IsChecked ?? true;
        _currentSettings.IsMuted = MuteAudioCheckBox.IsChecked ?? false;

        var isEngineEnabled = MoonlitEngineCheckBox.IsChecked ?? true;
        ApplyEnginePreferences(isEngineEnabled);
        _currentSettings.LaunchAtSignIn = isEngineEnabled && _startupService.IsStartupEnabled();

        _currentSettings.Use24HourFormat = Format24HourCheckBox.IsChecked ?? false;
        _currentSettings.ShowSeconds = ShowSecondsCheckBox.IsChecked ?? false;
        _currentSettings.DimmingOpacity = DimmingSlider.Value / 100.0;

        if (AlignmentComboBox.SelectedItem is ComboBoxItem item)
        {
            _currentSettings.ClockAlignment = item.Content.ToString()?.Replace("-", "") ?? "Center";
        }

        if (ThemeAppearanceComboBox.SelectedItem is ThemeAppearanceOption appearanceOption)
        {
            _currentSettings.ThemeAppearanceMode = appearanceOption.Mode.ToString();
        }
    }

    private void OnRefreshStatusClicked(object sender, RoutedEventArgs e)
    {
        RefreshStatus();
        UpdateWinLStatusText();
        ShowTemporaryFeedback("Status refreshed.");
    }

    private void RefreshStatus()
    {
        var isStartupConfirmed = _startupService.IsStartupEnabled();
        var status = _statusService.EvaluateStatus(_currentSettings, isStartupConfirmed);

        // Update status badge
        switch (status.Level)
        {
            case StatusLevel.Ready:
                StatusBadgeBorder.Background = (Brush)FindResource("ReadyBgBrush");
                StatusBadgeBorder.BorderBrush = (Brush)FindResource("ReadyBrush");
                StatusIndicatorDot.Fill = (Brush)FindResource("ReadyBrush");
                DetailStatusDot.Fill = (Brush)FindResource("ReadyBrush");
                StatusBadgeText.Text = "Ready";
                break;

            case StatusLevel.Attention:
                StatusBadgeBorder.Background = (Brush)FindResource("WarningBgBrush");
                StatusBadgeBorder.BorderBrush = (Brush)FindResource("WarningBrush");
                StatusIndicatorDot.Fill = (Brush)FindResource("WarningBrush");
                DetailStatusDot.Fill = (Brush)FindResource("WarningBrush");
                StatusBadgeText.Text = "Attention";
                break;

            case StatusLevel.NotReady:
            default:
                StatusBadgeBorder.Background = (Brush)FindResource("ErrorBgBrush");
                StatusBadgeBorder.BorderBrush = (Brush)FindResource("ErrorBrush");
                StatusIndicatorDot.Fill = (Brush)FindResource("ErrorBrush");
                DetailStatusDot.Fill = (Brush)FindResource("ErrorBrush");
                StatusBadgeText.Text = "Not Ready";
                break;
        }

        StatusHeadingText.Text = status.Header;
        StatusExplanationText.Text = status.Explanation;

        if (!string.IsNullOrWhiteSpace(status.CorrectiveAction))
        {
            CorrectiveActionBorder.Visibility = Visibility.Visible;
            CorrectiveActionText.Text = status.CorrectiveAction;
        }
        else
        {
            CorrectiveActionBorder.Visibility = Visibility.Collapsed;
        }

        // Diagnostics expander
        var diag = _diagnosticsService.RunDiagnostics(_currentSettings);
        DiagnosticDetailsText.Text =
            $"OS Version:              {diag.OsVersion} (Build {diag.BuildNumber})\n" +
            $"Primary Display:         {diag.DisplayWidth} x {diag.DisplayHeight} px\n" +
            $"Video Configured:        {diag.IsVideoConfigured}\n" +
            $"Video Accessible:        {diag.IsVideoAccessible}\n" +
            $"Lock Experience Enabled: {diag.IsLockExperienceEnabled}\n" +
            $"Win+L Intercept Hook:    {_currentSettings.InterceptWinL}\n" +
            $"Win+L Registry Policy:   {(diag.IsWinLPolicyActive ? "Configured (Active)" : "Not Set (Elevated setup required)")}\n" +
            $"NoLockScreen Policy:     {(diag.IsNoLockScreenPolicyActive ? "Configured (Curtain bypassed)" : "Not Set")}\n" +
            $"Jump to Password Prompt: {_currentSettings.JumpToPasswordPrompt}\n" +
            $"Mute Lock Screen Audio: {_currentSettings.IsMuted}\n" +
            $"Startup at Sign-in:      {diag.IsStartupEnabled}\n" +
            $"Settings File:           {diag.SettingsPath}\n" +
            $"Logs Directory:          {diag.LogsPath}\n" +
            $"\n{StartupDiagnosticsTracker.GetStartupTimingsSummary()}" +
            $"\nSummary:\n{diag.Summary}";
    }

    private void ShowTemporaryFeedback(string message)
    {
        FooterFeedbackText.Text = message;
        FooterFeedbackText.Visibility = Visibility.Visible;
        _feedbackTimer.Stop();
        _feedbackTimer.Start();
    }

    private void OnExitAppClicked(object sender, RoutedEventArgs e)
    {
        App.ExitApplication();
    }

    protected override void OnClosed(EventArgs e)
    {
        _feedbackTimer.Stop();
        _adaptiveSampleTimer.Stop();
        PreviewPlayer.Close();
        StopCustomizeVideoPreview();

        _settingsService.LogMessage("Dashboard window closed. Moonlit remains active in background and accessible via system tray.");
        App.TrayIconService?.ShowBalloon("Moonlit", "Moonlit is active in the background. Click the tray icon anytime to reopen settings.");

        base.OnClosed(e);
    }

    // ==================== CUSTOMIZE TAB & THEME INFRASTRUCTURE ====================

    private void InitializeCustomizeThemeSection()
    {
        var activeTheme = _themeManager.ResolveRenderableTheme(_currentSettings.SelectedThemeId);
        _currentSettings.SelectedThemeId = activeTheme.Metadata.Id;

        MountThemePreview(activeTheme);
        PopulateAppearanceDropdown(activeTheme);
        RenderThemeCards();

        if (CustomizeTab.IsSelected)
        {
            StartCustomizeVideoPreview();
        }
    }

    private void MountThemePreview(IClockThemeModule themeModule)
    {
        _customizeThemeView = themeModule.CreateView();
        CustomizeThemeHost.Content = _customizeThemeView.VisualElement;
        CustomizeActiveThemeBadgeText.Text = $"Theme: {themeModule.Metadata.Name}";

        // Theme-controlled capability: hide clock position option when theme locks clock placement
        ClockAlignmentPanel.Visibility = themeModule.Metadata.SupportsClockAlignment
            ? Visibility.Visible
            : Visibility.Collapsed;

        ApplyCustomizeThemeContext();
    }

    private void PopulateAppearanceDropdown(IClockThemeModule themeModule)
    {
        _isUpdatingThemeControls = true;
        try
        {
            ThemeAppearanceComboBox.ItemsSource = themeModule.Metadata.SupportedAppearances;
            var targetMode = ThemeRenderContext.ParseAppearanceMode(_currentSettings.ThemeAppearanceMode);

            ThemeAppearanceOption? selected = null;
            foreach (var option in themeModule.Metadata.SupportedAppearances)
            {
                if (option.Mode == targetMode)
                {
                    selected = option;
                    break;
                }
            }

            ThemeAppearanceComboBox.SelectedItem = selected ?? themeModule.Metadata.SupportedAppearances[0];
            UpdateAppearanceDescriptionText();
        }
        finally
        {
            _isUpdatingThemeControls = false;
        }
    }

    private void UpdateAppearanceDescriptionText()
    {
        if (ThemeAppearanceComboBox.SelectedItem is not ThemeAppearanceOption option)
            return;

        if (option.Mode == ThemeAppearanceMode.Adaptive)
        {
            var resolvedTone = _isAdaptiveLightDetected ? "Light" : "Dark";
            ThemeAppearanceDescriptionText.Text = $"{option.Description} Active tone: {resolvedTone}.";
        }
        else
        {
            ThemeAppearanceDescriptionText.Text = option.Description;
        }
    }

    private void ApplyCustomizeThemeContext()
    {
        if (_customizeThemeView is null)
            return;

        var context = ThemeRenderContext.FromSettings(
            _currentSettings,
            showDismissHint: false,
            isLightBackdropDetected: _isAdaptiveLightDetected
        );
        _customizeThemeView.ApplyContext(context);
        UpdateAppearanceDescriptionText();
    }

    private void RenderThemeCards()
    {
        ThemesGrid.Children.Clear();
        var themes = _themeManager.GetAllThemes();
        ThemeCountText.Text = $"{themes.Count} Themes";

        for (int i = 0; i < themes.Count; i++)
        {
            var theme = themes[i];
            bool isSelected = string.Equals(theme.Metadata.Id, _currentSettings.SelectedThemeId, StringComparison.OrdinalIgnoreCase);
            bool isImplemented = theme.Metadata.IsImplemented;

            var cardBorder = new Border
            {
                Background = isSelected ? new SolidColorBrush(Color.FromRgb(0x1D, 0x26, 0x3A)) : new SolidColorBrush(Color.FromRgb(0x14, 0x18, 0x21)),
                BorderBrush = isSelected
                    ? (Brush)FindResource("AccentBrush")
                    : (Brush)FindResource("CardBorderBrush"),
                BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16),
                Margin = i % 2 == 0 ? new Thickness(0, 0, 8, 10) : new Thickness(8, 0, 0, 10),
                Cursor = Cursors.Hand,
                Opacity = isImplemented ? 1.0 : 0.85
            };

            var stack = new StackPanel();

            // Header row: Name + Status Pill
            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleText = new TextBlock
            {
                Text = theme.Metadata.Name,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("PrimaryTextBrush"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(titleText, 0);
            headerGrid.Children.Add(titleText);

            var badgeBg = isSelected
                ? (Brush)FindResource("ReadyBgBrush")
                : (isImplemented ? new SolidColorBrush(Color.FromRgb(0x1E, 0x28, 0x3C)) : (Brush)FindResource("WarningBgBrush"));
            var badgeFg = isSelected
                ? (Brush)FindResource("ReadyBrush")
                : (isImplemented ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("WarningBrush"));

            var badgeBorder = new Border
            {
                Background = badgeBg,
                BorderBrush = badgeFg,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 2, 9, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = isSelected ? "Active" : theme.Metadata.StatusBadge,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = badgeFg
                }
            };
            Grid.SetColumn(badgeBorder, 1);
            headerGrid.Children.Add(badgeBorder);
            stack.Children.Add(headerGrid);

            stack.Children.Add(new TextBlock
            {
                Text = $"by {theme.Metadata.Author}  •  v{theme.Metadata.Version}",
                FontSize = 11,
                Foreground = (Brush)FindResource("MutedTextBrush"),
                Margin = new Thickness(0, 0, 0, 6)
            });

            stack.Children.Add(new TextBlock
            {
                Text = theme.Metadata.Description,
                FontSize = 12,
                Foreground = (Brush)FindResource("SecondaryTextBrush"),
                TextWrapping = TextWrapping.Wrap,
                MinHeight = 34
            });

            cardBorder.Child = stack;
            cardBorder.MouseLeftButtonUp += (_, _) => OnThemeCardClicked(theme);
            ThemesGrid.Children.Add(cardBorder);
        }
    }

    private void OnThemeCardClicked(IClockThemeModule theme)
    {
        if (!theme.Metadata.IsImplemented)
        {
            ThemeSelectionNoticeText.Text = $"'{theme.Metadata.Name}' is registered and queued for implementation next. Keep using 'Default' to test theme switching and adaptive contrast.";
            ThemeSelectionNoticeText.Visibility = Visibility.Visible;
            return;
        }

        ThemeSelectionNoticeText.Visibility = Visibility.Collapsed;
        if (string.Equals(_currentSettings.SelectedThemeId, theme.Metadata.Id, StringComparison.OrdinalIgnoreCase))
            return;

        _currentSettings.SelectedThemeId = theme.Metadata.Id;
        MountThemePreview(theme);
        PopulateAppearanceDropdown(theme);
        RenderThemeCards();
        _lockSessionManager.UpdateSettings(_currentSettings);
        ShowTemporaryFeedback($"Selected theme: {theme.Metadata.Name}");
    }

    private void OnThemeAppearanceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _isUpdatingThemeControls)
            return;

        if (ThemeAppearanceComboBox.SelectedItem is ThemeAppearanceOption option)
        {
            _currentSettings.ThemeAppearanceMode = option.Mode.ToString();
            if (option.Mode == ThemeAppearanceMode.Adaptive)
            {
                SampleAdaptiveBackdropLuminance();
                if (CustomizeTab.IsSelected)
                {
                    _adaptiveSampleTimer.Start();
                }
            }
            else
            {
                _adaptiveSampleTimer.Stop();
            }

            ApplyCustomizeThemeContext();
            _lockSessionManager.UpdateSettings(_currentSettings);
        }
    }

    private void OnMainTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, MainTabControl))
            return;

        if (CustomizeTab.IsSelected)
        {
            if (_isPreviewPlaying)
            {
                PausePlayback();
            }
            StartCustomizeVideoPreview();
        }
        else
        {
            StopCustomizeVideoPreview();
        }
    }

    private void StartCustomizeVideoPreview()
    {
        var videoPath = _currentSettings.VideoPath;
        var hasValidVideo = !string.IsNullOrWhiteSpace(videoPath) && _videoService.ValidateVideoFile(videoPath).IsValid;

        if (hasValidVideo && videoPath != null)
        {
            CustomizeNoVideoBadge.Visibility = Visibility.Collapsed;
            CustomizePreviewPlayer.Visibility = Visibility.Visible;

            if (!string.Equals(_loadedCustomizeVideoPath, videoPath, StringComparison.OrdinalIgnoreCase))
            {
                _loadedCustomizeVideoPath = videoPath;
                CustomizePreviewPlayer.Source = new Uri(videoPath, UriKind.Absolute);
            }

            CustomizePreviewPlayer.IsMuted = true;
            CustomizePreviewPlayer.Position = TimeSpan.Zero;
            CustomizePreviewPlayer.Play();
        }
        else
        {
            _loadedCustomizeVideoPath = null;
            CustomizePreviewPlayer.Stop();
            CustomizePreviewPlayer.Source = null;
            CustomizePreviewPlayer.Visibility = Visibility.Collapsed;
            CustomizeNoVideoBadge.Visibility = Visibility.Visible;
        }

        if (ThemeRenderContext.ParseAppearanceMode(_currentSettings.ThemeAppearanceMode) == ThemeAppearanceMode.Adaptive)
        {
            SampleAdaptiveBackdropLuminance();
            _adaptiveSampleTimer.Start();
        }
        else
        {
            _adaptiveSampleTimer.Stop();
        }
    }

    private void StopCustomizeVideoPreview()
    {
        _adaptiveSampleTimer.Stop();
        try
        {
            CustomizePreviewPlayer.Stop();
            CustomizePreviewPlayer.Close();
            _loadedCustomizeVideoPath = null;
        }
        catch
        {
            // Safe cleanup if media element is not open
        }
    }

    private void SampleAdaptiveBackdropLuminance()
    {
        if (ThemeRenderContext.ParseAppearanceMode(_currentSettings.ThemeAppearanceMode) != ThemeAppearanceMode.Adaptive)
            return;

        bool isLight = false;
        if (CustomizePreviewPlayer.Visibility == Visibility.Visible && CustomizePreviewPlayer.NaturalVideoWidth > 0)
        {
            isLight = AdaptiveBackdropAnalyzer.IsVisualPredominantlyLight(
                CustomizePreviewPlayer,
                CustomizePreviewPlayer.ActualWidth,
                CustomizePreviewPlayer.ActualHeight
            );
        }

        if (_isAdaptiveLightDetected != isLight)
        {
            _isAdaptiveLightDetected = isLight;
            ApplyCustomizeThemeContext();
        }
        else
        {
            UpdateAppearanceDescriptionText();
        }
    }

    private void OnCustomizePreviewMediaOpened(object? sender, EventArgs e)
    {
        CustomizePreviewPlayer.IsMuted = true;
        if (ThemeRenderContext.ParseAppearanceMode(_currentSettings.ThemeAppearanceMode) == ThemeAppearanceMode.Adaptive)
        {
            SampleAdaptiveBackdropLuminance();
        }
    }

    private void OnCustomizePreviewMediaEnded(object? sender, EventArgs e)
    {
        // Repeated continuous playback with no pause while Customize tab is active
        if (CustomizeTab.IsSelected)
        {
            CustomizePreviewPlayer.Position = TimeSpan.Zero;
            CustomizePreviewPlayer.Play();
        }
    }

    private void OnCustomizePreviewMediaFailed(object? sender, string errorMessage)
    {
        _settingsService.LogMessage($"Customize preview media failed: {errorMessage}");
        CustomizePreviewPlayer.Visibility = Visibility.Collapsed;
        CustomizeNoVideoBadge.Visibility = Visibility.Visible;
    }
}
