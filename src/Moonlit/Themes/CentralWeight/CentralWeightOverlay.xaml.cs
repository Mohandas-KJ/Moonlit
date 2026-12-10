using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Moonlit.Themes.CentralWeight;

/// <summary>
/// Fixed top-center bold rounded clock and date overlay inspired by modern macOS Lock Screen typography.
/// Position is intentionally fixed at upper-center regardless of alignment settings.
/// </summary>
public partial class CentralWeightOverlay : UserControl
{
    private readonly DispatcherTimer _clockTimer;
    private bool _use24HourFormat;

    public CentralWeightOverlay()
    {
        InitializeComponent();
        UpdateTimeDisplay();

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

    public void ApplyAppearanceTone(bool isLight)
    {
        if (isLight)
        {
            DimmingLayer.Background = Brushes.White;
            VignetteLayer.Opacity = 0.12;
            var inkBrush = new SolidColorBrush(Color.FromRgb(0x0F, 0x17, 0x2A));
            var dateBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B));
            ClockDateText.Foreground = dateBrush;
            ClockHourText.Foreground = inkBrush;
            ClockColonText.Foreground = inkBrush;
            ClockMinuteText.Foreground = inkBrush;
            DismissHintStarText.Foreground = dateBrush;
            DismissHintLabelText.Foreground = dateBrush;
            SetShadow(Colors.White, 0.55);
        }
        else
        {
            DimmingLayer.Background = Brushes.Black;
            VignetteLayer.Opacity = 0.25;
            ClockDateText.Foreground = new SolidColorBrush(Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF));
            var whiteBrush = new SolidColorBrush(Colors.White);
            ClockHourText.Foreground = whiteBrush;
            ClockColonText.Foreground = whiteBrush;
            ClockMinuteText.Foreground = whiteBrush;
            var hintBrush = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
            DismissHintStarText.Foreground = hintBrush;
            DismissHintLabelText.Foreground = hintBrush;
            SetShadow(Colors.Black, 0.42);
        }
    }

    private void SetShadow(Color color, double opacity)
    {
        if (ClockDateText.Effect is DropShadowEffect dateShadow)
        {
            dateShadow.Color = color;
            dateShadow.Opacity = opacity;
        }
        if (ClockHourText.Effect is DropShadowEffect hourShadow)
        {
            hourShadow.Color = color;
            hourShadow.Opacity = opacity;
        }
        if (ClockColonText.Effect is DropShadowEffect colonShadow)
        {
            colonShadow.Color = color;
            colonShadow.Opacity = opacity;
        }
        if (ClockMinuteText.Effect is DropShadowEffect minShadow)
        {
            minShadow.Color = color;
            minShadow.Opacity = opacity;
        }
        if (DismissHintLabelText.Effect is DropShadowEffect hintShadow)
        {
            hintShadow.Color = color;
            hintShadow.Opacity = Math.Min(0.85, opacity + 0.25);
        }
    }

    public void AnimateClockOffset(double targetY, TimeSpan duration, EasingFunctionBase? easing = null)
    {
        // Central Weight sits near the top edge, so clamp upward travel gently so it never clips off-screen
        double clampedTargetY = targetY < 0 ? -12 : 0;
        var anim = new DoubleAnimation
        {
            To = clampedTargetY,
            Duration = duration,
            EasingFunction = easing
        };
        ClockTextTranslateTransform.BeginAnimation(TranslateTransform.YProperty, anim);
    }

    public void ResetClockOffset()
    {
        ClockTextTranslateTransform.BeginAnimation(TranslateTransform.YProperty, null);
        ClockTextTranslateTransform.Y = 0;
    }

    public void AnimateHintOpacity(double targetOpacity, TimeSpan duration)
    {
        var anim = new DoubleAnimation(targetOpacity, duration);
        DismissHintBorder.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    public void UpdateTimeDisplay()
    {
        var (dateText, hourText, minuteText) = FormatDisplayValues(DateTime.Now, _use24HourFormat);
        ClockDateText.Text = dateText;
        ClockHourText.Text = hourText;
        ClockMinuteText.Text = minuteText;
    }

    public static (string DateText, string HourText, string MinuteText) FormatDisplayValues(DateTime timestamp, bool use24HourFormat)
    {
        var dateText = timestamp.ToString("dddd, MMMM d");
        var hourText = use24HourFormat ? timestamp.ToString("HH") : timestamp.ToString("%h");
        var minuteText = timestamp.ToString("mm");
        return (dateText, hourText, minuteText);
    }
}
