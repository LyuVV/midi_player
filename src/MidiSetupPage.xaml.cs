using MidiPlayer.ViewModels;

namespace MidiPlayer;

public partial class MidiSetupPage : ContentPage
{
    private readonly MainPageViewModel _viewModel;
    private bool _initialized;

    public MidiSetupPage(MainPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_initialized)
            return;

        _initialized = true;
        await _viewModel.InitializeAsync();
    }
}