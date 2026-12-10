namespace Client_App.Models;

public class Lessons
{
    private static readonly string[] _schoolLevels = ["Elementary", "Middle School", "High School"];

    // Loaded from Supabase when opening the lesson-plan activity picker.
    private readonly Dictionary<string, string> _activityCategories =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _activityLookupLock = new(1, 1);

    private readonly IDatabase _database;
    private readonly List<LessonPlan> _allPlans = [];

    public IReadOnlyList<string> SchoolLevels => _schoolLevels;
    public string ConnectionStatus { get; private set; } = "Connecting to Supabase…";

    public Lessons(IDatabase database)
    {
        _database = database;
    }

    // Joey/Rishi integration: read the SAME activities used by ActivitiesPage.
    // This fixes new activities missing from the New Lesson Plan picker.
    public async Task<IReadOnlyList<string>> GetActivitiesAsync(string? schoolLevel)
    {
        await _activityLookupLock.WaitAsync();
        try
        {
            // Map the school level to the code used by Supabase
            string? code = schoolLevel switch
            {
                "Elementary" or "Elementary School" => "elementary",
                "Middle School" => "middle",
                "High School" => "high",
                _ => null
            };
             // Default to empty list if the school level is unrecognized or null
            if (code is null)
            {
                _activityCategories.Clear();
                return Array.Empty<string>();
            }

            var categories = await _database.GetActivityCategoriesAsync(code);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var categoryMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (ActivityCategory category in categories) // Gets activites for the given school level from the database
            {
                var activities = await _database.GetActivitiesByCategoryAsync(category.Id);
                foreach (ActivityItem activity in activities)
                {
                    names.Add(activity.Name);
                    // Elementary category is chosen from Supabase, not a hard-coded list.
                    categoryMap.TryAdd(activity.Name, category.Name);
                }
            }

            // Only replace the in-memory map after all queries succeed.
            _activityCategories.Clear();
            foreach (var entry in categoryMap)
            {
                _activityCategories[entry.Key] = entry.Value;
            }

            return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
        }
        finally
        {
            _activityLookupLock.Release();
        }
    }

    public string? GetCategory(string? activity)
    {
        return activity is not null && _activityCategories.TryGetValue(activity, out string? category) // Look up the category for the given activity
            ? category
            : null; // Return null if the activity is not found in the dictionary
    }

    public bool IsCategoryReadOnly(string? schoolLevel) 
    {
        return schoolLevel == "Elementary";
    }

    public async Task LoadPlansAsync() // Loads lesson plans from the database and updates the connection status
    {
        try
        {
            var plans = await _database.GetLessonPlansAsync();
            _allPlans.Clear(); // Clear the existing list of lesson plans before adding new ones
            _allPlans.AddRange(plans);
            ConnectionStatus = $"{_allPlans.Count} lesson plans available";
        }
        catch (Exception exception)
        {
            // Keep the page usable and surface fetch failures through the connection-status label.
            _allPlans.Clear();
            ConnectionStatus = $"Supabase: {exception.Message}";
        }
    }

    public IReadOnlyList<LessonPlan> SearchPlans(string? searchText) // Searches lesson plans based on the provided search text and returns a filtered list
    {
        var query = searchText?.Trim();
        if (string.IsNullOrEmpty(query))
        {
            return _allPlans; // Return all lesson plans if the search text is null or empty
        }

        return _allPlans.Where(plan => // Filter lesson plans based on the search text
            plan.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            plan.SchoolLevel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            plan.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            plan.Activity.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            plan.GradeLevel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            plan.Objectives.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public async Task<string?> DeletePlanAsync(LessonPlan plan, string currentUser, bool isAdmin)
    {
        if (plan.Locked && !isAdmin && !string.Equals(currentUser, plan.CreatedBy, StringComparison.Ordinal)) // Check if the plan is locked and if the current user is not an admin or the creator of the plan
        {
            return "Only the creator or an admin can delete a locked lesson plan.";
        }

        await _database.DeleteLessonPlanAsync(plan);
        return null;
    }

    public async Task<string?> SavePlanAsync( // Saves a lesson plan to the database, either creating a new plan or updating an existing one
        LessonPlan? editingPlan,
        string? title,
        string? schoolLevel,
        string? category,
        string? activity,
        string? grade,
        DateTime? scheduledDate,
        string? durationText,
        string? objectives,
        string? imageUrl,
        string? gifUrl,
        bool locked,
        string currentUser,
        bool isAdmin)
    {
        if (editingPlan is not null &&
            (editingPlan.Locked || editingPlan.Locked != locked) &&
            !isAdmin &&
            !string.Equals(currentUser, editingPlan.CreatedBy, StringComparison.Ordinal)) // Check if the plan is locked and if the current user is not an admin or the creator of the plan
        {
            return "Only the creator or an admin can edit a locked lesson plan or change its lock status.";
        }
        // Trim and validate the input fields
        title = title?.Trim() ?? string.Empty;
        schoolLevel = schoolLevel?.Trim() ?? string.Empty;
        category = category?.Trim() ?? string.Empty;
        activity = activity?.Trim() ?? string.Empty;
        grade = grade?.Trim() ?? string.Empty;
        objectives = objectives?.Trim() ?? string.Empty;

        // Return a validation message for the form; null means the input is ready to save.
        if (string.IsNullOrWhiteSpace(title) ||
            string.IsNullOrWhiteSpace(schoolLevel) ||
            string.IsNullOrWhiteSpace(category) ||
            string.IsNullOrWhiteSpace(activity) ||
            string.IsNullOrWhiteSpace(grade) ||
            string.IsNullOrWhiteSpace(objectives))
        {
            return "Complete the title, school level, category, activity, grade, and objectives.";
        }

        if (!int.TryParse(durationText, out var duration) || duration <= 0) // Validate the duration input
        {
            return "Enter a duration greater than zero minutes.";
        }

        var plan = new LessonPlan // Create a new LessonPlan object with the provided input values
        {
            Title = title,
            SchoolLevel = schoolLevel,
            Category = category,
            Activity = activity,
            GradeLevel = grade,
            ScheduledDate = scheduledDate ?? DateTime.Today,
            DurationMinutes = duration,
            Objectives = objectives,
            ImageUrl = imageUrl,
            GifUrl = gifUrl,
            CreatedBy = editingPlan is null ? currentUser : editingPlan.CreatedBy,
            Locked = locked
        };

        if (editingPlan is null) 
        {
            await _database.AddLessonPlanAsync(plan);
        }
        else
        {
            // Preserve the existing primary key so Supabase updates the intended row.
            plan.Id = editingPlan.Id;
            await _database.UpdateLessonPlanAsync(plan);
        }

        return null; // Return null, the save was successful (yipeee!)
    }
}
