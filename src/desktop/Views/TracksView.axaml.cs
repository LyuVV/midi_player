using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Controls;
using MidiPlayer.Desktop.ViewModels;

namespace MidiPlayer.Desktop.Views;

public partial class TracksView : UserControl
{
    private MainViewModel? _viewModel;

    public TracksView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Tracks.CollectionChanged -= OnTracksChanged;
        }

        _viewModel = DataContext as MainViewModel;
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            _viewModel.Tracks.CollectionChanged += OnTracksChanged;
            RebuildCards();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CardWidth))
        {
            foreach (var child in TracksPanel.Children)
                child.Width = _viewModel!.CardWidth;
        }
    }

    private void OnTracksChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildCards();

    private void RebuildCards()
    {
        if (_viewModel is null)
            return;

        TracksPanel.Children.Clear();
        foreach (var track in _viewModel.Tracks)
        {
            TracksPanel.Children.Add(new TrackCardView
            {
                DataContext = track,
                Width = _viewModel.CardWidth,
            });
        }
    }
}
