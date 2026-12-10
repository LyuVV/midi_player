using Avalonia.Controls;
using MidiPlayer.Desktop.ViewModels;

namespace MidiPlayer.Desktop.Views;

public partial class DebugView : UserControl
{
    private MidiDebugViewModel? _viewModel;

    public DebugView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_viewModel is not null)
            _viewModel.ScrollToEndRequested -= OnScrollToEnd;

        _viewModel = DataContext as MidiDebugViewModel;
        if (_viewModel is not null)
            _viewModel.ScrollToEndRequested += OnScrollToEnd;
    }

    private void OnScrollToEnd(object? sender, EventArgs e) => LogScroll.ScrollToEnd();
}
