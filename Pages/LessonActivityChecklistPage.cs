using Client_App.Models;

namespace Client_App;

// Teacher selects drills under the activity already chosen in the lesson plan.
// This page is shown before the six-character join code is shared.
public sealed class LessonActivityChecklistPage : ContentPage
{
    private readonly LessonSessionService _sessions;
    private readonly LessonPlan _plan;
    private readonly Guid? _existingSessionId;
    private readonly VerticalStackLayout _choices = new() { Spacing = 10 };
    private readonly Label _message = new() { TextColor = Color.FromArgb("#A64232"), FontSize = 14 };
    private readonly Button _startButton = new()
    {
        Text = "Confirm drills and start lesson",
        BackgroundColor = Color.FromArgb("#216A50"),
        TextColor = Colors.White,
        IsEnabled = false
    };
    private readonly List<(LessonDrillOption Drill, CheckBox Checkbox)> _items = [];
    private bool _busy;

    public LessonActivityChecklistPage(LessonSessionService sessions, LessonPlan plan, Guid? existingSessionId = null)
    {
        _sessions = sessions;
        _plan = plan;
        _existingSessionId = existingSessionId;
        Title = "Select lesson drills";
        BackgroundColor = Color.FromArgb("#F4F7F5");

        var cancel = new Button
        {
            Text = "Cancel",
            BackgroundColor = Color.FromArgb("#E8F5ED"),
            TextColor = Color.FromArgb("#216A50")
        };
        cancel.Clicked += async (_, _) => await Navigation.PopModalAsync();
        _startButton.Clicked += OnStartClicked;

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 22,
                Spacing = 13,
                Children =
                {
                    new Label { Text = "Choose lesson drills", FontSize = 27,
                        FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") },
                    new Label { Text = $"{plan.Title} · {plan.SchoolLevel} · {plan.Activity}", FontSize = 15,
                        TextColor = Color.FromArgb("#46574E") },
                    new Label { Text = $"Only drills linked to {plan.Activity} are shown below. Select the drills students will practice during this lesson.",
                        FontSize = 14, TextColor = Color.FromArgb("#46574E") },
                    _choices, _message, _startButton, cancel
                }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_busy && _items.Count == 0)
            await LoadDrillsAsync();
    }

    private async Task LoadDrillsAsync()
    {
        _busy = true;
        _message.Text = $"Loading drills for {_plan.Activity}...";
        try
        {
            // The RPC finds the activity by the plan's school level and activity name.
            var options = await _sessions.GetLessonDrillOptionsAsync(_plan.Id);
            _choices.Children.Clear();
            _items.Clear();

            string? currentSubcategory = null;
            foreach (var drill in options)
            {
                string subcategory = string.IsNullOrWhiteSpace(drill.SubcategoryName)
                    ? "General drills"
                    : drill.SubcategoryName.Trim();

                // Present subcategories as section labels, not as extra activities.
                if (!string.Equals(subcategory, currentSubcategory, StringComparison.Ordinal))
                {
                    currentSubcategory = subcategory;
                    _choices.Children.Add(new Label
                    {
                        Text = subcategory,
                        FontSize = 18,
                        FontAttributes = FontAttributes.Bold,
                        TextColor = Color.FromArgb("#216A50"),
                        Margin = new Thickness(0, 10, 0, 0)
                    });
                }

                var checkBox = new CheckBox { Color = Color.FromArgb("#216A50") };
                checkBox.CheckedChanged += (_, _) => UpdateStartButton();
                var text = new VerticalStackLayout
                {
                    VerticalOptions = LayoutOptions.Center,
                    Spacing = 2,
                    Children =
                    {
                        new Label { Text = drill.Name, FontSize = 17,
                            FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") },
                        new Label { Text = drill.Description ?? "", FontSize = 13,
                            TextColor = Color.FromArgb("#46574E") }
                    }
                };
                _choices.Children.Add(new HorizontalStackLayout
                {
                    Spacing = 10,
                    Children = { checkBox, text }
                });
                _items.Add((drill, checkBox));
            }

            _message.Text = options.Count == 0
                ? $"No drills are linked to {_plan.Activity} at {_plan.SchoolLevel}. Create drills under that activity in the Teacher Drills screen first."
                : $"Select at least one of the {options.Count} available {_plan.Activity} drills. Only selected drills will appear in the joined lesson.";
            UpdateStartButton();
        }
        catch (Exception ex)
        {
            _message.Text = $"Unable to load drills: {ex.Message}";
        }
        finally
        {
            _busy = false;
            UpdateStartButton();
        }
    }

    private void UpdateStartButton()
    {
        _startButton.IsEnabled = !_busy && _items.Any(x => x.Checkbox.IsChecked);
    }

    private async void OnStartClicked(object? sender, EventArgs e)
    {
        if (_busy)
            return;
        var selected = _items.Where(x => x.Checkbox.IsChecked).Select(x => x.Drill.Id).ToArray();
        if (selected.Length == 0)
            return;

        _busy = true;
        _startButton.IsEnabled = false;
        _message.Text = "Saving the selected lesson drills...";
        try
        {
            // Reuse a session left unconfigured by an earlier interrupted start.
            var sessionId = _existingSessionId ?? (await _sessions.StartLessonAsync(_plan.Id)).Id;
            await _sessions.ConfigureSessionDrillsAsync(sessionId, selected);
            await Navigation.PopModalAsync();
            await Shell.Current.GoToAsync($"{nameof(LessonRosterPage)}?sessionId={sessionId:D}");
        }
        catch (Exception ex)
        {
            _message.Text = $"Unable to start lesson: {ex.Message}";
        }
        finally
        {
            _busy = false;
            UpdateStartButton();
        }
    }
}
