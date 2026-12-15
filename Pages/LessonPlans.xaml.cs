using System.Collections.ObjectModel;
using Client_App.Models;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;

namespace Client_App;

[QueryProperty(nameof(SchoolLevel), "schoolLevel")]
public partial class LessonPlans : ContentPage
{
    private readonly Lessons _lessons;
    private readonly SupabaseService _supabase;
    // NEW: Joins and participant roster use controlled Supabase RPCs.
    private readonly LessonSessionService _lessonSessions;
    public string? SchoolLevel
    {
        get; set;
    }
    private LessonPlan? _editingPlan;
    private FileResult? _pendingImage;
    private FileResult? _pendingGif;
    private string? _imageUrl;
    private string? _gifUrl;
    private int _activityRequestVersion;
    private const long _maxImageBytes = 20 * 1024 * 1024;
    private const long _maxGifBytes = 50 * 1024 * 1024;
    private static readonly Dictionary<string, string> _imageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".heic"] = "image/heic",
        [".heif"] = "image/heif"
    };
    private static readonly Dictionary<string, string> _gifContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".gif"] = "image/gif"
    };
    private static readonly FilePickerFileType _gifFileType = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.Android] = new[] { "image/gif" },
        [DevicePlatform.iOS] = new[] { "com.compuserve.gif" },
        [DevicePlatform.MacCatalyst] = new[] { "com.compuserve.gif" },
        [DevicePlatform.WinUI] = new[] { ".gif" }
    });

    public ObservableCollection<LessonPlan> VisiblePlans { get; } = [];

    public LessonPlans(IDatabase database, SupabaseService supabase)
    {
        _lessons = new Lessons(database);
        _supabase = supabase;
        _lessonSessions = new LessonSessionService(supabase);
        InitializeComponent();
        BindingContext = this;
        SchoolLevelPicker.ItemsSource = _lessons.SchoolLevels.ToArray();
        RefreshPlans();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadPlansAsync();
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("..");
    }

    private async void OnAddClicked(object? sender, EventArgs e)
    {
        _editingPlan = null;
        EditorHeading.Text = "New lesson plan";
        TitleEntry.Text = string.Empty;
        SchoolLevelPicker.SelectedItem = SchoolLevel;
        if (SchoolLevel is null)
        {
            SchoolLevelPicker.SelectedIndex = -1;
        }
        var selectedSchoolLevel = SchoolLevelPicker.SelectedItem as string;
        LockedSwitch.IsToggled = false;
        LockedSwitch.IsEnabled = true;
        ActivityPicker.ItemsSource = Array.Empty<string>();
        ActivityPicker.SelectedIndex = -1;
        CategoryEntry.Text = string.Empty;
        CategoryEntry.IsReadOnly = _lessons.IsCategoryReadOnly(selectedSchoolLevel);
        GradeEntry.Text = string.Empty;
        ScheduledDatePicker.Date = DateTime.Today;
        DurationEntry.Text = string.Empty;
        ObjectivesEditor.Text = string.Empty;
        _pendingImage = null;
        _pendingGif = null;
        _imageUrl = null;
        _gifUrl = null;
        UpdateMediaStatus();
        ValidationLabel.IsVisible = false;
        EditorOverlay.IsVisible = true;
        await LoadActivityChoicesAsync(selectedSchoolLevel);
    }

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not LessonPlan plan)
        {
            return;
        }

        _editingPlan = plan;
        EditorHeading.Text = "Edit lesson plan";
        TitleEntry.Text = plan.Title;
        SchoolLevelPicker.SelectedItem = plan.SchoolLevel;
        ActivityPicker.ItemsSource = Array.Empty<string>();
        ActivityPicker.SelectedIndex = -1;
        CategoryEntry.Text = plan.Category;
        CategoryEntry.IsReadOnly = _lessons.IsCategoryReadOnly(plan.SchoolLevel);
        GradeEntry.Text = plan.GradeLevel;
        ScheduledDatePicker.Date = plan.ScheduledDate;
        DurationEntry.Text = plan.DurationMinutes.ToString();
        ObjectivesEditor.Text = plan.Objectives;
        _pendingImage = null;
        _pendingGif = null;
        _imageUrl = plan.ImageUrl;
        _gifUrl = plan.GifUrl;
        UpdateMediaStatus();
        LockedSwitch.IsToggled = plan.Locked;
        LockedSwitch.IsEnabled = plan.CanManageLock;
        ValidationLabel.IsVisible = false;
        EditorOverlay.IsVisible = true;
        await LoadActivityChoicesAsync(plan.SchoolLevel, plan.Activity);
        // Preserve the category recorded on the existing plan.
        CategoryEntry.Text = plan.Category;
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not LessonPlan plan)
        {
            return;
        }

        var confirm = await DisplayAlertAsync("Delete lesson plan", $"Delete ‘{plan.Title}’?", "Delete", "Cancel"); // Confirm deletion with the user
        if (!confirm)
        {
            return;
        }

        try
        {
            var currentUser = _supabase.CurrentUserId;
            if (string.IsNullOrWhiteSpace(currentUser)) // Check if the user is signed in before allowing deletion
            {
                await DisplayAlertAsync("Sign in required", "Sign in before deleting lesson plans.", "OK");
                return;
            }

            var isAdmin = await _supabase.IsCurrentUserAdminAsync();
            var error = await _lessons.DeletePlanAsync(plan, currentUser, isAdmin); // Attempt to delete the lesson plan and check for any errors
            if (error is not null)
            {
                await DisplayAlertAsync("Unable to delete lesson plan", error, "OK"); // Display an error message if the deletion fails due to permissions or other issues
                return;
            }

            await CleanupUploadedMediaAsync(new[] { plan.ImageUrl, plan.GifUrl }.OfType<string>());
            await LoadPlansAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Unable to delete lesson plan", exception.Message, "OK");
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e) // Save the lesson plan and handle any validation or errors
    {
        var uploadedMedia = new List<string>();
        SavePlanButton.IsEnabled = false;
        try
        {
            var currentUser = _supabase.CurrentUserId;
            if (string.IsNullOrWhiteSpace(currentUser))
            {
                await DisplayAlertAsync("Sign in required", "Sign in before saving lesson plans.", "OK");
                return;
            }
            // Validate the input fields and show validation messages if necessary
            if (string.IsNullOrWhiteSpace(TitleEntry.Text) ||
                string.IsNullOrWhiteSpace(SchoolLevelPicker.SelectedItem as string) ||
                string.IsNullOrWhiteSpace(CategoryEntry.Text) ||
                string.IsNullOrWhiteSpace(ActivityPicker.SelectedItem as string) ||
                string.IsNullOrWhiteSpace(GradeEntry.Text) ||
                string.IsNullOrWhiteSpace(ObjectivesEditor.Text))
            {
                ShowValidation("Complete the title, school level, category, activity, grade, and objectives.");
                return;
            }

            if (!int.TryParse(DurationEntry.Text, out var duration) || duration <= 0) // Validate the duration input
            {
                ShowValidation("Enter a duration greater than zero minutes.");
                return;
            }
            // Prepare to save the lesson plan, including handling any media uploads
            var oldImageUrl = _editingPlan?.ImageUrl;
            var oldGifUrl = _editingPlan?.GifUrl;
            var imageUrl = _imageUrl;
            var gifUrl = _gifUrl;
            if (_pendingImage is not null)
            {
                imageUrl = await UploadMediaAsync(_pendingImage, false);
                uploadedMedia.Add(imageUrl);
            }

            if (_pendingGif is not null)
            {
                gifUrl = await UploadMediaAsync(_pendingGif, true);
                uploadedMedia.Add(gifUrl);
            }
            // Check if the current user is an admin to determine permissions for saving the lesson plan
            var isAdmin = await _supabase.IsCurrentUserAdminAsync();
            var validationMessage = await _lessons.SavePlanAsync(
                _editingPlan,
                TitleEntry.Text,
                SchoolLevelPicker.SelectedItem as string,
                CategoryEntry.Text,
                ActivityPicker.SelectedItem as string,
                GradeEntry.Text,
                ScheduledDatePicker.Date,
                DurationEntry.Text,
                ObjectivesEditor.Text,
                imageUrl,
                gifUrl,
                LockedSwitch.IsToggled,
                currentUser,
                isAdmin);
            // If there is a validation message, clean up any uploaded media and show the validation message to the user
            if (validationMessage is not null)
            {
                await CleanupUploadedMediaAsync(uploadedMedia);
                ShowValidation(validationMessage);
                return;
            }

            _imageUrl = imageUrl;
            _gifUrl = gifUrl;
            _pendingImage = null;
            _pendingGif = null;
            EditorOverlay.IsVisible = false;
            await TryDeleteReplacedMediaAsync(oldImageUrl, imageUrl);
            await TryDeleteReplacedMediaAsync(oldGifUrl, gifUrl);
            await LoadPlansAsync();
        }
        catch (InvalidDataException exception)
        {
            await CleanupUploadedMediaAsync(uploadedMedia); // Clean up any uploaded media if there is an error during the save process
            ShowValidation(exception.Message);
        }
        catch (Exception)
        {
            await CleanupUploadedMediaAsync(uploadedMedia); // Clean up any uploaded media if there is an error during the save process
            await DisplayAlertAsync(
                "Unable to save lesson plan",
                "We couldn't save the lesson plan and its media. Check your connection and try again.",
                "OK");
        }
        finally
        {
            SavePlanButton.IsEnabled = true;
        }
    }

    private async void OnPickImageClicked(object? sender, EventArgs e) => await SelectMediaAsync(false, false);

    private async void OnCaptureImageClicked(object? sender, EventArgs e) => await SelectMediaAsync(false, true);

    private async void OnPickGifClicked(object? sender, EventArgs e) => await SelectMediaAsync(true, false);

    private async Task SelectMediaAsync(bool isGif, bool capture) // Select and upload media for the lesson plan
    {
        try
        {
            FileResult? file;
            if (isGif)
            {
                file = await FilePicker.Default.PickAsync(new PickOptions
                {
                    PickerTitle = "Choose lesson GIF",
                    FileTypes = _gifFileType
                });
            }
            else if (capture)
            {
                if (!MediaPicker.Default.IsCaptureSupported)
                {
                    ShowValidation("Camera capture is not available on this device.");
                    return;
                }

                file = await MediaPicker.Default.CapturePhotoAsync(new MediaPickerOptions { Title = "Take lesson photo" });
            }
            else
            {
                var files = await MediaPicker.Default.PickPhotosAsync(
                    new MediaPickerOptions { Title = "Choose lesson image", SelectionLimit = 1 });
                file = files.FirstOrDefault();
            }

            if (file is null)
            {
                return;
            }

            _ = GetMediaFormat(file, isGif); // Validate the selected media format and throw an exception if it's not supported
            if (isGif)
            {
                _pendingGif = file;
            }
            else
            {
                _pendingImage = file;
            }

            UpdateMediaStatus();
            ValidationLabel.IsVisible = false; // Hide any previous validation messages after successfully selecting media
        }
        catch (InvalidDataException)
        {
            ShowValidation(isGif
                ? "Choose an animated GIF file."
                : "Choose a JPG, PNG, WebP, HEIC, or HEIF image.");
        }
        catch (Exception)
        {
            ShowValidation("We couldn't access that media. Check app permissions and try again.");
        }
    }

    private static (string Extension, string ContentType) GetMediaFormat(FileResult file, bool isGif) // Determine the media format and content type based on the selected file and whether it's a GIF or an image
    {
        var formats = isGif ? _gifContentTypes : _imageContentTypes;
        var extension = Path.GetExtension(file.FileName);
        if (formats.TryGetValue(extension, out var contentType))
        {
            return (extension.ToLowerInvariant(), contentType);
        }

        var fileContentType = file.ContentType?.Split(';', 2)[0].Trim(); // Extract the content type from the file's ContentType property, ignoring any parameters
        var match = formats.FirstOrDefault(format =>
            string.Equals(format.Value, fileContentType, StringComparison.OrdinalIgnoreCase)); // Look for a matching content type in the supported formats
        if (!string.IsNullOrEmpty(match.Key))
        {
            return (match.Key, match.Value);
        }

        throw new InvalidDataException("Unsupported media type.");
    }

    private async Task<string> UploadMediaAsync(FileResult file, bool isGif) // Upload the selected media file to the database and return the URL of the uploaded media (for space)
    {
        var (extension, contentType) = GetMediaFormat(file, isGif);
        var maxBytes = isGif ? _maxGifBytes : _maxImageBytes;
        var temporaryPath = Path.Combine(FileSystem.CacheDirectory, $"{Guid.NewGuid():N}{extension}");
        try
        {
            await using (var source = await file.OpenReadAsync())
            await using (var destination = File.Create(temporaryPath))
            {
                var buffer = new byte[81920];
                long totalBytes = 0;
                int bytesRead;
                while ((bytesRead = await source.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
                {
                    totalBytes += bytesRead;
                    if (totalBytes > maxBytes)
                    {
                        throw new InvalidDataException(isGif // Throw an exception if the uploaded media exceeds the maximum allowed size for GIFs or images
                            ? "GIF files must be 50 MB or smaller."
                            : "Images must be 20 MB or smaller.");
                    }

                    await destination.WriteAsync(buffer.AsMemory(0, bytesRead));
                }
            }

            await using var uploadStream = File.OpenRead(temporaryPath);
            return await _supabase.UploadLessonMediaAsync(uploadStream, extension, contentType);
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (IOException)
            {
            }
        }
    }

    private void OnRemoveImageClicked(object? sender, EventArgs e) // Remove the selected image from the lesson plan
    {
        _pendingImage = null;
        _imageUrl = null;
        UpdateMediaStatus();
    }

    private void OnRemoveGifClicked(object? sender, EventArgs e) // Remove the selected gif from the lesson plan
    {
        _pendingGif = null;
        _gifUrl = null;
        UpdateMediaStatus();
    }

    private void UpdateMediaStatus() // Update the media status labels and visibility of remove buttons based on the current state of the selected image and gif
    {
        ImageMediaStatusLabel.Text = _pendingImage?.FileName ?? (_imageUrl is null ? "No image attached" : "Current image attached");
        GifMediaStatusLabel.Text = _pendingGif?.FileName ?? (_gifUrl is null ? "No GIF attached" : "Current GIF attached");
        RemoveImageButton.IsVisible = _pendingImage is not null || _imageUrl is not null;
        RemoveGifButton.IsVisible = _pendingGif is not null || _gifUrl is not null;
    }

    private async Task CleanupUploadedMediaAsync(IEnumerable<string> urls) // Delete the uploaded media files from the database if they are no longer needed (for space)
    {
        foreach (var url in urls)
        {
            try
            {
                await _supabase.DeleteLessonMediaAsync(url);
            }
            catch (Exception)
            {
            }
        }
    }

    private async Task TryDeleteReplacedMediaAsync(string? oldUrl, string? newUrl) // Delete the old media file from the database if it has been replaced by a new media file (for space)
    {
        if (string.IsNullOrWhiteSpace(oldUrl) || string.Equals(oldUrl, newUrl, StringComparison.Ordinal))
        {
            return;
        }

        await CleanupUploadedMediaAsync([oldUrl]);
    }

    private void OnCancelEditorClicked(object? sender, EventArgs e) // Cancel the lesson plan editor and reset the media state
    {
        _pendingImage = null;
        _pendingGif = null;
        _imageUrl = _editingPlan?.ImageUrl;
        _gifUrl = _editingPlan?.GifUrl;
        UpdateMediaStatus();
        EditorOverlay.IsVisible = false;
    }

    private async void OnSchoolLevelChanged(object? sender, EventArgs e) // Update the category entry and load the activity choices based on the selected school level
    {
        var schoolLevel = SchoolLevelPicker.SelectedItem as string;
        CategoryEntry.Text = string.Empty;
        CategoryEntry.IsReadOnly = _lessons.IsCategoryReadOnly(schoolLevel);
        await LoadActivityChoicesAsync(schoolLevel);
    }

    // Retrieve the current list whenever the editor opens or the level changes.
    private async Task LoadActivityChoicesAsync(string? schoolLevel, string? selectName = null)
    {
        int requestVersion = ++_activityRequestVersion;
        ActivityPicker.ItemsSource = Array.Empty<string>();
        ActivityPicker.SelectedIndex = -1;
        if (string.IsNullOrWhiteSpace(schoolLevel))
        {
            return;
        }

        try
        {
            var names = await _lessons.GetActivitiesAsync(schoolLevel);
            if (requestVersion != _activityRequestVersion ||
                !string.Equals(SchoolLevelPicker.SelectedItem as string, schoolLevel, StringComparison.Ordinal))
            {
                return;
            }

            ActivityPicker.ItemsSource = names.ToArray();
            if (!string.IsNullOrWhiteSpace(selectName))
            {
                // Keep older plans editable even if their original activity was deleted.
                if (!names.Contains(selectName, StringComparer.OrdinalIgnoreCase))
                {
                    ActivityPicker.ItemsSource = names.Append(selectName).ToArray();
                }
                ActivityPicker.SelectedItem = (ActivityPicker.ItemsSource as IEnumerable<string>)?
                    .FirstOrDefault(n => string.Equals(n, selectName, StringComparison.OrdinalIgnoreCase));
            }
        }
        catch (Exception ex)
        {
            if (requestVersion == _activityRequestVersion)
            {
                ShowValidation($"Unable to load activities from Supabase: {ex.Message}");
            }
        }
    }

    private void OnActivityChanged(object? sender, EventArgs e)
    {
        if (_lessons.IsCategoryReadOnly(SchoolLevelPicker.SelectedItem as string))
        {
            CategoryEntry.Text = _lessons.GetCategory(ActivityPicker.SelectedItem as string) ?? string.Empty;
        }
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e) // Refresh the visible lesson plans based on the search text entered by the user
    {
        RefreshPlans(e.NewTextValue);
    }

    private async Task LoadPlansAsync()
    {
        await _lessons.LoadPlansAsync();

        var plans = _lessons.SearchPlans(null);
        var currentUser = _supabase.CurrentUserId;
        var isAdmin = false;
        if (!string.IsNullOrWhiteSpace(currentUser))
        {
            try
            {
                isAdmin = await _supabase.IsCurrentUserAdminAsync(); // Check if the current user is an admin to determine permissions for managing lesson plans
            }
            catch (Exception)
            {
            }
        }

        foreach (var plan in plans)
        {
            plan.CanManageLock = isAdmin || string.Equals(currentUser, plan.CreatedBy, StringComparison.Ordinal);
            plan.CanStartLesson = string.Equals(currentUser, plan.CreatedBy, StringComparison.Ordinal);
            plan.CanEditOrDelete = !plan.Locked || plan.CanManageLock;
        }

        try
        {
            var profiles = (await _supabase.Client.From<UserProfile>().Get()).Models;
            var namesByUserId = profiles.ToDictionary(
                profile => profile.Uid,
                profile => profile.Name,
                StringComparer.OrdinalIgnoreCase);

            foreach (var plan in plans)
            {
                plan.CreatorName = plan.CreatedBy is not null && namesByUserId.TryGetValue(plan.CreatedBy, out var creatorName)
                    ? creatorName
                    : "Unknown teacher";
            }
        }
        catch (Exception)
        {
            foreach (var plan in plans)
            {
                plan.CreatorName = "Unknown teacher";
            }
        }

        RefreshPlans();
    }

    private void RefreshPlans(string? searchText = null) // Refres the visible lesson plans based on the search text and selected school level, and updates the connection status label
    {
        var plans = _lessons.SearchPlans(searchText ?? SearchEntry.Text);
        if (!string.IsNullOrWhiteSpace(SchoolLevel))
        {
            plans = plans
                .Where(plan => string.Equals(plan.SchoolLevel, SchoolLevel, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        VisiblePlans.Clear();
        foreach (var plan in plans)
        {
            VisiblePlans.Add(plan);
        }

        PlanCountLabel.Text = _lessons.ConnectionStatus;
    }

    // NEW: Teachers can start a session only for lesson plans they own.
    private async void OnStartLessonClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not LessonPlan plan)
        {
            return;
        }

        try
        {
            var session = await _lessonSessions.StartLessonAsync(plan.Id);
            await Shell.Current.GoToAsync($"{nameof(LessonRosterPage)}?sessionId={session.Id:D}");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to start lesson", ex.Message, "OK");
        }
    }

    // NEW: Open the latest active lesson session (or most recent completed one).
    private async void OnViewRosterClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not LessonPlan plan)
        {
            return;
        }

        try
        {
            var sessions = await _lessonSessions.GetSessionsForPlanAsync(plan.Id);
            var session = sessions.FirstOrDefault(s => s.Status == "active") ?? sessions.FirstOrDefault();
            if (session is null)
            {
                await DisplayAlertAsync("No session yet", "Start this lesson first to generate a join code.", "OK");
                return;
            }
            await Shell.Current.GoToAsync($"{nameof(LessonRosterPage)}?sessionId={session.Id:D}");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Unable to view roster", ex.Message, "OK");
        }
    }

    private void ShowValidation(string message)
    {
        ValidationLabel.Text = message;
        ValidationLabel.IsVisible = true;
    }
}
