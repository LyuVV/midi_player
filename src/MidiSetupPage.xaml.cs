using MidiPlayer.ViewModels;

namespace MidiPlayer;

public partial class MidiSetupPage : ContentPage
{
    public MidiSetupPage(MainPageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}