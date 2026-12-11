namespace Client_App;

[QueryProperty(nameof(SchoolLevel), "schoolLevel")]
public partial class DestinationPage : ContentPage
{
    private string _schoolLevel = string.Empty;

    public string SchoolLevel
    {
        get => _schoolLevel;
        set
        {
            _schoolLevel = value;
            SchoolLevelLabel.Text = string.IsNullOrWhiteSpace(value)
                ? "Choose a section"
                : $"{value} · Choose a section";
        }
    }

    public DestinationPage()
    {
        InitializeComponent();
    }

    private async void OnBackClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("..");
    }

    private async void OnLessonPlansClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(
            $"{nameof(LessonPlans)}?schoolLevel={Uri.EscapeDataString(SchoolLevel)}");
    }


    private bool _openingActivities = false;

    // Rishi: Open Activities and show any navigation error.
    private async void OnActivitiesClicked(object? sender, EventArgs e)
    {
        if (_openingActivities)
        {
            return;
        }

        try
        {
            _openingActivities = true;

            string code = SchoolLevel switch
            {
                "Elementary" => "elementary",
                "Elementary School" => "elementary",
                "Middle School" => "middle",
                "High School" => "high",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(code))
            {
                await DisplayAlertAsync(
                    "School Level",
                    "Please select a school level first.",
                    "OK");
                return;
            }

            await Shell.Current.GoToAsync(
                $"{nameof(ActivitiesPage)}?schoolLevel={code}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.ToString());

            await DisplayAlertAsync(
                "Activities Error",
                ex.ToString(),
                "OK");
        }
        finally
        {
            _openingActivities = false;
        }
    }

    // Rishi: Open the real student screens without leaving the teacher app.
    private async void OnPreviewStudentClicked(object? sender, EventArgs e)
    {
        string studentSchoolLevel = SchoolLevel switch
        {
            "Elementary" or "Elementary School" => "Elementary School",
            "Middle School" => "Middle School",
            "High School" => "High School",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(studentSchoolLevel))
        {
            await DisplayAlertAsync("Select school", "Choose a school level first.", "OK");
            return;
        }

        try
        {
            APEStudentAI.App.StudentModeSession.IsTeacherPreview = true;
            await APEStudentAI.App.StudentHomePage.SetSchoolLevelAndNavigateAsync(studentSchoolLevel);
        }
        catch (Exception ex)
        {
            APEStudentAI.App.StudentModeSession.IsTeacherPreview = false;
            await DisplayAlertAsync("Student Preview", ex.Message, "OK");
        }
    }

    // For EquipmentModifications ALEX
    private async void OnEquipmentClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(EquipmentActivitiesPage));
    }

    // For DrillsPage - Gavin
    private async void OnDrillsClicked(object? sender, EventArgs e)
    {
        string code = SchoolLevel switch
        {
            "Elementary" or "Elementary School" => "elementary",
            "Middle School" => "middle",
            "High School" => "high",
            _ => string.Empty
        };

        if (string.IsNullOrEmpty(code))
        {
            await DisplayAlertAsync("School Level", "Please select a school level first.", "OK");
            return;
        }

        await Shell.Current.GoToAsync(
            $"{nameof(DrillsPage)}?schoolLevel={Uri.EscapeDataString(code)}");
    }
}
