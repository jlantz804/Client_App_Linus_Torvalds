using System.Collections.ObjectModel;

namespace Client_App;

// NEW: Teacher-only participant roster. Supabase policies and RPCs enforce ownership.
[QueryProperty(nameof(SessionId), "sessionId")]
public sealed class LessonRosterPage : ContentPage
{
    private readonly LessonSessionService _sessions;
    private readonly Label _joinCode = new() { FontSize = 32, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#216A50") };
    private readonly Label _status = new() { FontSize = 14, TextColor = Color.FromArgb("#46574E") };
    private readonly Label _count = new() { FontSize = 14, TextColor = Color.FromArgb("#46574E") };
    private readonly Button _completeButton = new() { Text = "End lesson", BackgroundColor = Color.FromArgb("#FFF0ED"), TextColor = Color.FromArgb("#A64232") };
    private readonly ObservableCollection<LessonParticipantInfo> _participants = [];
    // NEW: Teacher controls the shared activity checklist and completion percentage.
    private readonly VerticalStackLayout _activityChecklist = new() { Spacing = 8 };
    private readonly Label _progressText = new() { FontSize = 15, TextColor = Color.FromArgb("#18352B") };
    private readonly ProgressBar _progressBar = new() { ProgressColor = Color.FromArgb("#216A50") };
    private bool _loading;
    private bool _updatingActivity;

    public string SessionId { get; set; } = string.Empty;

    public LessonRosterPage(LessonSessionService sessions)
    {
        _sessions = sessions;
        Title = "Lesson participants";
        BackgroundColor = Color.FromArgb("#F4F7F5");

        var refreshButton = new Button
        {
            Text = "Refresh participants",
            BackgroundColor = Color.FromArgb("#216A50"),
            TextColor = Colors.White
        };
        refreshButton.Clicked += async (_, _) => await LoadAsync();
        _completeButton.Clicked += async (_, _) => await CompleteAsync();

        var participantsView = new CollectionView
        {
            ItemsSource = _participants,
            EmptyView = new Label { Text = "No students have joined yet.", TextColor = Colors.Gray },
            ItemTemplate = new DataTemplate(() =>
            {
                var name = new Label { FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") };
                name.SetBinding(Label.TextProperty, nameof(LessonParticipantInfo.DisplayName));
                var time = new Label { FontSize = 12, TextColor = Colors.Gray };
                time.SetBinding(Label.TextProperty, new Binding(nameof(LessonParticipantInfo.JoinedAt), stringFormat: "Joined: {0:g}"));
                return new Border
                {
                    Padding = 12,
                    Margin = new Thickness(0, 0, 0, 8),
                    BackgroundColor = Colors.White,
                    Stroke = Color.FromArgb("#E1E9E4"),
                    Content = new VerticalStackLayout { Children = { name, time } }
                };
            })
        };

        var activityPanel = new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = "Lesson progress", FontSize = 20,
                    FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") },
                _progressText, _progressBar,
                new ScrollView { Content = _activityChecklist, MaximumHeightRequest = 210 }
            }
        };

        var grid = new Grid
        {
            Padding = 20,
            RowSpacing = 12,
            RowDefinitions = new RowDefinitionCollection
            {
                new(GridLength.Auto), new(GridLength.Auto),
                new(GridLength.Auto), new(GridLength.Star)
            }
        };
        grid.Add(new VerticalStackLayout
        {
            Spacing = 8,
            Children =
            {
                new Label { Text = "Classroom join code", FontSize = 16, TextColor = Color.FromArgb("#18352B") },
                _joinCode, _status, _count, refreshButton, _completeButton
            }
        }, 0, 0);
        grid.Add(activityPanel, 0, 1);
        grid.Add(new Label
        {
            Text = "Student roster",
            FontAttributes = FontAttributes.Bold,
            FontSize = 20,
            TextColor = Color.FromArgb("#18352B")
        }, 0, 2);
        grid.Add(participantsView, 0, 3);
        Content = grid;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_loading || !Guid.TryParse(SessionId, out var id))
        {
            return;
        }

