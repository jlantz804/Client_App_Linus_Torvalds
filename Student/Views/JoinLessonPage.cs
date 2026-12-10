namespace APEStudentAI.App.Views;

// NEW: Student joins by classroom code and can view lesson instructions.
public sealed class JoinLessonPage : ContentPage
{
    private readonly Client_App.LessonSessionService _lessons;
    private readonly Entry _code = new() { Placeholder = "Six-character code", MaxLength = 6, CharacterSpacing = 2, TextTransform = TextTransform.Uppercase };
    private readonly Entry _name = new() { Placeholder = "Student nickname (not full name)", MaxLength = 40 };
    private readonly Label _message = new() { FontSize = 13, TextColor = Color.FromArgb("#A64232") };
    private readonly Label _title = new() { FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") };
    private readonly Label _details = new() { FontSize = 15, TextColor = Color.FromArgb("#46574E") };
    private readonly Label _objectives = new() { FontSize = 16, TextColor = Color.FromArgb("#46574E") };
    private readonly Image _lessonImage = new() { HeightRequest = 170, Aspect = Aspect.AspectFit };
    private readonly Image _lessonGif = new() { HeightRequest = 170, Aspect = Aspect.AspectFit, IsAnimationPlaying = true };
    private readonly VerticalStackLayout _joinedContent = new() { Spacing = 10, IsVisible = false };
    private readonly Button _joinButton = new() { Text = "Join Lesson", BackgroundColor = Color.FromArgb("#216A50"), TextColor = Colors.White };

    public JoinLessonPage(Client_App.LessonSessionService lessons)
    {
        _lessons = lessons;
        Title = "Join Lesson";
        BackgroundColor = Color.FromArgb("#F4F7F5");
        _code.Keyboard = Keyboard.Text;
        _name.Keyboard = Keyboard.Text;
        _joinButton.Clicked += OnJoinClicked;

        _joinedContent.Children.Add(new Label { Text = "You've joined!", TextColor = Color.FromArgb("#216A50"), FontAttributes = FontAttributes.Bold });
        _joinedContent.Children.Add(_title);
        _joinedContent.Children.Add(_details);
        _joinedContent.Children.Add(new Label { Text = "Lesson objectives", FontAttributes = FontAttributes.Bold, FontSize = 18 });
        _joinedContent.Children.Add(_objectives);
        _joinedContent.Children.Add(_lessonImage);
        _joinedContent.Children.Add(_lessonGif);

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 22,
                Spacing = 14,
                Children =
                {
                    new Label { Text = "Join your teacher's lesson", FontSize = 25, FontAttributes = FontAttributes.Bold, TextColor = Color.FromArgb("#18352B") },
                    new Label { Text = "Ask your teacher for the classroom code. Use a nickname rather than a full name.", FontSize = 14 },
                    _code, _name, _joinButton, _message, _joinedContent
                }
            }
        };
    }

    private async void OnJoinClicked(object? sender, EventArgs e)
    {
        var code = _code.Text?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = _name.Text?.Trim() ?? string.Empty;
        if (code.Length != 6 || name.Length is < 1 or > 40)
        {
            _message.Text = "Enter your six-character classroom code and a nickname (1–40 characters).";
            return;
        }

        _joinButton.IsEnabled = false;
        _message.Text = "Joining lesson...";
        try
        {
            var receipt = await _lessons.JoinLessonAsync(code, name);
            var lesson = await _lessons.GetJoinedLessonAsync(receipt.SessionId);
            _title.Text = lesson.LessonTitle;
            _details.Text = $"{lesson.SchoolLevel} · {lesson.Activity} · {lesson.DurationMinutes} minutes · {lesson.SessionStatus}";
            _objectives.Text = lesson.Objectives;
            SetImage(_lessonImage, lesson.ImageUrl);
            SetImage(_lessonGif, lesson.GifUrl);
            _joinedContent.IsVisible = true;
            _message.Text = "";
        }
        catch (Exception ex)
        {
            _message.Text = ex.Message;
        }
        finally { _joinButton.IsEnabled = true; }
    }

    private static void SetImage(Image image, string? url)
    {
        bool valid = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
        image.IsVisible = valid;
        image.Source = valid ? ImageSource.FromUri(uri!) : null;
    }
}
