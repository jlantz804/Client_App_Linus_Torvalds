using System.Collections.ObjectModel;
using System.Net.Sockets;
using Client_App.Models;

namespace Client_App;

/*
Author: Rishikesh Dhanasekaran
Display school-specific activities in the same layout as Lesson Plans.
The existing BusinessLogic/Database layer handles the Supabase calls.
*/
[QueryProperty(nameof(SchoolLevel), "schoolLevel")]
public partial class ActivitiesPage : ContentPage
{
    private readonly BusinessLogic _activities;
    private readonly List<ActivityCategory> _categories = [];
    private readonly List<ActivityItem> _allActivities = [];

    private ActivityCategory? _selectedCategory;
    private string _schoolCode = string.Empty;
    private bool _loaded;
    private bool _busy;
    private bool _elementaryPickerLoading;

    public ObservableCollection<ActivityItem> VisibleActivities { get; } = [];
    public ObservableCollection<ActivityItemSubcategory> Subcategories
    => _activities.NewSubcategories;

    public string SchoolLevel
    {
        get => _schoolCode;
        set
        {
            _schoolCode = value;
            _loaded = false;
            SchoolLabel.Text = value switch
            {
                "elementary" => "Elementary School (PreK - 5)",
                "middle" => "Middle School (6 - 8)",
                "high" => "High School (9 - 12)",
                _ => value
            };
            ActivityCountLabel.Text = $"{SchoolLabel.Text} · Loading activities…";
        }
    }

