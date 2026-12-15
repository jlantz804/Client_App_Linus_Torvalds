using Client_App.Models;

namespace Client_App;

[QueryProperty(nameof(SchoolLevel), "schoolLevel")]
public partial class DrillsPage : ContentPage
{
    private readonly SupabaseService _supabase;
    private Drill? _editing;
    private HashSet<long> _activityIds = [];
    private string _schoolCode = string.Empty;

    public string SchoolLevel
    {
        get => _schoolCode;
        set => _schoolCode = value ?? string.Empty;
    }

    public DrillsPage(SupabaseService supabase)
    {
        _supabase = supabase;
        InitializeComponent();
        SchoolPicker.ItemsSource = _schoolOptions;
        BindingContext = MauiProgram.BusinessLogic;
        EnsureOneStep();
        UpdateCount();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _supabase.InitializeAsync();
        await MauiProgram.BusinessLogic.InitializeDrillsAsync();
        var categories = await MauiProgram.BusinessLogic.GetActivityCategoriesAsync(_schoolCode);
        _activityIds = [];
        foreach (var category in categories)
        {
            var activities = await MauiProgram.BusinessLogic.GetActivitiesByCategoryAsync(category.Id);
            foreach (var activity in activities)
            {
                _activityIds.Add(activity.Id);
            }
        }
        var displaySchoolLevel = _schoolCode switch
        {
            "elementary" => "Elementary School",
            "middle" => "Middle School",
            "high" => "High School",
            _ => _schoolCode
        };
        foreach (var drill in MauiProgram.BusinessLogic.Drills)
        {
            drill.SchoolLevel = drill.ActivityId is long activityId
                && _activityIds.Contains(activityId)
                    ? displaySchoolLevel
                    : string.Empty;
        }
        await LoadCreatorNamesAsync();
        RefreshDrills(SearchEntry.Text);
        UpdateCount();
    }

    private async Task LoadCreatorNamesAsync()
    {
        try
        {
            var profiles = (await _supabase.Client.From<UserProfile>().Get()).Models;
            var namesByUserId = profiles
                .Where(profile => !string.IsNullOrWhiteSpace(profile.Uid))
                .GroupBy(profile => profile.Uid.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(profile => profile.Name?.Trim())
                        .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)) ?? string.Empty,
                    StringComparer.OrdinalIgnoreCase);

            foreach (var drill in MauiProgram.BusinessLogic.Drills)
            {
                var createdBy = drill.CreatedBy?.Trim();
                drill.CreatorName = !string.IsNullOrWhiteSpace(createdBy)
                    && namesByUserId.TryGetValue(createdBy, out var creatorName)
                    && !string.IsNullOrWhiteSpace(creatorName)
                    ? creatorName
                    : "Unknown teacher";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Unable to load drill creator profiles: {ex}");
            foreach (var drill in MauiProgram.BusinessLogic.Drills)
            {
                // Keep any creator name already resolved instead of overwriting it on a
                // transient profile lookup failure.
                if (string.IsNullOrWhiteSpace(drill.CreatorName))
                {
                    drill.CreatorName = "Unknown teacher";
                }
            }
        }

