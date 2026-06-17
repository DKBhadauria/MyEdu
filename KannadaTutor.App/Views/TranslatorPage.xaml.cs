using KannadaTutor.App.ViewModels;

namespace KannadaTutor.App.Views;

public partial class TranslatorPage : ContentPage
{
    public TranslatorPage(TranslatorViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