    public ActivitiesPage(BusinessLogic activities)
    {
        _activities = activities;
        InitializeComponent();
        BindingContext = this;
        EnsureOneSubcat();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_loaded)
        {
            await LoadCategoriesAsync();
        }
    }

    // Load the school-specific categories using the existing database layer.
    private async Task LoadCategoriesAsync()
    {
        if (_busy)
        {
            return;
        }

        SetBusy(true, "Loading categories...");
        try
        {
            _categories.Clear();
            _categories.AddRange(await _activities.GetActivityCategoriesAsync(_schoolCode));

            if (_schoolCode == "elementary")
            {
                ShowCategorySelection();
            }
            else
            {
                _selectedCategory = _categories.FirstOrDefault(c => c.Name == "Sports & Activities");
                if (_selectedCategory is null)
                {
                    ShowCategorySelection();
                    CategoryPanel.IsVisible = false;
                    ActivityCountLabel.Text = "Category not found";
                    StatusLabel.Text = "Sports & Activities was not found for this school level.";
                    return;
                }

                ShowActivitySection();
                await ReadActivitiesAsync();
            }

            _loaded = true;
        }
        catch (Exception ex)
        {
            _loaded = false;
            StatusLabel.Text = "Could not load activities.";
            await DisplayAlertAsync("Supabase error", ex.Message, "OK");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ShowCategorySelection()
    {
        _selectedCategory = null;
        _allActivities.Clear();
        VisibleActivities.Clear();
        CategoryPanel.IsVisible = true;
        ActivityPanel.IsVisible = false;
        NewActivityButton.IsVisible = false;
        SearchPanel.IsVisible = false;
        EditorOverlay.IsVisible = false;
        SearchEntry.Text = string.Empty;
        ActivityCountLabel.Text = $"{SchoolLabel.Text} · Choose a category";
        StatusLabel.Text = "";
    }

    private void ShowActivitySection()
    {
        if (_selectedCategory is null)
        {
            return;
        }

        CategoryPanel.IsVisible = false;
        ActivityPanel.IsVisible = true;
        NewActivityButton.IsVisible = true;
        SearchPanel.IsVisible = true;
        BackToCategoriesButton.IsVisible = _schoolCode == "elementary";
        CategoryTitle.Text = _selectedCategory.Name;
        SearchEntry.Text = string.Empty;
    }

    private async Task OpenCategoryAsync(string categoryName)
    {
        if (_busy)
        {
            return;
        }

        _selectedCategory = _categories.FirstOrDefault(c => c.Name == categoryName);
        if (_selectedCategory is null)
        {
            await DisplayAlertAsync("Category not found",
                $"{categoryName} was not found in Supabase.", "OK");
            return;
        }

        ShowActivitySection();
        await RefreshActivitiesAsync();
    }

    private async void OnObjectControlClicked(object? sender, EventArgs e)
    {
        await OpenCategoryAsync("Object Control Skills");
    }

    private async void OnLocomotorClicked(object? sender, EventArgs e)
    {
        await OpenCategoryAsync("Locomotor Movements");
    }

    private void OnBackToCategoriesClicked(object? sender, EventArgs e)
    {
        if (!_busy)
        {
            ShowCategorySelection();
        }
    }

    // Read activities and refresh the cards. Search is local to this category.
    private async Task ReadActivitiesAsync()
    {
        if (_selectedCategory is null)
        {
            return;
        }

        var activities = await _activities.GetActivitiesByCategoryAsync(_selectedCategory.Id);
        _allActivities.Clear();
        _allActivities.AddRange(activities);
        ApplySearchFilter();
        StatusLabel.Text = "";
    }

    private void ApplySearchFilter()
    {
        string searchText = SearchEntry.Text?.Trim() ?? string.Empty;
        VisibleActivities.Clear();
        foreach (var activity in _allActivities.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (searchText.Length == 0
                || activity.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase)
                || (activity.Description?.Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false))
            {
                VisibleActivities.Add(activity);
            }
        }

        ActivityCountLabel.Text = searchText.Length == 0
            ? $"{_allActivities.Count} activities · {SchoolLabel.Text}"
            : $"{VisibleActivities.Count} of {_allActivities.Count} activities · {SchoolLabel.Text}";
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_selectedCategory is not null)
        {
            ApplySearchFilter();
        }
    }

    private async Task RefreshActivitiesAsync()
    {
        if (_busy || _selectedCategory is null)
        {
            return;
        }

        SetBusy(true, "Loading activities...");
        try
        {
            await ReadActivitiesAsync();
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Could not refresh activities.";
            await DisplayAlertAsync("Supabase error", ex.Message, "OK");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnRefreshClicked(object? sender, EventArgs e)
    {
        await RefreshActivitiesAsync();
    }

    // Show a matching popup editor, similar to the New Lesson Plan editor.
    private void OnAddClicked(object? sender, EventArgs e)
    {
        if (_busy || _selectedCategory is null)
        {
            return;
        }

        _activities.NewSubcategories.Clear();
        EnsureOneSubcat();
        ActivityNameEntry.Text = string.Empty;
        EditorCategoryLabel.Text = $"{SchoolLabel.Text} · {_selectedCategory.Name}";
        ValidationLabel.IsVisible = false;

        // Default to the level the teacher is viewing, but allow additional levels.
        // Elementary categories must be resolved separately when another level is selected.
        ElementaryCategoryPicker.ItemsSource = _schoolCode == "elementary"
            ? _categories.Select(c => c.Name).ToList()
            : new List<string>();
        if (_schoolCode == "elementary")
        {
            ElementaryCategoryPicker.SelectedItem = _selectedCategory.Name;
        }
        ElementaryLevelCheckBox.IsChecked = _schoolCode == "elementary";
        MiddleLevelCheckBox.IsChecked = _schoolCode == "middle";
        HighLevelCheckBox.IsChecked = _schoolCode == "high";
        ElementaryCategoryPanel.IsVisible = ElementaryLevelCheckBox.IsChecked;
        EditorOverlay.IsVisible = true;
    }



    // Rishi: Show category options when Elementary is checked.
    private async void OnElementaryLevelChanged(
        object? sender,
        CheckedChangedEventArgs e)
    {
        ElementaryCategoryPanel.IsVisible = e.Value;

        // When adding Elementary from Middle/High, fetch the Elementary categories.
        if (!e.Value || !EditorOverlay.IsVisible ||
            ElementaryCategoryPicker.ItemsSource is { Count: > 0 } || _elementaryPickerLoading)
        {
            return;
        }

        _elementaryPickerLoading = true;
        SaveActivityButton.IsEnabled = false;
        try
        {
            var categories = await _activities.GetActivityCategoriesAsync("elementary");
            ElementaryCategoryPicker.ItemsSource = categories.Select(c => c.Name).ToList();
            if (categories.Count == 0)
            {
                ShowValidation("No Elementary categories were found in Supabase.");
            }
        }
        catch (Exception ex)
        {
            ShowValidation($"Could not load Elementary categories: {ex.Message}");
        }
        finally
        {
            _elementaryPickerLoading = false;
            SaveActivityButton.IsEnabled = !_busy;
        }
    }


    private void OnCancelEditorClicked(object? sender, EventArgs e)
    {
        if (!_busy)
        {
            EditorOverlay.IsVisible = false;
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (_busy || _selectedCategory is null || _elementaryPickerLoading)
        {
            return;
        }

        string name = ActivityNameEntry.Text?.Trim() ?? string.Empty;
        if (name.Length == 0 || name.Length > 100)
        {
            ShowValidation("Enter an activity name between 1 and 100 characters.");
            return;
        }

        // Save to the school levels selected in the popup, not just the current page.
        var selectedLevels = new List<string>();
        if (ElementaryLevelCheckBox.IsChecked) selectedLevels.Add("elementary");
        if (MiddleLevelCheckBox.IsChecked) selectedLevels.Add("middle");
        if (HighLevelCheckBox.IsChecked) selectedLevels.Add("high");
        if (selectedLevels.Count == 0)
        {
            ShowValidation("Select at least one school level.");
            return;
        }

        string? elementaryCategory = ElementaryLevelCheckBox.IsChecked
            ? ElementaryCategoryPicker.SelectedItem as string
            : null;
        if (ElementaryLevelCheckBox.IsChecked && string.IsNullOrWhiteSpace(elementaryCategory))
        {
            ShowValidation("Choose an Elementary activity category.");
            return;
        }

        // Convert Subcategories to List<string>
        // Clean subcategories: trim, drop blanks/symbol-only entries, remove duplicates
        var subcategories = _activities.NewSubcategories
            .Select(s => s.Name?.Trim())
            .OfType<string>()
            .Where(n => !string.IsNullOrWhiteSpace(n) && n.Any(char.IsLetterOrDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        SetBusy(true, "Saving activity...");
        try
        {
            // Existing business logic resolves the correct category for EACH selected level.
            ActivityBatchResult result = await _activities.AddActivityToLevelsAsync(
                name, selectedLevels, elementaryCategory);
            if (result.Added.Count == 0)
            {
                ShowValidation(result.Summary);
                return;
            }

            // NEW: add Subcategories for activity
            // Each selected school level has its own activity record and ID.
            var subcategoryErrors = new List<string>();
            if (subcategories.Count > 0)
            {
                foreach (string addedLevel in result.Added)
                {
                    string level = addedLevel switch
                    {
                        "Elementary" => "elementary",
                        "Middle School" => "middle",
                        "High School" => "high",
                        _ => string.Empty
                    };
                    if (level.Length == 0)
                    {
                        continue;
                    }

                    try
                    {
                        string categoryName = level == "elementary"
                            ? elementaryCategory!
                            : "Sports & Activities";
                        var categories = await _activities.GetActivityCategoriesAsync(level);
                        var category = categories.FirstOrDefault(c =>
                            string.Equals(c.Name, categoryName, StringComparison.OrdinalIgnoreCase));
                        if (category is null)
                        {
                            subcategoryErrors.Add($"{addedLevel}: category not found");
                            continue;
                        }

                        var activities = await _activities.GetActivitiesByCategoryAsync(category.Id);
                        var newActivity = activities.FirstOrDefault(a =>
                            string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
                        if (newActivity is null)
                        {
                            subcategoryErrors.Add($"{addedLevel}: new activity not found");
                            continue;
                        }

                        ActivityError subcatResult = await _activities.AddSubcat(
                            newActivity.Id, name, subcategories);
                        if (subcatResult != ActivityError.NoError)
                        {
                            subcategoryErrors.Add($"{addedLevel}: {subcatResult.ToUserMessage()}");
                        }
                    }
                    catch (Exception ex)
                    {
                        subcategoryErrors.Add($"{addedLevel}: {ex.Message}");
                    }
                }
            }

            EditorOverlay.IsVisible = false;
            await ReadActivitiesAsync();

            // A cross-level save can succeed in some levels and fail in others.
            string summary = result.Summary;
            if (subcategoryErrors.Count > 0)
            {
                summary += "\nSubcategory errors: " + string.Join("; ", subcategoryErrors);
            }
            await DisplayAlertAsync(
                result.Failed.Count > 0 || subcategoryErrors.Count > 0
                    ? "Activity saved with warnings"
                    : "Activity saved",
                summary, "OK");
        }
        catch (Exception ex)
        {
            ShowValidation(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ShowValidation(string message)
    {
        ValidationLabel.Text = message;
        ValidationLabel.IsVisible = true;
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (_busy || (sender as Button)?.CommandParameter is not ActivityItem activity)
        {
            return;
        }

        bool confirmed = await DisplayAlertAsync("Delete activity",
            $"Delete '{activity.Name}' from this school level?", "Delete", "Cancel");
        if (!confirmed)
        {
            return;
        }

        SetBusy(true, "Deleting activity...");
        try
        {
            ActivityError result = await _activities.RemoveActivityAsync(activity.Id);
            if (result == ActivityError.NoError)
            {
                await ReadActivitiesAsync();
            }
            else
            {
                await DisplayAlertAsync("Unable to delete activity", result.ToUserMessage(), "OK");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to delete activity", ex.Message, "OK");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        BusySpinner.IsVisible = busy;
        BusySpinner.IsRunning = busy;
        NewActivityButton.IsEnabled = !busy;
        RefreshButton.IsEnabled = !busy;
        ObjectControlButton.IsEnabled = !busy;
        LocomotorButton.IsEnabled = !busy;
        SaveActivityButton.IsEnabled = !busy;

        if (status is not null)
        {
            StatusLabel.Text = status;
        }
    }

    // NEW: to add as many or none subcatergories
    private void OnAddSubcat(object? sender, EventArgs e)
    {
        _activities.NewSubcategories.Add(new ActivityItemSubcategory());
    }

    private void OnRemoveSubcat(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: ActivityItemSubcategory subcategory })
        {
            _activities.NewSubcategories.Remove(subcategory);
        }
        //EnsureOneSubcat();
    }

    private void EnsureOneSubcat()
    {
        if (!_activities.NewSubcategories.Any())
        {
            _activities.NewSubcategories.Add(new ActivityItemSubcategory());
        }
    }
}
