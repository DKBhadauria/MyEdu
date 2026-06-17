using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Media;
using KannadaTutor.App.Data;
using KannadaTutor.App.Services;
using KannadaTutor.App.ViewModels;
using KannadaTutor.App.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KannadaTutor.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        var dbPath = Path.Combine(FileSystem.AppDataDirectory, "kannada_tutor.db");
        builder.Services.AddDbContext<AppDbContext>(opt =>
            opt.UseSqlite($"Data Source={dbPath}"));

        builder.Services.AddSingleton<ApiService>();
        builder.Services.AddSingleton<LocalDbService>();
        builder.Services.AddSingleton<AudioService>();
        builder.Services.AddSingleton<ISpeechToText>(SpeechToText.Default);

        builder.Services.AddTransient<TranslatorViewModel>();
        builder.Services.AddTransient<HistoryViewModel>();
        builder.Services.AddTransient<PhrasesViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<FavoritesViewModel>();

        builder.Services.AddTransient<TranslatorPage>();
        builder.Services.AddTransient<HistoryPage>();
        builder.Services.AddTransient<PhrasesPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<FavoritesPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
