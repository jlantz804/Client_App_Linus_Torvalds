using Microsoft.Maui.ApplicationModel;

namespace APEStudentAI.App.Views;

// NEW: Student joins by classroom code and can view lesson instructions.
public sealed class JoinLessonPage : ContentPage
{
    private readonly Client_App.LessonSessionService _lessons;
    private readonly Entry _code = new() { Placeholder = "Six-character code", MaxLength = 6, CharacterSpacing = 2, TextTransform = TextTransform.Uppercase };
    private readonly Entry _name = new() { Placeholder = "Student nickname (not full name)", MaxLength = 40 };
    // Retain the last joined session on this device, even when Shell recreates this page.
    private const string _lastJoinedSessionIdKey = "ape.lastJoinedLessonSessionId";
    private Guid? _currentSessionId;
    private bool _isLoading;
    private readonly VerticalStackLayout _joinForm = new() { Spacing = 12 };
    private readonly Label _pageHeading = new() { Text = "Join your teacher's lesson", FontSize = 25, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") };
    private readonly Label _message = new() { FontSize = 13, TextColor = Color.FromArgb("#A64232") };
    private readonly Label _title = new() { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") };
    private readonly Label _details = new() { FontSize = 15, TextColor = Color.FromArgb("#46574E") };
    private readonly VerticalStackLayout _lessonStructure = new() { Spacing = 10 };
    private readonly VerticalStackLayout _mediaSection = new() { Spacing = 9 };
    private readonly Image _lessonImage = new() { HeightRequest = 170, Aspect = Aspect.AspectFit };
    private readonly Image _lessonGif = new() { HeightRequest = 170, Aspect = Aspect.AspectFit, IsAnimationPlaying = true };
    private readonly VerticalStackLayout _joinedContent = new() { Spacing = 10, IsVisible = false };
    // NEW: Lesson-specific teaching materials; never use the global catalog here.
    private readonly VerticalStackLayout _teacherContent = new() { Spacing = 12 };
    private readonly Button _joinButton = new() { Text = "Join Lesson", BackgroundColor = Color.FromArgb("#216A50"), TextColor = Colors.White };
    private readonly Button _refreshButton = new() { Text = "Refresh lesson", BackgroundColor = Color.FromArgb("#E8F5ED"), TextColor = Color.FromArgb("#216A50") };
    private readonly Button _differentLessonButton = new() { Text = "Join a different lesson", BackgroundColor = Colors.Transparent, TextColor = Color.FromArgb("#216A50") };

    public JoinLessonPage(Client_App.LessonSessionService lessons)
    {
        _lessons = lessons;
        Title = "Join Lesson";
        BackgroundColor = Color.FromArgb("#F4F7F5");
        _code.Keyboard = Keyboard.Text;
        _name.Keyboard = Keyboard.Text;
        _joinButton.Clicked += OnJoinClicked;
        _refreshButton.Clicked += OnRefreshClicked;
        _differentLessonButton.Clicked += OnDifferentLessonClicked;

        _joinForm.Children.Add(new Label { Text = "Ask your teacher for the classroom code. Use a nickname rather than a full name.", FontSize = 14 });
        _joinForm.Children.Add(_code);
        _joinForm.Children.Add(_name);
        _joinForm.Children.Add(_joinButton);

        _joinedContent.Children.Add(new Label { Text = "You've joined!", TextColor = Color.FromArgb("#216A50"), FontAttributes = FontAttributes.Bold });
        _joinedContent.Children.Add(_title);
        _joinedContent.Children.Add(_details);
        // Display the lesson plan's structure before any teacher-authored materials.
        _joinedContent.Children.Add(_lessonStructure);
        _joinedContent.Children.Add(_teacherContent);
        _mediaSection.Children.Add(CreateHeading("6. Lesson media"));
        _mediaSection.Children.Add(_lessonImage);
        _mediaSection.Children.Add(_lessonGif);
        _joinedContent.Children.Add(_mediaSection);
        _joinedContent.Children.Add(_refreshButton);
        _joinedContent.Children.Add(_differentLessonButton);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 22,
                Spacing = 14,
                Children =
                {
                    _pageHeading, _joinForm, _message, _joinedContent
                }
            }
        };
    }

