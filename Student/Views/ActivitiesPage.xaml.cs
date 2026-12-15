using APEStudentAI.App.ViewModels;
using APEStudentAI.BusinessLogic.Models;
namespace APEStudentAI.App.Views;

public partial class ActivitiesPage : ContentPage
{
    private ActivitiesViewModel ViewModel => (ActivitiesViewModel)BindingContext;
    public ActivitiesPage(ActivitiesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await ViewModel.LoadAsync();
    }
    private async void ActivityTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is Activity activity)
        {
            await Shell.Current.GoToAsync($"{StudentRoutes.DrillCategories}?activityId={activity.Id}");
        }
    }
}
