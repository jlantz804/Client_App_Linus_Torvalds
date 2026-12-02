using System.Collections.ObjectModel;
using System.Diagnostics;

namespace Client_App.Models;

// Rishi: Saving to multiple levels can partially succeed if one request fails.
public sealed record ActivityBatchResult(
    IReadOnlyList<string> Added,
    IReadOnlyList<string> AlreadyExists,
    IReadOnlyList<string> Failed)
{
    public string Summary
    {
        get
        {
            var messages = new List<string>();
            if (Added.Count > 0) messages.Add("Added to: " + string.Join(", ", Added));
            if (AlreadyExists.Count > 0) messages.Add("Already existed in: " + string.Join(", ", AlreadyExists));
            if (Failed.Count > 0) messages.Add("Could not save: " + string.Join("; ", Failed));
            return string.Join("\n", messages);
        }
    }
}

public class BusinessLogic
{
    private IDatabase Database { get; set; }

    public ObservableCollection<Drill> Drills
    {
        get { return Database.Drills; }
    }

    public ObservableCollection<StepItem> Steps { get; } = new();

    public ObservableCollection<ActivityItem> Activities
    {
        get { return Database.Activities; }
    }

    public BusinessLogic(IDatabase database)
    {
        Database = database;
        _ = InitializeDrillsAsync();
    }

    public async Task InitializeDrillsAsync()
    {
        await Database.SelectAllDrills();
    }

    public async Task<DrillError> AddDrill(ActivityItem activity, String name, String description,  String image, String video, List<string> steps, Boolean locked, String user)
    {
        DrillError fieldsValid = FieldsValid(name, description, image, video, steps);
        if (fieldsValid == DrillError.NoError)
        {
            return await Database.InsertDrill(new Drill(activity.Id ,activity.Name, name, description, image, video, steps, locked, user));
        }
        else
        {
            return fieldsValid;
        }
    }

    public async Task<DrillError> EditDrill(Drill drillToEdit, ActivityItem activity, String name, String description,  String image, String video, List<string> steps, Boolean locked, String currentUser)
    {
        // Change once login is working
        if (drillToEdit.Locked && currentUser != drillToEdit.CreatedBy || drillToEdit.Locked != locked && currentUser != drillToEdit.CreatedBy)
        {
            return DrillError.PermissionDenied;
        }
        DrillError fieldsValid = FieldsValid(name, description, image, video, steps);
        if (fieldsValid == DrillError.NoError)
        {
            return await Database.UpdateDrill(drillToEdit, activity.Id, activity.Name, 
                name, description, image, video, steps, locked);
        }
        else
        {
            return fieldsValid;
        }
    }

    public async Task<DrillError> DeleteDrill(Drill drillToDelete, String currentUser)
    {
        // Change once login is working
        if (drillToDelete.Locked && currentUser != drillToDelete.CreatedBy)
        {
            return DrillError.PermissionDenied;
        }
        return await Database.DeleteDrill(drillToDelete);
    }

    private DrillError FieldsValid(string name, string description, string image, string video, List<string> steps)
    {
        if (name.Length == 0)
        {
            return DrillError.NameTooShort;
        }
        else if (description.Length == 0)
        {
            return DrillError.DescriptionTooShort;
        }
        else if (steps.Count == 0)
        {
            return DrillError.StepsEmpty;
        }
        else
        {
            foreach(string step in steps)
            {
                if (step == "")
                {
                    return DrillError.BlankStep;
                }
            }
        }
        return DrillError.NoError;
    }

    // Alex Equipment modification methods
    public async Task<EquipmentModificationError> AddEquipmentModification(ActivityItem activity,
    string name, string description, string image, string steps, bool locked)
    {
        EquipmentModification modification = new EquipmentModification();

        modification.ActivityId = activity.Id;
        modification.Name = name;
        modification.Description = description;
        modification.Image = image;
        modification.Steps = steps;
        modification.Locked = locked;

        return await Database.InsertEquipmentModification(modification);
    }

    public Task<ObservableCollection<EquipmentModification>> GetEquipmentModificationsAsync()
    {
        return Database.GetEquipmentModificationsAsync();
    }

    public Task<EquipmentModificationError> DeleteEquipmentModificationsAsync(EquipmentModification modification)
    {
        return Database.DeleteEquipmentModificationsAsync(modification);
    }

