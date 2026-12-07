using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using MidiPlayer.Models;
using MidiPlayer.Services;

namespace MidiPlayer.Desktop.ViewModels;

public sealed class SettingsViewModel : INotifyPropertyChanged
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly AppConfigLoader _configLoader;
    private readonly MainViewModel _mainViewModel;
    private readonly IAppEnvironment _environment;
    private readonly ILogger<SettingsViewModel> _logger;
    private bool _loading;
    private string _activeProfile = "";
    private string _newProfileName = "";
    private string _editorText = "";
    private string _statusText = "";

    public SettingsViewModel(
        AppConfigLoader configLoader,
        MainViewModel mainViewModel,
        IAppEnvironment environment,
        ILogger<SettingsViewModel> logger)
    {
        _configLoader = configLoader;
        _mainViewModel = mainViewModel;
        _environment = environment;
        _logger = logger;

        SaveCommand = new RelayCommand(() => _ = SaveAsync());
        CreateProfileCommand = new RelayCommand(() => _ = CreateProfileAsync());
        DeleteProfileCommand = new RelayCommand(() => _ = DeleteProfileAsync());
        OpenFolderCommand = new RelayCommand(OpenProfilesFolder);
    }

    public ObservableCollection<string> ProfileNames { get; } = [];

    public string ActiveProfile
    {
        get => _activeProfile;
        set
        {
            if (_loading || string.Equals(_activeProfile, value, StringComparison.Ordinal) || string.IsNullOrWhiteSpace(value))
                return;

            _activeProfile = value;
            OnPropertyChanged();
            _ = SwitchProfileAsync(value);
        }
    }

    public string NewProfileName
    {
        get => _newProfileName;
        set
        {
            _newProfileName = value;
            OnPropertyChanged();
        }
    }

    public string EditorText
    {
        get => _editorText;
        set
        {
            _editorText = value;
            OnPropertyChanged();
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public ICommand SaveCommand { get; }

    public ICommand CreateProfileCommand { get; }

    public ICommand DeleteProfileCommand { get; }

    public ICommand OpenFolderCommand { get; }

    public async Task LoadAsync()
    {
        _loading = true;
        try
        {
            await RefreshProfileNamesAsync();
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            var config = await _configLoader.LoadAsync();
            EditorText = JsonSerializer.Serialize(config, JsonOptions);
            StatusText = $"Profile '{_activeProfile}'. Edit the JSON and press Save & Apply.";
        }
        catch (Exception ex)
        {
            StatusText = $"Load failed: {ex.Message}";
            _logger.LogError(ex, "Failed to load settings");
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task RefreshProfileNamesAsync()
    {
        var names = await _configLoader.GetProfileNamesAsync();
        ProfileNames.Clear();
        foreach (var name in names)
            ProfileNames.Add(name);
    }

    private async Task SwitchProfileAsync(string name)
    {
        try
        {
            await _configLoader.SwitchProfileAsync(name);
            await _mainViewModel.ReloadConfigAsync();
            await LoadAsync();
            StatusText = $"Switched to profile '{name}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Switch failed: {ex.Message}";
            _logger.LogError(ex, "Failed to switch profile");
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            var config = JsonSerializer.Deserialize<AppConfig>(EditorText, JsonOptions)
                ?? throw new InvalidOperationException("Configuration is empty.");
            await _configLoader.SaveAsync(config);
            await _mainViewModel.ReloadConfigAsync();
            StatusText = $"Saved and applied profile '{_configLoader.ActiveProfile}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Save failed: {ex.Message}";
            _logger.LogError(ex, "Failed to save settings");
        }
    }

    private async Task CreateProfileAsync()
    {
        try
        {
            var name = NewProfileName.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                StatusText = "Enter a profile name first.";
                return;
            }

            var config = JsonSerializer.Deserialize<AppConfig>(EditorText, JsonOptions)
                ?? throw new InvalidOperationException("Configuration is empty.");
            await _configLoader.CreateProfileAsync(name, config);
            await RefreshProfileNamesAsync();
            await SwitchProfileAsync(name);
            NewProfileName = "";
        }
        catch (Exception ex)
        {
            StatusText = $"Create failed: {ex.Message}";
            _logger.LogError(ex, "Failed to create profile");
        }
    }

    private async Task DeleteProfileAsync()
    {
        try
        {
            await _configLoader.DeleteProfileAsync(_activeProfile);
            await RefreshProfileNamesAsync();
            _activeProfile = _configLoader.ActiveProfile;
            OnPropertyChanged(nameof(ActiveProfile));
            await LoadAsync();
            StatusText = $"Deleted profile. Active profile: '{_activeProfile}'.";
        }
        catch (Exception ex)
        {
            StatusText = $"Delete failed: {ex.Message}";
            _logger.LogError(ex, "Failed to delete profile");
        }
    }

    private void OpenProfilesFolder()
    {
        try
        {
            var path = Path.Combine(_environment.AppDataDirectory, "profiles");
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText = $"Cannot open folder: {ex.Message}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
