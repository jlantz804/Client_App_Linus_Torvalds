using APEStudentAI.BusinessLogic;

namespace APEStudentAI.App.Views;

[QueryProperty(nameof(ActivityId), "activityId")]
public partial class DrillCategoriesPage : ContentPage
{
    private readonly IActivityService _activityService;
    public string ActivityId { get; set; } = string.Empty;
    public string ActivityName { get; private set; } = "Activity";
    public IReadOnlyList<string> Categories { get; } = ["Drills"];

    public DrillCategoriesPage(IActivityService activityService)
    {
        InitializeComponent();
        Shell.SetBackButtonBehavior(this, new BackButtonBehavior
        {
            Command = new Command(async () => await NavigateBackOnePageAsync())
        });
        _activityService = activityService;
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
        }
    }

    private async void CategorySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not string category || !int.TryParse(ActivityId, out var activityId))
        {
            return;
        }

        ((CollectionView)sender!).SelectedItem = null;
        if (category == "Drills")
        {
            await Shell.Current.GoToAsync($"{StudentRoutes.Drills}?activityId={activityId}");
        }
    }

    private async Task NavigateBackOnePageAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}
