namespace APEStudentAI.App.Views;

public partial class SchoolSelectionPage : ContentPage
{
    private bool _isNavigating;

    public SchoolSelectionPage()
    {
        InitializeComponent();
    }

    private async void OpenTeacherSignInClicked(object? sender, EventArgs e)
    {
        StudentModeSession.IsTeacherPreview = false;
        await Shell.Current.GoToAsync("//TeacherSignInPage");
    }

    private async void SchoolSelected(object? sender, EventArgs e)
    {
        if (_isNavigating || sender is not Button { CommandParameter: string schoolLevel })
        {
            return;
        }

        _isNavigating = true;
        try
        {
            await StudentHomePage.SetSchoolLevelAndNavigateAsync(schoolLevel);
        }
        finally
        {
            _isNavigating = false;
        }
    }
}
