using System.Collections.ObjectModel;
using APEStudentAI.BusinessLogic;
using APEStudentAI.BusinessLogic.Models;

namespace APEStudentAI.App.ViewModels;

public sealed class ActivitiesViewModel(IActivityService service) : System.ComponentModel.INotifyPropertyChanged
{
    private string _errorMessage = string.Empty;
    private bool _isLoading;

    public ObservableCollection<Activity> Activities { get; } = [];
    public string SchoolLevel => Preferences.Get(StudentHomePage.SchoolLevelPreferenceKey, "Elementary School");
    public string SchoolLevelDescription => SchoolLevel switch
    {
        "Middle School" => "Build skills, confidence, and teamwork with flexible challenges.",
        "High School" => "Explore independence, wellness, and meaningful participation.",
        _ => "Learn through play, exploration, and positive movement experiences."
    };
    public bool IsLoading
    {
        get => _isLoading; private set
        {
            _isLoading = value;
            PropertyChanged?.Invoke(this, new(nameof(IsLoading)));
        }
    }
    public string ErrorMessage
    {
        get => _errorMessage; private set
        {
            _errorMessage = value;
            PropertyChanged?.Invoke(this, new(nameof(ErrorMessage)));
            PropertyChanged?.Invoke(this, new(nameof(HasError)));
        }
    }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public async Task LoadAsync()
    {
        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            Activities.Clear();
            foreach (var activity in await service.GetActivitiesAsync(SchoolLevel))
            {
                Activities.Add(activity);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
