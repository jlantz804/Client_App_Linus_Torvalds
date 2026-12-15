using APEStudentAI.BusinessLogic;
using System.Collections.ObjectModel;

namespace APEStudentAI.App.Views;

[QueryProperty(nameof(ActivityId), "activityId")]
public partial class DrillCategoriesPage : ContentPage
{
    private readonly IActivityService _activityService;
    public string ActivityId { get; set; } = string.Empty;
    public string ActivityName { get; private set; } = "Activity";
    public ObservableCollection<DrillCategoryOption> Categories { get; } = [];

    public DrillCategoriesPage(IActivityService activityService)
    {
        InitializeComponent();
        Shell.SetBackButtonBehavior(this, new BackButtonBehavior
        {
            Command = new Command(async () => await NavigateBackOnePageAsync())
        });
        _activityService = activityService;
        Categories.Add(new DrillCategoryOption("Drills", null));
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (int.TryParse(ActivityId, out var activityId))
        {
            var activity = await _activityService.GetActivityAsync(activityId);
            ActivityName = activity?.Name ?? "Activity";
            OnPropertyChanged(nameof(ActivityName));
            Categories.Clear();
            Categories.Add(new DrillCategoryOption("Drills", null));
            foreach (var subcategory in await StudentDrillData.GetSubcategoriesAsync(activityId))
            {
                Categories.Add(new DrillCategoryOption(subcategory.Name, subcategory.Id));
            }
        }
    }

    private async void CategorySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not DrillCategoryOption category || !int.TryParse(ActivityId, out var activityId))
        {
            return;
        }

        ((CollectionView)sender!).SelectedItem = null;
        var route = $"{StudentRoutes.Drills}?activityId={activityId}";
        if (category.SubcategoryId is long subcategoryId)
        {
            route += $"&subcategoryId={subcategoryId}";
        }

        await Shell.Current.GoToAsync(route);
    }

    private async Task NavigateBackOnePageAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}

public sealed record DrillCategoryOption(string Name, long? SubcategoryId);
