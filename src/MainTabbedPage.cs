namespace MidiPlayer;

public sealed class MainTabbedPage : TabbedPage
{
    public MainTabbedPage(
        TracksPage tracksPage,
        MidiSetupPage midiSetupPage,
        MidiDebugPage midiDebugPage,
        SettingsPage settingsPage)
    {
        Children.Add(tracksPage);
        Children.Add(midiSetupPage);
        Children.Add(midiDebugPage);
        Children.Add(settingsPage);
    }
}
