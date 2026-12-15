using Client_App.Models;

namespace Client_App;

public partial class EquipmentActivitiesPage : ContentPage
{
    public EquipmentActivitiesPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            var modifications = await MauiProgram.BusinessLogic.GetEquipmentModificationsAsync();
            var activityIds = modifications.Select(modification => modification.ActivityId).ToHashSet();
            var activities = await MauiProgram.Supabase.GetAllActivitiesAsync();

            ActivitiesCollection.ItemsSource = activities
                .Where(activity => activityIds.Contains(activity.Id))
                .ToList();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Could not load activities", exception.Message, "OK");
        }
    }

    private async void OnActivityClicked(object? sender, EventArgs e)
    {
        if (sender is Button button && button.CommandParameter is ActivityItem activity)
        {
            await Shell.Current.GoToAsync(
                nameof(EquipmentModificationsPage),
                new ShellNavigationQueryParameters { ["activity"] = activity });
        }
    }

    private async void OnNewClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(EquipmentModificationsPage));
    }
}