        _loading = true;
        try
        {
            var session = await _sessions.GetSessionAsync(id);
            _joinCode.Text = session.JoinCode;
            _status.Text = $"Status: {session.Status}";
            _completeButton.IsEnabled = session.Status == "active";
            // Newly started lessons track selected drills, not the entire activity catalog.
            var selectedDrills = await _sessions.GetTeacherSessionDrillsAsync(id);
            if (selectedDrills.Drills.Count > 0)
            {
                RenderDrillProgress(id, selectedDrills, session.Status == "active");
            }
            else
            {
                // Keep progress for lessons started before the drill-selection update.
                var checklist = await _sessions.GetTeacherSessionActivitiesAsync(id);
                RenderActivityProgress(id, checklist, session.Status == "active");
            }
            var participants = await _sessions.GetRosterAsync(id);
            _participants.Clear();
            foreach (var participant in participants)
            {
                _participants.Add(participant);
            }

            _count.Text = $"{_participants.Count} student(s) joined";
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Roster unavailable", ex.Message, "OK");
        }
        finally { _loading = false; }
    }

    // Progress is teacher-controlled and stored for each drill selected for this lesson.
    private void RenderDrillProgress(Guid sessionId, LessonSessionDrillList outline, bool active)
    {
        _activityChecklist.Children.Clear();
        var total = outline.Drills.Count;
        var completed = outline.Drills.Count(item => item.Completed);
        var percent = total == 0 ? 0 : (int)Math.Round(100.0 * completed / total);
        _progressText.Text = $"{outline.Activity}: {completed} of {total} drills completed ({percent}%)";
        _progressBar.Progress = total == 0 ? 0 : (double)completed / total;

        string? previousGroup = null;
        foreach (var drill in outline.Drills)
        {
            string group = string.IsNullOrWhiteSpace(drill.SubcategoryName)
                ? "General drills" : drill.SubcategoryName.Trim();
            if (!string.Equals(previousGroup, group, StringComparison.Ordinal))
            {
                previousGroup = group;
                _activityChecklist.Children.Add(new Label
                {
                    Text = group,
                    FontSize = 15,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#216A50")
                });
            }

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection
                { new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 10
            };
            row.Add(new Label
            {
                Text = $"{(drill.Completed ? "✓" : "○")} {drill.Position}. {drill.Name}",
                FontSize = 15,
                VerticalTextAlignment = TextAlignment.Center,
                TextColor = Color.FromArgb("#18352B")
            }, 0, 0);
            var toggle = new Button
            {
                Text = drill.Completed ? "Undo" : "Mark done",
                IsEnabled = active,
                BackgroundColor = Color.FromArgb("#E8F5ED"),
                TextColor = Color.FromArgb("#216A50"),
                Padding = new Thickness(12, 6)
            };
            toggle.Clicked += async (_, _) => await SetDrillProgressAsync(sessionId, drill, toggle);
            row.Add(toggle, 1, 0);
            _activityChecklist.Children.Add(row);
        }
    }

    private async Task SetDrillProgressAsync(Guid sessionId, LessonSessionDrillInfo drill, Button button)
    {
        if (_updatingActivity)
        {
            return;
        }
        _updatingActivity = true;
        button.IsEnabled = false;
        try
        {
            await _sessions.SetDrillCompletedAsync(sessionId, drill.Id, !drill.Completed);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to update drill progress", ex.Message, "OK");
            button.IsEnabled = true;
        }
        finally
        {
            _updatingActivity = false;
        }
    }

    // NEW: Teacher marks activities completed for the entire classroom.
    private void RenderActivityProgress(Guid sessionId, LessonSessionActivityList checklist, bool active)
    {
        _activityChecklist.Children.Clear();
        var total = checklist.Activities.Count;
        var completed = checklist.Activities.Count(item => item.Completed);
        var percent = total == 0 ? 0 : (int)Math.Round(100.0 * completed / total);
        _progressText.Text = total == 0
            ? "No activities selected yet. Start the lesson from Lesson Plans."
            : $"{completed} of {total} activities completed ({percent}%)";
        _progressBar.Progress = total == 0 ? 0 : (double)completed / total;

        foreach (var item in checklist.Activities)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection
                { new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 10
            };
            row.Add(new Label
            {
                Text = $"{(item.Completed ? "✓" : "○")} {item.Position}. {item.Name}",
                FontSize = 15,
                VerticalTextAlignment = TextAlignment.Center,
                TextColor = Color.FromArgb("#18352B")
            }, 0, 0);
            var toggle = new Button
            {
                Text = item.Completed ? "Undo" : "Mark done",
                IsEnabled = active,
                BackgroundColor = Color.FromArgb("#E8F5ED"),
                TextColor = Color.FromArgb("#216A50"),
                Padding = new Thickness(12, 6)
            };
            toggle.Clicked += async (_, _) => await SetProgressAsync(sessionId, item, toggle);
            row.Add(toggle, 1, 0);
            _activityChecklist.Children.Add(row);
        }
    }

    private async Task SetProgressAsync(Guid sessionId, LessonSessionActivityInfo item, Button button)
    {
        if (_updatingActivity)
        {
            return;
        }
        _updatingActivity = true;
        button.IsEnabled = false;
        try
        {
            await _sessions.SetActivityCompletedAsync(sessionId, item.Id, !item.Completed);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to update lesson progress", ex.Message, "OK");
            button.IsEnabled = true;
        }
        finally
        {
            _updatingActivity = false;
        }
    }

    private async Task CompleteAsync()
    {
        if (!Guid.TryParse(SessionId, out var id))
        {
            return;
        }

        bool yes = await DisplayAlertAsync("End lesson", "Stop accepting new students?", "End lesson", "Cancel");
        if (!yes)
        {
            return;
        }

        try
        {
            await _sessions.CompleteLessonAsync(id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to end lesson", ex.Message, "OK");
        }
    }
}