    public Task<EquipmentModificationError> UpdateEquipmentModificationAsync(long id, ActivityItem activity,
    string name, string description, string image, string steps, bool locked)
    {
        EquipmentModification modification = new EquipmentModification();

        modification.Id = id;
        modification.ActivityId = activity.Id;
        modification.Name = name;
        modification.Description = description;
        modification.Image = image;
        modification.Steps = steps;
        modification.Locked = locked;

        return Database.UpdateEquipmentModificationAsync(modification);
    }
    // Rishi: Add the same named activity to each chosen school level.
    // Existing schema has one category per level, so each level gets a separate row.
    public async Task<ActivityBatchResult> AddActivityToLevelsAsync(
        string? name,
        IEnumerable<string> schoolLevels,
        string? elementaryCategory)
    {
        var added = new List<string>();
        var duplicates = new List<string>();
        var failed = new List<string>();
        string cleanName = name?.Trim() ?? string.Empty;

        if (cleanName.Length == 0 || cleanName.Length > 100)
        {
            failed.Add("Activity name must be between 1 and 100 characters.");
            return new ActivityBatchResult(added, duplicates, failed);
        }

        var levels = schoolLevels.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (levels.Length == 0)
        {
            failed.Add("Select at least one school level.");
            return new ActivityBatchResult(added, duplicates, failed);
        }

        foreach (string level in levels)
        {
            string displayLevel = level switch
            {
                "elementary" => "Elementary",
                "middle" => "Middle School",
                "high" => "High School",
                _ => level
            };

            string? categoryName = level switch
            {
                "elementary" => elementaryCategory,
                "middle" or "high" => "Sports & Activities",
                _ => null
            };
            if (string.IsNullOrWhiteSpace(categoryName))
            {
                failed.Add($"{displayLevel}: choose a valid category");
                continue;
            }

            try
            {
                var categories = await GetActivityCategoriesAsync(level);
                var target = categories.FirstOrDefault(c =>
                    string.Equals(c.Name, categoryName, StringComparison.OrdinalIgnoreCase));
                if (target is null)
                {
                    failed.Add($"{displayLevel}: category '{categoryName}' not found");
                    continue;
                }

                ActivityError status = await AddActivityAsync(target.Id, cleanName);
                switch (status)
                {
                    case ActivityError.NoError:
                        added.Add(displayLevel);
                        break;
                    case ActivityError.DuplicateActivity:
                        duplicates.Add(displayLevel);
                        break;
                    default:
                        failed.Add($"{displayLevel}: {status.ToUserMessage()}");
                        break;
                }
            }
            catch (Exception ex)
            {
                failed.Add($"{displayLevel}: {ex.Message}");
            }
        }

        return new ActivityBatchResult(added, duplicates, failed);
    }

    // Rishi: Activities logic
    public Task<IReadOnlyList<ActivityCategory>> GetActivityCategoriesAsync(string schoolLevel)
    {
        if (schoolLevel != "elementary" && schoolLevel != "middle" && schoolLevel != "high")
        {
            return Task.FromResult<IReadOnlyList<ActivityCategory>>([]);
        }

        return Database.GetActivityCategoriesAsync(schoolLevel);
    }

    public Task<IReadOnlyList<ActivityItem>> GetActivitiesByCategoryAsync(long categoryId)
    {
        if (categoryId <= 0)
        {
            return Task.FromResult<IReadOnlyList<ActivityItem>>([]);
        }

        return Database.GetActivitiesByCategoryAsync(categoryId);
    }

    public async Task<ActivityError> AddActivityAsync(long categoryId, string? name)
    {
        if (categoryId <= 0)
        {
            return ActivityError.InvalidCategory;
        }

        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            return ActivityError.InvalidActivityName;
        }

        string cleanName = name.Trim();
        var activities = await Database.GetActivitiesByCategoryAsync(categoryId);
        if (activities.Any(a => string.Equals(a.Name, cleanName, StringComparison.OrdinalIgnoreCase)))
        {
            return ActivityError.DuplicateActivity;
        }

        return await Database.InsertActivityAsync(categoryId, cleanName);
    }

    public Task<ActivityError> RemoveActivityAsync(long activityId)
    {
        if (activityId <= 0)
        {
            return Task.FromResult(ActivityError.InvalidActivityId);
        }

        return Database.DeleteActivityByIdAsync(activityId);
    }

}
