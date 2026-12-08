using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Layout;
using Avalonia.Controls.Templates;
using MidiPlayer.Desktop.ViewModels;

namespace MidiPlayer.Desktop.Views;

public partial class TracksView : UserControl
{
    private MainViewModel? _viewModel;
    private bool _rebuilding;

    public TracksView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            RebuildGrid();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.TrackColumns) ||
            e.PropertyName == nameof(MainViewModel.Tracks))
            RebuildGrid();
    }

    private void RebuildGrid()
    {
        if (_viewModel is null || _rebuilding)
            return;

        _rebuilding = true;
        try
        {
            TracksHost.Children.Clear();
            TracksHost.ColumnDefinitions.Clear();
            TracksHost.RowDefinitions.Clear();

            var columns = Math.Clamp(_viewModel.TrackColumns, 1, 3);
            var rows = Math.Max(1, (_viewModel.Tracks.Count + columns - 1) / columns);

            for (var i = 0; i < columns; i++)
                TracksHost.ColumnDefinitions.Add(new ColumnDefinition(_viewModel.ColumnWidths[i], GridUnitType.Pixel));
            for (var i = 0; i < columns - 1; i++)
                TracksHost.ColumnDefinitions.Add(new ColumnDefinition(8, GridUnitType.Pixel));
            for (var r = 0; r < rows; r++)
                TracksHost.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            if (!Resources.TryGetValue("TrackCardTemplate", out var resource) || resource is not IDataTemplate template)
                return;

            for (var index = 0; index < _viewModel.Tracks.Count; index++)
            {
                if (template.Build(null) is not Control card)
                    continue;
                card.DataContext = _viewModel.Tracks[index];
                Grid.SetColumn(card, (index % columns) * 2);
                Grid.SetRow(card, index / columns);
                TracksHost.Children.Add(card);
            }

            for (var i = 0; i < columns - 1; i++)
            {
                var splitter = new GridSplitter
                {
                    ResizeDirection = GridResizeDirection.Columns,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Width = 6,
                    Background = new SolidColorBrush(Color.Parse("#4B5563")),
                };
                Grid.SetColumn(splitter, i * 2 + 1);
                Grid.SetRow(splitter, 0);
                Grid.SetRowSpan(splitter, rows);
                splitter.PointerReleased += OnSplitterReleased;
                TracksHost.Children.Add(splitter);
            }
        }
        finally
        {
            _rebuilding = false;
        }
    }

    private void OnSplitterReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_viewModel is null)
            return;

        var widths = new double[_viewModel.ColumnWidths.Length];
        var column = 0;
        for (var i = 0; i < TracksHost.ColumnDefinitions.Count && column < widths.Length; i++)
        {
            if (i % 2 != 0)
                continue;
            widths[column] = TracksHost.ColumnDefinitions[i].Width.Value;
            column++;
        }
        _viewModel.SetColumnWidths(widths);
    }

    private void OnSeekPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (sender is Slider slider && slider.DataContext is TrackViewModel track)
            track.EndSeek();
    }
}
