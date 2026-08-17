namespace MidiPlayer;

public sealed class MainTabbedPage : TabbedPage
{
    public MainTabbedPage(TracksPage tracksPage, MidiSetupPage midiSetupPage, SettingsPage settingsPage)
    {
        Children.Add(tracksPage);
        Children.Add(midiSetupPage);
        Children.Add(settingsPage);
    }
}