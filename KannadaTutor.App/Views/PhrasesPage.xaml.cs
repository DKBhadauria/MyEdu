using KannadaTutor.App.ViewModels;

namespace KannadaTutor.App.Views;

public partial class PhrasesPage : ContentPage
{
    private readonly PhrasesViewModel _vm;

    public PhrasesPage(PhrasesViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_vm.Phrases.Any())
            await _vm.LoadCommand.ExecuteAsync(null);
    }
}
