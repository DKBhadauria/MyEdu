using KannadaTutor.App.Views;

namespace KannadaTutor.App;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute("Settings", typeof(SettingsPage));
    }
}
