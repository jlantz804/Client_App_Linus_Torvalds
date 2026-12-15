using System.Collections.ObjectModel;
using Client_App;
using APEStudentAI.BusinessLogic;
using APEStudentAI.BusinessLogic.Models;

namespace APEStudentAI.App.Views;

[QueryProperty(nameof(ActivityId), "activityId")]
[QueryProperty(nameof(SubcategoryId), "subcategoryId")]
public partial class DrillsPage : ContentPage
{
    private readonly IActivityService _activityService;
    private List<Drill> _allDrills = [];
    private bool _isLoading;
    private string _errorMessage = string.Empty;
    public string ActivityId { get; set; } = string.Empty;
    public string SubcategoryId { get; set; } = string.Empty;
    public string ActivityName { get; private set; } = "Activity";
    public ObservableCollection<Drill> Drills { get; } = [];
    public bool HasNoDrills => Drills.Count == 0;
    public bool IsLoading
    {
        get => _isLoading; private set
        {
            _isLoading = value;
            OnPropertyChanged();
        }
    }
    public string ErrorMessage
    {
        get => _errorMessage; private set
        {
            _errorMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasError));
        }
    }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public DrillsPage(IActivityService activityService)
    {
        InitializeComponent();
        Shell.SetBackButtonBehavior(this, new BackButtonBehavior
        {
            Command = new Command(async () => await NavigateBackOnePageAsync())
        });
        _activityService = activityService;
        BindingContext = this;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!int.TryParse(ActivityId, out var activityId))
        {
            return;
        }

        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            var activity = await _activityService.GetActivityAsync(activityId);
            ActivityName = activity?.Name ?? "Activity";
            OnPropertyChanged(nameof(ActivityName));
            _allDrills = (await _activityService.GetDrillsAsync(activityId)).ToList();
            if (long.TryParse(SubcategoryId, out var subcategoryId))
            {
                var matchingDrillIds = await StudentDrillData.GetDrillIdsAsync(activityId, subcategoryId);
                _allDrills = _allDrills.Where(drill => matchingDrillIds.Contains(drill.Id)).ToList();
            }
            SetDrills(_allDrills);
        }
        catch (Exception ex)
        {
            _allDrills = [];
            SetDrills([]);
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void SearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        var query = e.NewTextValue?.Trim() ?? string.Empty;
        SetDrills(string.IsNullOrEmpty(query)
            ? _allDrills
            : _allDrills.Where(drill => drill.Name.Contains(query, StringComparison.OrdinalIgnoreCase)));
    }

    private void SetDrills(IEnumerable<Drill> drills)
    {
        Drills.Clear();
        foreach (var drill in drills)
        {
            Drills.Add(drill);
        }

        OnPropertyChanged(nameof(HasNoDrills));
    }

    private async void DrillTapped(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not Drill drill)
        {
            return;
        }

        await Shell.Current.GoToAsync($"{StudentRoutes.DrillDetails}?drillId={drill.Id}");
    }

    private async Task NavigateBackOnePageAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}

internal static class StudentDrillData
{
    private static readonly Supabase.Client Client = new(SupabaseSettings.ProjectUrl, SupabaseSettings.PublishableKey);
    private static readonly SemaphoreSlim InitializationLock = new(1, 1);
    private static bool _initialized;

    public static async Task<IReadOnlyList<Client_App.Models.ActivityItemSubcategory>> GetSubcategoriesAsync(int activityId)
    {
        await EnsureInitializedAsync();
        var response = await Client.From<Client_App.Models.ActivityItemSubcategory>().Get();
        return response.Models
            .Where(subcategory => subcategory.ActivityId == activityId)
            .OrderBy(subcategory => subcategory.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static async Task<HashSet<int>> GetDrillIdsAsync(int activityId, long subcategoryId)
    {
        await EnsureInitializedAsync();
        var response = await Client.From<Client_App.Models.Drill>().Get();
        return response.Models
            .Where(drill => drill.ActivityId == activityId && drill.SubcategoryId == subcategoryId)
            .Select(drill => (int)drill.DrillId)
            .ToHashSet();
    }

    private static async Task EnsureInitializedAsync()
    {
        if (_initialized)
            return;

        await InitializationLock.WaitAsync();
        try
        {
            if (!_initialized)
            {
                await Client.InitializeAsync();
                if (Client.Auth.CurrentSession is null)
                    await Client.Auth.SignInAnonymously(new Supabase.Gotrue.SignInAnonymouslyOptions());
                _initialized = true;
            }
        }
        finally
        {
            InitializationLock.Release();
        }
    }
}