    // Restore the saved joined lesson whenever students navigate back to this page.
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_isLoading)
        {
            return;
        }

        if (Guid.TryParse(Preferences.Get(_lastJoinedSessionIdKey, string.Empty), out var sessionId))
        {
            await RestoreJoinedLessonAsync(sessionId);
        }
        else
        {
            ShowJoinForm();
        }
    }

    private async void OnJoinClicked(object? sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        var code = _code.Text?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = _name.Text?.Trim() ?? string.Empty;
        if (code.Length != 6 || name.Length is < 1 or > 40)
        {
            _message.Text = "Enter your six-character classroom code and a nickname (1–40 characters).";
            return;
        }

        _isLoading = true;
        _joinButton.IsEnabled = false;
        _message.Text = "Joining lesson...";
        try
        {
            var receipt = await _lessons.JoinLessonAsync(code, name);
            // Save only the session identifier, never an auth token or classroom code.
            Preferences.Set(_lastJoinedSessionIdKey, receipt.SessionId.ToString("D"));
            await LoadJoinedLessonAsync(receipt.SessionId);
        }
        catch (Exception ex)
        {
            _message.Text = $"Unable to join or load the lesson: {ex.Message}";
        }
        finally
        {
            _isLoading = false;
            _joinButton.IsEnabled = true;
        }
    }

    private async Task RestoreJoinedLessonAsync(Guid sessionId)
    {
        _isLoading = true;
        _refreshButton.IsEnabled = false;
        _differentLessonButton.IsEnabled = false;
        _message.Text = "Opening your joined lesson...";
        try
        {
            // Supabase verifies enrollment before returning any lesson details.
            await LoadJoinedLessonAsync(sessionId);
        }
        catch (Exception ex)
        {
            // Keep the saved ID for retrying if the network is temporarily down.
            ShowJoinForm();
            _message.Text = $"Could not reopen your saved lesson: {ex.Message}. You can retry by reopening Lesson Plans or join another lesson.";
        }
        finally
        {
            _isLoading = false;
            _refreshButton.IsEnabled = true;
            _differentLessonButton.IsEnabled = true;
        }
    }

    private async Task LoadJoinedLessonAsync(Guid sessionId)
    {
        // This call checks lesson membership; never trust Preferences alone.
        var lesson = await _lessons.GetJoinedLessonAsync(sessionId);
        _currentSessionId = sessionId;
        _title.Text = lesson.LessonTitle;
        _details.Text = $"{lesson.SchoolLevel} · {lesson.Activity} · {lesson.DurationMinutes} minutes · {lesson.SessionStatus}";
        SetImage(_lessonImage, lesson.ImageUrl);
        SetImage(_lessonGif, lesson.GifUrl);

        _joinForm.IsVisible = false;
        _joinedContent.IsVisible = true;
        _pageHeading.Text = "Your joined lesson";
        _message.Text = string.Empty;
        _mediaSection.IsVisible = _lessonImage.IsVisible || _lessonGif.IsVisible;

        // Show the basic lesson even if an optional details RPC has not been deployed.
        Client_App.JoinedLessonStructureInfo? structure = null;
        try
        {
            structure = await _lessons.GetJoinedLessonStructureAsync(sessionId);
        }
        catch (Exception)
        {
            _message.Text = "Some lesson-plan fields are unavailable. Run the new lesson-structure SQL migration in Supabase.";
        }
        ShowLessonStructure(lesson, structure);

        try
        {
            // This RPC returns only the selected lesson's teacher-created resources.
            var content = await _lessons.GetJoinedTeacherContentAsync(sessionId);
            ShowTeacherContent(content, lesson);
        }
        catch (Exception)
        {
            _teacherContent.Children.Clear();
            _teacherContent.Children.Add(CreateDescription(
                "Teacher-created drills and equipment could not be loaded. Check the joined-teacher-content SQL migration."));
        }
    }

    private void ShowLessonStructure(Client_App.JoinedLessonDetails lesson, Client_App.JoinedLessonStructureInfo? structure)
    {
        _lessonStructure.Children.Clear();
        var overview = CreateCard();
        overview.Children.Add(CreateHeading("1. Lesson overview"));
        overview.Children.Add(CreateDescription($"School: {lesson.SchoolLevel}"));
        if (!string.IsNullOrWhiteSpace(structure?.GradeLevel))
        {
            overview.Children.Add(CreateDescription($"Grade: {structure.GradeLevel}"));
        }

        if (!string.IsNullOrWhiteSpace(structure?.Category))
        {
            overview.Children.Add(CreateDescription($"Category: {structure.Category}"));
        }

        if (!string.IsNullOrWhiteSpace(structure?.ScheduledDate))
        {
            overview.Children.Add(CreateDescription($"Scheduled date: {structure.ScheduledDate}"));
        }

        overview.Children.Add(CreateDescription($"Duration: {lesson.DurationMinutes} minutes"));
        overview.Children.Add(CreateDescription($"Lesson status: {lesson.SessionStatus}"));
        _lessonStructure.Children.Add(overview);

        var objectivesCard = CreateCard();
        objectivesCard.Children.Add(CreateHeading("2. Learning objectives"));
        objectivesCard.Children.Add(CreateDescription(lesson.Objectives));
        _lessonStructure.Children.Add(objectivesCard);
    }

    private async void OnRefreshClicked(object? sender, EventArgs e)
    {
        if (_isLoading || _currentSessionId is not Guid sessionId)
        {
            return;
        }

        await RestoreJoinedLessonAsync(sessionId);
    }

    private void OnDifferentLessonClicked(object? sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        // This switches screens; it does not remove the student from the roster.
        Preferences.Remove(_lastJoinedSessionIdKey);
        _currentSessionId = null;
        _code.Text = string.Empty;
        _teacherContent.Children.Clear();
        _lessonStructure.Children.Clear();
        ShowJoinForm();
        _message.Text = "Enter a new code to join a different lesson.";
    }

    private void ShowJoinForm()
    {
        _joinForm.IsVisible = true;
        _joinedContent.IsVisible = false;
        _pageHeading.Text = "Join your teacher's lesson";
    }

    // NEW: Display only the teacher-owned activity referenced by this lesson plan.
    private void ShowTeacherContent(Client_App.JoinedTeacherLessonContent content, Client_App.JoinedLessonDetails lesson)
    {
        _teacherContent.Children.Clear();
        _teacherContent.Children.Add(CreateHeading("3. Selected activity"));

        var activityCard = CreateCard();
        activityCard.Children.Add(CreateHeading(content.Activity?.Name ?? lesson.Activity));
        if (!string.IsNullOrWhiteSpace(content.Activity?.Description))
        {
            activityCard.Children.Add(CreateDescription(content.Activity.Description));
        }
        else
        {
            activityCard.Children.Add(CreateDescription("No additional teacher-created activity description is linked yet."));
        }

        _teacherContent.Children.Add(activityCard);

        _teacherContent.Children.Add(CreateHeading("4. Practice drills"));
        if (content.Drills.Count == 0)
        {
            _teacherContent.Children.Add(CreateDescription("No teacher-created drills are linked to this selected activity yet."));
        }

        foreach (var drill in content.Drills)
        {
            var card = CreateCard();
            card.Children.Add(CreateHeading(drill.Name));
            if (!string.IsNullOrWhiteSpace(drill.Description))
            {
                card.Children.Add(CreateDescription(drill.Description));
            }

            for (var i = 0; i < drill.Steps.Count; i++)
            {
                card.Children.Add(CreateDescription($"{i + 1}. {drill.Steps[i]}"));
            }

            AddRemoteImage(card, drill.ImageUrl);
            AddMediaLink(card, "Open drill video", drill.VideoUrl);
            _teacherContent.Children.Add(card);
        }

        _teacherContent.Children.Add(CreateHeading("5. Equipment adaptations"));
        if (content.Equipment.Count == 0)
        {
            _teacherContent.Children.Add(CreateDescription("No teacher-created equipment adaptations are linked to this activity yet."));
        }

        foreach (var equipment in content.Equipment)
        {
            var card = CreateCard();
            card.Children.Add(CreateHeading(equipment.Name));
            if (!string.IsNullOrWhiteSpace(equipment.Description))
            {
                card.Children.Add(CreateDescription(equipment.Description));
            }

            if (!string.IsNullOrWhiteSpace(equipment.Steps))
            {
                card.Children.Add(CreateDescription(equipment.Steps));
            }

            AddRemoteImage(card, equipment.ImageUrl);
            _teacherContent.Children.Add(card);
        }
    }

    private static VerticalStackLayout CreateCard() => new()
    {
        BackgroundColor = Colors.White,
        Padding = new Thickness(14),
        Spacing = 7
    };

    private static Label CreateHeading(string text) => new()
    {
        Text = text,
        FontSize = 18,
        FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb("#18352B")
    };

    private static Label CreateDescription(string? text) => new()
    {
        Text = text ?? string.Empty,
        FontSize = 15,
        TextColor = Color.FromArgb("#46574E")
    };

    private static void AddRemoteImage(VerticalStackLayout card, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        card.Children.Add(new Image
        {
            Source = ImageSource.FromUri(uri),
            HeightRequest = 150,
            Aspect = Aspect.AspectFit,
            IsAnimationPlaying = true
        });
    }

    private void AddMediaLink(VerticalStackLayout card, string label, string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        var button = new Button
        {
            Text = label,
            BackgroundColor = Color.FromArgb("#E8F5ED"),
            TextColor = Color.FromArgb("#216A50")
        };
        button.Clicked += async (_, _) =>
        {
            try
            {
                await Launcher.Default.OpenAsync(uri);
            }
            catch (Exception)
            {
                _message.Text = "Could not open the media link.";
            }
        };
        card.Children.Add(button);
    }

    private static void SetImage(Image image, string? url)
    {
        bool valid = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
        image.IsVisible = valid;
        image.Source = valid ? ImageSource.FromUri(uri!) : null;
    }
}
