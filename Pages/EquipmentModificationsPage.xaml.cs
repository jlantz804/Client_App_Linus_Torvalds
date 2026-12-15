using Client_App.Models;

namespace Client_App;

[QueryProperty(nameof(SelectedActivity), "activity")]
public partial class EquipmentModificationsPage : ContentPage
{
    public ActivityItem? SelectedActivity { get; set; }
    private long? _editingModificationId;
    private bool _isAdmin;
    public EquipmentModificationsPage()
    {
        InitializeComponent();
        BindingContext= MauiProgram.BusinessLogic;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        Title = SelectedActivity?.Name ?? "New Equipment Modification";
        ModificationsCollection.IsVisible = SelectedActivity is not null;

        await MauiProgram.BusinessLogic.InitializeDrillsAsync();
        await LoadModificationsAsync();

        if (SelectedActivity is null)
        {
           OpenEditorToggle.IsChecked = true;
        }
    }

    private async Task LoadModificationsAsync()
    {
        try
        {
            _isAdmin = await MauiProgram.Supabase.IsCurrentUserAdminAsync();
            LockedSwitch.IsEnabled = _isAdmin;

            if (SelectedActivity is not ActivityItem activity)
            {
                return;
            }

            var modifications = await MauiProgram.BusinessLogic.GetEquipmentModificationsAsync();
            var activityModifications = modifications
                .Where(modification => modification.ActivityId == activity.Id)
                .OrderBy(modification => modification.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            foreach (var modification in activityModifications)
            {
                modification.CanEditOrDelete = !modification.Locked || _isAdmin;
            }

            ModificationsCollection.ItemsSource = activityModifications;
        }
    catch (Exception exception)
    {
        await DisplayAlertAsync("Could not load modifications", exception.Message, "OK");
    }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (ActivityPicker.SelectedItem is not ActivityItem activity)
        {
            await DisplayAlertAsync(
                "Missing activity", "Please choose an activity.", "OK");
            return;
        }
        var name = NameEntry.Text ?? "";
        var description = DescriptionEntry.Text ?? "";
        var image = ImageEntry.Text ?? "";
        var steps = ModificationStepsEntry.Text ?? "";

        List<string> schoolLevels = new List<string>();

        if (ElementaryCheck.IsChecked)
        {
            schoolLevels.Add("Elementary School");
        }

        if (MiddleCheck.IsChecked)
        {
            schoolLevels.Add("Middle School");
        }

        if (HighCheck.IsChecked)
        {
            schoolLevels.Add("High School");
        }

        if (schoolLevels.Count == 0)
        {
            await DisplayAlertAsync("Missing School Level",
                "Please select at least one school level.", "OK");
            return;
        }

        EquipmentModificationError result;
        bool locked = _isAdmin && LockedSwitch.IsToggled;

        if (_editingModificationId.HasValue)
        {
            result = await MauiProgram.BusinessLogic.UpdateEquipmentModificationAsync(
                _editingModificationId.Value, activity, name, description, image, steps, locked, schoolLevels);
        }
        else
        {
            result = await MauiProgram.BusinessLogic.AddEquipmentModification(activity, name, description, image, steps, locked, schoolLevels);
        }

        if(result != EquipmentModificationError.NoError)
        {
            await DisplayAlertAsync("Save failed", "Could not save the equipment modification.", "OK");
            return;
        }
        if (SelectedActivity is null)
        {
            await Shell.Current.GoToAsync("..");
            return;
        }

        OnClearClicked(sender, e);
        OpenEditorToggle.IsChecked = false;
        await LoadModificationsAsync();
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        var button = sender as Button;
        var modification = button?.CommandParameter as EquipmentModification;

        if (modification == null || !modification.CanEditOrDelete)
        {
            return;
        }
        bool confirmed = await DisplayAlertAsync( "Delete equipment modification",
            $"Delete {modification.Name}?", "Delete", "Cancel");

        if (!confirmed)
        {
            return;
        }

        var result = await MauiProgram.BusinessLogic
            .DeleteEquipmentModificationsAsync(modification);

        if (result == EquipmentModificationError.NoRowDeleted)
        {
            await DisplayAlertAsync("Delete failed", "No row was deleted.", "OK");
            return;
        }

        if (result != EquipmentModificationError.NoError)
        {
            await DisplayAlertAsync( "Delete failed",
                "Could not delete the equipment modification.", "OK");
            return;
        }

        await LoadModificationsAsync();
    }

    private void OnEditClicked(object? sender, EventArgs e)
    {
        var button = sender as Button;
        var selectedItem = button?.CommandParameter;
        var modification = selectedItem as EquipmentModification;

        if (modification == null)
        {
            return;
        }

        _editingModificationId = modification.Id;

        var activities = MauiProgram.BusinessLogic.Activities;
        ActivityPicker.SelectedItem = activities.FirstOrDefault( 
            activity => activity.Id == modification.ActivityId);

        NameEntry.Text = modification.Name;
        DescriptionEntry.Text = modification.Description;
        ImageEntry.Text = modification.Image;
        ModificationStepsEntry.Text = modification.Steps;
        LockedSwitch.IsToggled = modification.Locked;

        ElementaryCheck.IsChecked = modification.SchoolLevels.Contains("Elementary School");
        MiddleCheck.IsChecked = modification.SchoolLevels.Contains("Middle School");
        HighCheck.IsChecked = modification.SchoolLevels.Contains("High School");


        OpenEditorToggle.IsChecked = true;
    }

    private async void OnEditorCheckedChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (!e.Value)
        {
            if (SelectedActivity == null)
            {
                await Shell.Current.GoToAsync("..");
                return;
            }

            _editingModificationId = null;
            LockedSwitch.IsToggled = false;
            OnClearClicked(sender, e);
            return;
        }
        if (_editingModificationId != null || SelectedActivity == null)
        {
            return;
        }

        ActivityPicker.SelectedItem = null;

        foreach (var activity in MauiProgram.BusinessLogic.Activities)
        {
            if (activity.Id == SelectedActivity.Id)
            {
                ActivityPicker.SelectedItem = activity;
                break;
            }
        }

    }


    private void OnClearClicked(object? sender, EventArgs e)
    {
        ActivityPicker.SelectedIndex = -1;
        NameEntry.Text = "";
        ImageEntry.Text = "";
        DescriptionEntry.Text = "";
        ModificationStepsEntry.Text = "";
        ElementaryCheck.IsChecked = false;
        MiddleCheck.IsChecked = false;
        HighCheck.IsChecked = false;
    }
    
}