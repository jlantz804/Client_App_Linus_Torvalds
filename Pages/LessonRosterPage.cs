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
    private bool _loading;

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

        var grid = new Grid
        {
            Padding = 20,
            RowSpacing = 12,
            RowDefinitions = new RowDefinitionCollection
            {
                new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star)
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
        grid.Add(new Label
        {
            Text = "Student roster",
            FontAttributes = FontAttributes.Bold,
            FontSize = 20,
            TextColor = Color.FromArgb("#18352B")
        }, 0, 1);
        grid.Add(participantsView, 0, 2);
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

