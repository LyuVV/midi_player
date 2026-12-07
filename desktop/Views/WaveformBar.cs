using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace MidiPlayer.Desktop.Views;

/// <summary>Draws an RMS waveform with the played part highlighted and a playhead. Drag to scrub.</summary>
public sealed class WaveformBar : Control
{
    public static readonly StyledProperty<double[]> SamplesProperty =
        AvaloniaProperty.Register<WaveformBar, double[]>(nameof(Samples), []);

    public static readonly StyledProperty<double> PositionFractionProperty =
        AvaloniaProperty.Register<WaveformBar, double>(nameof(PositionFraction));

    public static readonly StyledProperty<ICommand?> SeekCommandProperty =
        AvaloniaProperty.Register<WaveformBar, ICommand?>(nameof(SeekCommand));

    private static readonly IBrush BackgroundBrush = new SolidColorBrush(Color.Parse("#1B1F27"));
    private static readonly IBrush PlayedBrush = new SolidColorBrush(Color.Parse("#BB86FC"));
    private static readonly IBrush UpcomingBrush = new SolidColorBrush(Color.Parse("#4B5563"));
    private static readonly Pen PlayheadPen = new(new SolidColorBrush(Colors.White), 1.0);

    private bool _dragging;

    static WaveformBar()
    {
        AffectsRender<WaveformBar>(SamplesProperty);
        AffectsRender<WaveformBar>(PositionFractionProperty);
    }

    public double[] Samples
    {
        get => GetValue(SamplesProperty);
        set => SetValue(SamplesProperty, value);
    }

    public double PositionFraction
    {
        get => GetValue(PositionFractionProperty);
        set => SetValue(PositionFractionProperty, value);
    }

    public ICommand? SeekCommand
    {
        get => GetValue(SeekCommandProperty);
        set => SetValue(SeekCommandProperty, value);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        _dragging = true;
        e.Pointer.Capture(this);
        SeekFromPointer(e.GetPosition(this).X);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragging)
            SeekFromPointer(e.GetPosition(this).X);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging)
            return;

        _dragging = false;
        e.Pointer.Capture(null);
        if (SeekCommand?.CanExecute(-1.0) == true)
            SeekCommand.Execute(-1.0);
    }

    private void SeekFromPointer(double x)
    {
        var fraction = Math.Clamp(x / Math.Max(1.0, Bounds.Width), 0.0, 1.0);
        if (SeekCommand?.CanExecute(fraction) == true)
            SeekCommand.Execute(fraction);
    }

    public override void Render(DrawingContext context)
    {
        var area = Bounds;
        if (area.Width <= 0 || area.Height <= 0)
            return;

        context.FillRectangle(BackgroundBrush, area);

        var samples = Samples;
        if (samples.Length == 0)
            return;

        var step = area.Width / samples.Length;
        var barWidth = Math.Max(1.0, step * 0.7);
        var center = area.Height / 2.0;
        var playedIndex = PositionFraction * samples.Length;

        for (var i = 0; i < samples.Length; i++)
        {
            var amplitude = Math.Clamp(samples[i], 0.0, 1.0);
            var height = Math.Max(1.0, amplitude * area.Height * 0.9);
            var x = i * step + (step - barWidth) / 2.0;
            var brush = i <= playedIndex ? PlayedBrush : UpcomingBrush;
            context.FillRectangle(brush, new Rect(x, center - height / 2.0, barWidth, height));
        }

        var playheadX = Math.Clamp(PositionFraction, 0.0, 1.0) * area.Width;
        context.DrawLine(PlayheadPen, new Point(playheadX, 0), new Point(playheadX, area.Height));
    }
}
