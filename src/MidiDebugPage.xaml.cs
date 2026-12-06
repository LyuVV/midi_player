using MidiPlayer.ViewModels;

namespace MidiPlayer;

public partial class MidiDebugPage : ContentPage
{
    private readonly MidiDebugViewModel _viewModel;

    public MidiDebugPage(MidiDebugViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _viewModel.ScrollToEndRequested += OnScrollToEndRequested;
    }

    private void OnScrollToEndRequested(object? sender, EventArgs e)
    {
        if (_viewModel.Lines.Count > 0)
            LogView.ScrollTo(_viewModel.Lines.Count - 1, position: ScrollToPosition.End, animate: false);
    }
}
