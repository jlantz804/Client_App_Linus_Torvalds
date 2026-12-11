using Client_App.Models;

namespace Client_App;

// Teacher chooses their own Activities or explicitly selects earlier unassigned Activities.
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
        Text = "Confirm activities and start lesson",
        BackgroundColor = Color.FromArgb("#216A50"), TextColor = Colors.White,
        IsEnabled = false
    };
    private readonly List<(LessonActivityOption Activity, CheckBox Checkbox)> _items = [];
    private bool _busy;

    public LessonActivityChecklistPage(LessonSessionService sessions, LessonPlan plan, Guid? existingSessionId = null)
    {
        _sessions = sessions;
        _plan = plan;
        _existingSessionId = existingSessionId;
        Title = "Select lesson activities";
        BackgroundColor = Color.FromArgb("#F4F7F5");

        var cancel = new Button
        {
            Text = "Cancel", BackgroundColor = Color.FromArgb("#E8F5ED"),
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
                    new Label { Text = "Prepare your lesson", FontSize = 27,
                        FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") },
                    new Label { Text = $"{plan.Title} · {plan.SchoolLevel}", FontSize = 15,
                        TextColor = Color.FromArgb("#46574E") },
                    new Label { Text = "Select activities for this lesson. Your activities and older shared activities without a recorded creator are available. Activities owned by other teachers remain hidden.",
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
            await LoadActivitiesAsync();
    }

    private async Task LoadActivitiesAsync()
    {
        _busy = true;
        _message.Text = "Loading your activities...";
        try
        {
            var options = await _sessions.GetTeacherActivityOptionsAsync(_plan.SchoolLevel);
            _choices.Children.Clear();
            _items.Clear();

            foreach (var activity in options)
            {
                // The activity already selected on the lesson plan is checked by default.
                var checkBox = new CheckBox
                {
                    IsChecked = string.Equals(activity.Name, _plan.Activity, StringComparison.OrdinalIgnoreCase),
                    Color = Color.FromArgb("#216A50")
                };
                checkBox.CheckedChanged += (_, _) => UpdateStartButton();
                var text = new VerticalStackLayout
                {
                    VerticalOptions = LayoutOptions.Center,
                    Spacing = 2,
                    Children =
                    {
                        new Label { Text = activity.Name, FontSize = 17, FontAttributes = FontAttributes.Bold,
                            TextColor = Color.FromArgb("#18352B") },
                        // Legacy entries are selectable without incorrectly assigning their ownership.
                        new Label { Text = "Shared / legacy (creator not recorded)", FontSize = 12,
                            TextColor = Color.FromArgb("#8A5C27"), IsVisible = activity.IsLegacy },
                        new Label { Text = activity.Description ?? "", FontSize = 13,
                            TextColor = Color.FromArgb("#46574E") }
                    }
                };
                _choices.Children.Add(new HorizontalStackLayout
                {
                    Spacing = 10,
                    Children = { checkBox, text }
                });
                _items.Add((activity, checkBox));
            }

            _message.Text = options.Count == 0
                ? "No activities found for this school level. Check your activity categories or create a new Activity while signed in."
                : options.Any(activity => activity.IsLegacy)
                    ? "Select at least one activity. Shared/legacy entries have no verified creator; selecting them includes them in this lesson without changing ownership."
                    : "Select at least one activity. Your choices will be visible to students in the same order.";
            UpdateStartButton();
        }
        catch (Exception ex)
        {
            _message.Text = $"Unable to load activities: {ex.Message}";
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
        if (_busy) return;
        var selected = _items.Where(x => x.Checkbox.IsChecked).Select(x => x.Activity.Id).ToArray();
        if (selected.Length == 0) return;

        _busy = true;
        _startButton.IsEnabled = false;
        _message.Text = "Saving your lesson checklist...";
        try
        {
            // Reuse a session left unconfigured by an earlier interrupted start.
            var sessionId = _existingSessionId ?? (await _sessions.StartLessonAsync(_plan.Id)).Id;
            await _sessions.ConfigureSessionActivitiesAsync(sessionId, selected);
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
