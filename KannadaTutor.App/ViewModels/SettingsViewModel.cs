using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KannadaTutor.App.Services;

namespace KannadaTutor.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ApiService _api;

    [ObservableProperty] private string apiBaseUrl = string.Empty;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private bool isTesting;

    public SettingsViewModel(ApiService api)
    {
        _api = api;
        ApiBaseUrl = _api.GetBaseUrl();
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        IsTesting = true;
        StatusMessage = string.Empty;
        try
        {
            _api.UpdateBaseUrl(ApiBaseUrl);
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            var response = await http.GetAsync($"{ApiBaseUrl.TrimEnd('/')}/health");
            StatusMessage = response.IsSuccessStatusCode
                ? "Connected successfully!"
                : $"Server responded with: {response.StatusCode}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Connection failed: {ex.Message}";
        }
        finally
        {
            IsTesting = false;
        }
    }

    [RelayCommand]
    private void SaveSettings()
    {
        _api.UpdateBaseUrl(ApiBaseUrl);
        StatusMessage = "Settings saved.";
    }
}
