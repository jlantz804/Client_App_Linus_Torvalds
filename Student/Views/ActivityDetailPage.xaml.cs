using APEStudentAI.App.ViewModels;
namespace APEStudentAI.App.Views;

[QueryProperty(nameof(ActivityId), "id")]
public partial class ActivityDetailPage : ContentPage
{
    private readonly ActivityDetailViewModel _viewModel;
    public string ActivityId { get; set; } = string.Empty;
    public ActivityDetailPage(ActivityDetailViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (int.TryParse(ActivityId, out var id))
        {
            await _viewModel.LoadAsync(id);
            OnPropertyChanged(nameof(BindingContext));
        }
    }
    private async void BackClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("..");
}
