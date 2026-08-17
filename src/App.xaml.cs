using Microsoft.Extensions.DependencyInjection;
using MidiPlayer.ViewModels;

namespace MidiPlayer;

public partial class App : Application
{
    private readonly MainTabbedPage _mainPage;

    public App(MainTabbedPage mainPage)
    {
        InitializeComponent();
        _mainPage = mainPage;
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(_mainPage);
}