        // Rebind after updating the display-only property so the labels pick up the names.
        RefreshDrills(SearchEntry.Text);
    }

    // ---------- Header / list ----------

    private void UpdateCount()
    {
        var count = MauiProgram.BusinessLogic.Drills.Count(drill =>
            drill.ActivityId is long activityId
            && _activityIds.Contains(activityId));
        PlanCountLabel.Text = $"{count} drills available";
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        RefreshDrills(e.NewTextValue);
    }

    private void RefreshDrills(string? searchText)
    {
        var q = searchText?.Trim();
        var displaySchoolLevel = _schoolCode switch
        {
            "elementary" => "Elementary School",
            "middle" => "Middle School",
            "high" => "High School",
            _ => _schoolCode
        };

        var schoolDrills = MauiProgram.BusinessLogic.Drills
            .Where(drill => drill.ActivityId is long activityId
                && _activityIds.Contains(activityId))
            .ToList();
        foreach (var drill in schoolDrills)
        {
            drill.SchoolLevel = displaySchoolLevel;
        }

        DrillsCollection.ItemsSource = schoolDrills
            .Where(d =>
                string.IsNullOrEmpty(q) ||
                d.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.ActivityName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.Description.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                d.Steps.Any(s => s.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    // ---------- Open / close editor ----------

    private void OnAddClicked(object? sender, EventArgs e)
    {
        _editing = null;
        EditorHeading.Text = "New drill";
        ClearForm();
        SchoolPicker.SelectedItem = _schoolOptions.FirstOrDefault(s => s.Code == _schoolCode);
        EditorOverlay.IsVisible = true;
    }

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not Drill drill)
        {
            return;
        }

        _editing = drill;
        EditorHeading.Text = "Edit drill";
        NameEntry.Text = drill.Name;
        DescriptionEditor.Text = drill.Description;
        ImageEntry.Text = drill.ImageUrl;
        VideoEntry.Text = drill.VideoUrl;
        LockedSwitch.IsToggled = drill.Locked;

        MauiProgram.BusinessLogic.Steps.Clear();
        foreach (var s in drill.Steps)
        {
            MauiProgram.BusinessLogic.Steps.Add(new StepItem { Text = s });
        }
        EnsureOneStep();

        ValidationLabel.IsVisible = false;
        EditorOverlay.IsVisible = true;

        // Preselect school -> activity -> subcategory in order. Events are suppressed
        // so the handlers don't race with the awaits below.
        _suppressPickerEvents = true;
        try
        {
            SchoolPicker.SelectedItem = _schoolOptions.FirstOrDefault(s => s.Code == _schoolCode);
            var activities = await LoadActivitiesForSchoolAsync(_schoolCode);

            var activity = activities.FirstOrDefault(a => a.Id == drill.ActivityId);
            ActivityPicker.SelectedItem = activity;

            var subcats = LoadSubcategoriesFor(activity);
            SubcategoryPicker.SelectedItem = subcats.FirstOrDefault(s => s.Id == drill.SubcategoryId);
        }
        catch (Exception ex)
        {
            ShowValidation(ex.Message);
        }
        finally
        {
            _suppressPickerEvents = false;
        }
    }

    private void OnCancelEditorClicked(object? sender, EventArgs e)
    {
        EditorOverlay.IsVisible = false;
    }

    // ---------- Cascading pickers ----------

    // fields, next to _editing etc.
    private record SchoolOption(string Code, string Name);

    private static readonly List<SchoolOption> _schoolOptions =
    [
        new("elementary", "Elementary School (PreK - 5)"),
        new("middle", "Middle School (6 - 8)"),
        new("high", "High School (9 - 12)")
    ];

    private bool _suppressPickerEvents;   // true while we set pickers from code

    private async void OnSchoolChanged(object? sender, EventArgs e)
    {
        if (_suppressPickerEvents)
        {
            return;
        }

        // Clearing ActivityPicker also resets SubcategoryPicker via OnActivityChanged
        ActivityPicker.ItemsSource = null;
        ActivityPicker.IsEnabled = false;

        if (SchoolPicker.SelectedItem is not SchoolOption school)
        {
            return;
        }

        try
        {
            await LoadActivitiesForSchoolAsync(school.Code);
        }
        catch (Exception ex)
        {
            ShowValidation(ex.Message);
        }
    }

    private async Task<List<ActivityItem>> LoadActivitiesForSchoolAsync(string schoolCode)
    {
        var activities = await MauiProgram.BusinessLogic.GetActivitiesBySchoolAsync(schoolCode);

        // Ignore stale results if the user picked another school while this was loading
        if (SchoolPicker.SelectedItem is not SchoolOption current || current.Code != schoolCode)
        {
            return [];
        }

        ActivityPicker.ItemsSource = activities;
        ActivityPicker.IsEnabled = activities.Count > 0;
        return activities;
    }

    private void OnActivityChanged(object? sender, EventArgs e)
    {
        if (_suppressPickerEvents)
        {
            return;
        }

        LoadSubcategoriesFor(ActivityPicker.SelectedItem as ActivityItem);
    }

    private List<ActivityItemSubcategory> LoadSubcategoriesFor(ActivityItem? activity)
    {
        SubcategoryPicker.ItemsSource = null;
        SubcategoryPicker.IsEnabled = false;

        if (activity is null)
        {
            return [];
        }

        var subcats = MauiProgram.BusinessLogic.GetSubcategoriesForActivity(activity.Id);
        if (subcats.Count > 0)   // none -> picker stays disabled, SelectedItem is null
        {
            SubcategoryPicker.ItemsSource = subcats;
            SubcategoryPicker.IsEnabled = true;
        }
        return subcats;
    }

    private void OnClearSubcategory(object? sender, EventArgs e)
    {
        SubcategoryPicker.SelectedIndex = -1;
    }

    // ---------- Open / Close Media Info -------

    private void OnMediaInfoClicked(object? sender, EventArgs e) => MediaInfoOverlay.IsVisible = true;
    private void OnCloseMediaInfoClicked(object? sender, EventArgs e) => MediaInfoOverlay.IsVisible = false;

    // ---------- Save / delete ----------

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (ActivityPicker.SelectedItem is not ActivityItem activity)
        {
            ShowValidation("Please choose an activity.");
            return;
        }
        
        var subcategory = SubcategoryPicker.SelectedItem as ActivityItemSubcategory;

        var steps = MauiProgram.BusinessLogic.Steps
                .Select(s => s.Text)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .ToList();
        var currentUser = _supabase.CurrentUserId;
        var isAdmin = await _supabase.IsCurrentUserAdminAsync();
        if (string.IsNullOrWhiteSpace(currentUser))
        {
            await DisplayAlertAsync("Sign in required", "Sign in before saving drills.", "OK");
            return;
        }

        DrillError result = _editing is null
            ? await MauiProgram.BusinessLogic.AddDrill(
                activity, subcategory, NameEntry.Text, DescriptionEditor.Text,
                ImageEntry.Text, VideoEntry.Text, steps,
                LockedSwitch.IsToggled, currentUser)
            : await MauiProgram.BusinessLogic.EditDrill(
                _editing, activity, subcategory, NameEntry.Text, DescriptionEditor.Text,
                ImageEntry.Text, VideoEntry.Text, steps,
                LockedSwitch.IsToggled, currentUser, isAdmin);

        if (result != DrillError.NoError)
        {
            string message = result switch
            {
                DrillError.InvalidImageLink or DrillError.InvalidVideoLink =>
                    "That's a folder link. Open the file, then share it and copy its link. See ⓘ for more info",
                _ => result.ToString()
            };

            await DisplayAlertAsync("Oops something went wrong", message, "OK");
            return;
        }

        _editing = null;
        EditorOverlay.IsVisible = false;
        ClearForm();
        await LoadCreatorNamesAsync();
        UpdateCount();
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not Drill drill)
        {
            return;
        }

        var confirm = await DisplayAlertAsync("Delete Drill", $"Delete ‘{drill.Name}’?", "Delete", "Cancel");
        if (!confirm)
        {
            return;
        }
        var currentUser = _supabase.CurrentUserId;
        if (string.IsNullOrWhiteSpace(currentUser))
        {
            await DisplayAlertAsync("Sign in required", "Sign in before deleting drills.", "OK");
            return;
        }
        var isAdmin = await _supabase.IsCurrentUserAdminAsync();

        DrillError result = await MauiProgram.BusinessLogic.DeleteDrill(drill, currentUser, isAdmin);
        if (result != DrillError.NoError)
        {
            await DisplayAlertAsync("Oops something went wrong", result.ToString(), "OK");
            return;
        }
        UpdateCount();
    }

    // ---------- Steps ----------

    private void OnAddStep(object? sender, EventArgs e)
    {
        MauiProgram.BusinessLogic.Steps.Add(new StepItem());
    }

    private void OnRemoveStep(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: StepItem step })
        {
            MauiProgram.BusinessLogic.Steps.Remove(step);
        }
        EnsureOneStep();
    }

    private void EnsureOneStep()
    {
        if (!MauiProgram.BusinessLogic.Steps.Any())
        {
            MauiProgram.BusinessLogic.Steps.Add(new StepItem());
        }
    }

    // ---------- Helpers ----------

    private void ClearForm()
    {
        SchoolPicker.SelectedIndex = -1;
        ActivityPicker.SelectedIndex = -1;
        SubcategoryPicker.SelectedIndex = -1;
        NameEntry.Text = string.Empty;
        DescriptionEditor.Text = string.Empty;
        ImageEntry.Text = string.Empty;
        VideoEntry.Text = string.Empty;
        MauiProgram.BusinessLogic.Steps.Clear();
        EnsureOneStep();
        LockedSwitch.IsToggled = false;
        ValidationLabel.IsVisible = false;
    }

    private void ShowValidation(string message)
    {
        ValidationLabel.Text = message;
        ValidationLabel.IsVisible = true;
    }
}
