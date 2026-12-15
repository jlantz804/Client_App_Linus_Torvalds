using APEStudentAI.BusinessLogic;
using APEStudentAI.BusinessLogic.Models;
namespace APEStudentAI.App.ViewModels;

public sealed class ActivityDetailViewModel(IActivityService service) : System.ComponentModel.INotifyPropertyChanged
{
    private Activity? _activity;
    public Activity? Activity
    {
        get => _activity; private set
        {
            _activity = value;
            PropertyChanged?.Invoke(this, new(nameof(Activity)));
        }
    }
    public async Task LoadAsync(int id) => Activity = await service.GetActivityAsync(id);
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}
