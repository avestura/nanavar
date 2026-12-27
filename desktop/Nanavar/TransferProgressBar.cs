using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace Nanavar.Desktop;

public sealed class TransferProgressBar : ProgressBar
{
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(double), typeof(TransferProgressBar),
        new PropertyMetadata(0d, (control, _) => ((TransferProgressBar)control).Update()));

    public double Target
    {
        get => (double)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    public TransferProgressBar()
    {
        // A virtualized list can reuse this control for an unrelated download.
        DataContextChanged += (_, _) => Reset();
        Unloaded += (_, _) => Reset();
    }

    private void Reset()
    {
        BeginAnimation(ValueProperty, null);
        Value = Target;
    }

    private void Update()
    {
        var previous = Value;
        Reset();
        if (IsLoaded && IsVisible && !IsIndeterminate && SystemParameters.ClientAreaAnimation &&
            DataContext is TransferRow { Job.State: Core.TransferState.InProgress } && Target > previous)
        {
            BeginAnimation(ValueProperty, new DoubleAnimation(previous, Target, TimeSpan.FromMilliseconds(150))
            {
                FillBehavior = FillBehavior.Stop
            });
        }
    }
}
