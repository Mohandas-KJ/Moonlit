using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Moonlit.Views;

/// <summary>
/// UserControl rendering a dynamic digital clock and date overlay over the video background.
/// </summary>
public partial class ClockOverlay : UserControl
{
    private readonly DispatcherTimer _clockTimer;
    private bool _use24HourFormat;
    private bool _showSeconds;
    private string _clockAlignment = "Center";

    public ClockOverlay()
    {
        InitializeComponent();

        _clockTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _clockTimer.Tick += (_, _) => UpdateTimeDisplay();

        Loaded += (_, _) =>
        {
            UpdateTimeDisplay();
            _clockTimer.Start();
        };

        Unloaded += (_, _) => _clockTimer.Stop();
    }

    public bool Use24HourFormat
    {
        get => _use24HourFormat;
        set
        {
            _use24HourFormat = value;
            UpdateTimeDisplay();
        }
    }

    public bool ShowSeconds
    {
        get => _showSeconds;
        set
        {
            _showSeconds = value;
            ClockSecondsText.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            UpdateTimeDisplay();
        }
    }

    public string ClockAlignment
    {
        get => _clockAlignment;
        set
        {
            _clockAlignment = value;
            ApplyAlignment(value);
        }
    }

    public double DimmingOpacity
    {
        get => DimmingLayer.Opacity;
        set => DimmingLayer.Opacity = Math.Clamp(value, 0.0, 0.85);
    }

    public bool ShowDismissHint
    {
        get => DismissHintBorder.Visibility == Visibility.Visible;
        set => DismissHintBorder.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Adjusts clock typography, scrim, and drop shadows between Dark (default) and Light aesthetics.
    /// </summary>
    public void ApplyAppearanceTone(bool isLight)
    {
        if (isLight)
        {
            DimmingLayer.Background = Brushes.White;
            VignetteLayer.Opacity = 0.14;
            ClockTimeText.Foreground = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            ClockSecondsText.Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55));
            ClockAmPmText.Foreground = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
            ClockDateText.Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            DismissHintStarText.Foreground = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB));
            DismissHintLabelText.Foreground = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            SetTextShadowColor(Colors.White, 0.65);
        }
        else
        {
            DimmingLayer.Background = Brushes.Black;
            VignetteLayer.Opacity = 0.45;
            ClockTimeText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
            ClockSecondsText.Foreground = new SolidColorBrush(Color.FromRgb(0xD0, 0xD6, 0xE2));
            ClockAmPmText.Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0xB4, 0xFF));
            ClockDateText.Foreground = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            DismissHintStarText.Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0xB4, 0xFF));
            DismissHintLabelText.Foreground = new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1));
            SetTextShadowColor(Colors.Black, 0.85);
        }
    }

    private void SetTextShadowColor(Color shadowColor, double primaryOpacity)
    {
        if (ClockTimeText.Effect is System.Windows.Media.Effects.DropShadowEffect timeShadow)
        {
            timeShadow.Color = shadowColor;
            timeShadow.Opacity = primaryOpacity;
        }
        if (ClockSecondsText.Effect is System.Windows.Media.Effects.DropShadowEffect secShadow)
        {
            secShadow.Color = shadowColor;
            secShadow.Opacity = Math.Max(0.6, primaryOpacity - 0.05);
        }
        if (ClockAmPmText.Effect is System.Windows.Media.Effects.DropShadowEffect ampmShadow)
        {
            ampmShadow.Color = shadowColor;
            ampmShadow.Opacity = Math.Max(0.6, primaryOpacity - 0.05);
        }
        if (ClockDateText.Effect is System.Windows.Media.Effects.DropShadowEffect dateShadow)
        {
            dateShadow.Color = shadowColor;
            dateShadow.Opacity = Math.Max(0.6, primaryOpacity - 0.05);
        }
        if (DismissHintLabelText.Effect is System.Windows.Media.Effects.DropShadowEffect hintShadow)
        {
            hintShadow.Color = shadowColor;
            hintShadow.Opacity = primaryOpacity;
        }
    }

    /// <summary>
    /// Smoothly animates the opacity of the bottom dismiss / sign-in hint label.
    /// </summary>
    public void AnimateHintOpacity(double targetOpacity, TimeSpan duration)
    {
        var anim = new System.Windows.Media.Animation.DoubleAnimation(targetOpacity, duration);
        DismissHintBorder.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    /// <summary>
    /// Smoothly animates vertical translation of the clock and date text elements only,
    /// keeping full-screen dimming and vignette layers stationary to prevent visual edge artifacts.
    /// </summary>
    public void AnimateClockOffset(double targetY, TimeSpan duration, System.Windows.Media.Animation.EasingFunctionBase? easing = null)
    {
        var anim = new System.Windows.Media.Animation.DoubleAnimation
        {
            To = targetY,
            Duration = duration,
            EasingFunction = easing
        };
        ClockTextTranslateTransform.BeginAnimation(TranslateTransform.YProperty, anim);
    }

    /// <summary>
    /// Resets the clock and date vertical translation back to default immediately.
    /// </summary>
    public void ResetClockOffset()
    {
        ClockTextTranslateTransform.BeginAnimation(TranslateTransform.YProperty, null);
        ClockTextTranslateTransform.Y = 0;
    }

    public void ApplyAlignment(string alignment)
    {
        switch (alignment)
        {
            case "BottomLeft":
                ClockContainer.HorizontalAlignment = HorizontalAlignment.Left;
                ClockContainer.VerticalAlignment = VerticalAlignment.Bottom;
                ClockStackPanel.HorizontalAlignment = HorizontalAlignment.Left;
                break;
            case "TopLeft":
                ClockContainer.HorizontalAlignment = HorizontalAlignment.Left;
                ClockContainer.VerticalAlignment = VerticalAlignment.Top;
                ClockStackPanel.HorizontalAlignment = HorizontalAlignment.Left;
                break;
            case "BottomRight":
                ClockContainer.HorizontalAlignment = HorizontalAlignment.Right;
                ClockContainer.VerticalAlignment = VerticalAlignment.Bottom;
                ClockStackPanel.HorizontalAlignment = HorizontalAlignment.Right;
                break;
            case "Center":
            default:
                ClockContainer.HorizontalAlignment = HorizontalAlignment.Center;
                ClockContainer.VerticalAlignment = VerticalAlignment.Center;
                ClockStackPanel.HorizontalAlignment = HorizontalAlignment.Center;
                break;
        }
    }

    public void UpdateTimeDisplay()
    {
        var now = DateTime.Now;

        if (_use24HourFormat)
        {
            ClockTimeText.Text = now.ToString("HH:mm");
            ClockAmPmText.Visibility = Visibility.Collapsed;
        }
        else
        {
            ClockTimeText.Text = now.ToString("h:mm");
            ClockAmPmText.Text = now.ToString("tt");
            ClockAmPmText.Visibility = Visibility.Visible;
        }

        if (_showSeconds)
        {
            ClockSecondsText.Text = now.ToString(":ss");
            ClockSecondsText.Visibility = Visibility.Visible;
        }
        else
        {
            ClockSecondsText.Visibility = Visibility.Collapsed;
        }

        ClockDateText.Text = now.ToString("dddd, MMMM d");
    }
}
