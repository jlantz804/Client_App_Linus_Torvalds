using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.IdentityModel.Tokens;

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
            if (Added.Count > 0) {
                messages.Add("Added to: " + string.Join(", ", Added));
            }
            if (AlreadyExists.Count > 0) {
                messages.Add("Already existed in: " + string.Join(", ", AlreadyExists));
            }
            if (Failed.Count > 0) {
                messages.Add("Could not save: " + string.Join("; ", Failed));
            }
            return string.Join("\n", messages);
        }
    }
}

public class BusinessLogic
{
    private IDatabase Database { get; set; }

    // Gets Drills ObservableCollection from Database.cs
    public ObservableCollection<Drill> Drills
    {
        get { return Database.Drills; }
    }

    // Creates Steps ObservableCollection for storing the steps of a Drill
    public ObservableCollection<StepItem> Steps { get; } = new();

    // Gets Activities ObservableCollection from Database.cs
    public ObservableCollection<ActivityItem> Activities
    {
        get { return Database.Activities; }
    }

    public ObservableCollection<ActivityItemSubcategory> Subcategories
    {
        get { return Database.Subcategories; }
    }

    public BusinessLogic(IDatabase database)
    {
        Database = database;
        _ = InitializeDrillsAsync();
    }

    // Populates the ObservableCollection of Drills with every one from the database
    public async Task InitializeDrillsAsync()
    {
        await Database.SelectAllDrills();
    }

    public async Task<ActivityError> AddSubcat(long activityId, String activityName, List<string> subcategory)
    {
        // No subcategories for this activity
        if (subcategory.Count == 0)
        {
            return ActivityError.NoError;
        }

        // Adds each subcategory for that activity
        foreach (string subcatName in subcategory)
        {
            ActivityError result = await Database.InsertSubcategory(
                new ActivityItemSubcategory(activityId, activityName, subcatName));

            if (result != ActivityError.NoError)
            {
                return result;
            }
        }

        return ActivityError.NoError;
    }

    /* Calls InsertDrill in Database but also validates the values input when creating
    a drill and checks the link entered for an image or video */
    public async Task<DrillError> AddDrill(ActivityItem activity, String name, String description,  String image, String video, List<string> steps, Boolean locked, String user)
    {
        image = NormalizeDriveUrl(image, isVideo: false);
        video = NormalizeDriveUrl(video, isVideo: true);
        DrillError fieldsValid = DrillFieldsValid(name, description, image, video, steps);
        if (fieldsValid == DrillError.NoError)
        {
            return await Database.InsertDrill(new Drill(activity.Id ,activity.Name, name, description, image, video, steps, locked, user));
        }
        else
        {
            return fieldsValid;
        }
    }

    /* Calls UpdateDrill in Database but also validates the values input/changed when
    editing a drill and checks the link entered for an image and video and validates
    that the user can edit a drill based on their access */
    public async Task<DrillError> EditDrill(Drill drillToEdit, ActivityItem activity, String name, String description,  String image, String video, List<string> steps, Boolean locked, String currentUser)
    {
        image = NormalizeDriveUrl(image, isVideo: false);
        video = NormalizeDriveUrl(video, isVideo: true);
        if (drillToEdit.Locked && currentUser != drillToEdit.CreatedBy || drillToEdit.Locked != locked && currentUser != drillToEdit.CreatedBy)
        {
            return DrillError.PermissionDenied;
        }
        DrillError fieldsValid = DrillFieldsValid(name, description, image, video, steps);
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

    /* Calls DeleteDrill in Database and validates that the user can delete a drill
    based on their access or if they created the locked drill */
    public async Task<DrillError> DeleteDrill(Drill drillToDelete, String currentUser)
    {
        // Change once login is working
        if (drillToDelete.Locked && currentUser != drillToDelete.CreatedBy)
        {
            return DrillError.PermissionDenied;
        }
        return await Database.DeleteDrill(drillToDelete);
    }

    /* Checks the URL of an image or video so that it will be shown correctly
    when viewing a drill on the student side and converts a shared Google Drive
    link so that it is easier for teachers to embed a image/gif/video straight
    from their Google Drive Folder which most teachers use */
    public static string NormalizeDriveUrl(string? url, bool isVideo)
    {
        if (string.IsNullOrWhiteSpace(url)) { return string.Empty; }
        url = url.Trim();

        if (!url.Contains("drive.google.com", StringComparison.OrdinalIgnoreCase)) {
            return url; // not Drive, leave it alone
        }

        // Matches /file/d/FILE_ID/..., open?id=FILE_ID and uc?id=FILE_ID
        var match = System.Text.RegularExpressions.Regex.Match(
            url, @"(?:/file/d/|[?&]id=)([A-Za-z0-9_-]{10,})");

        if (!match.Success) {
            return url; // e.g. a folder link, validation will reject it
        }

        var id = match.Groups[1].Value;
        var mode = isVideo ? "download" : "view";
        // converts Google Drive non-folder link to compatible link
        return $"https://drive.google.com/uc?export={mode}&id={id}";
    }

    /* Checks if a link input is a folder link from google rather than a
    non-folder link that can be viewed used in FieldsValid for error checking */
    public static bool IsDriveFolderLink(string? url) =>
        url?.Contains("drive.google.com", StringComparison.OrdinalIgnoreCase) == true &&
        url.Contains("/folders/", StringComparison.OrdinalIgnoreCase);
    
    // Validate drill fields before saving.
    private DrillError DrillFieldsValid(string name, string description, string image, string video, List<string> steps)
    {
        if (name.Length == 0)
        {
            return DrillError.NameTooShort;
        }
        else if (description.Length == 0)
        {
            return DrillError.DescriptionTooShort;
        }
        else if (IsDriveFolderLink(image)) {
            return DrillError.InvalidImageLink;
        }
        else if (IsDriveFolderLink(video)) {
            return DrillError.InvalidVideoLink;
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
    /*
    This method gets passed in the values for an equipment modification and returns a Task<EquipmentModificationError> object.
    It gets this new object by creating an equipment modification and assigning its properties the new values that were passed in.
    It gets the task object from calling the InsertEquipmentModification in the Database class. 
    */
    public async Task<EquipmentModificationError> AddEquipmentModification(ActivityItem activity,
    string name, string description, string image, string steps, bool locked)
    {
        EquipmentModification modification = new EquipmentModification(); // create a new equipment modification object called modification

        modification.ActivityId = activity.Id; // asign passed in activity id to modificaiton's activityId value
        modification.Name = name; // assign passed in name value to modification's Name value
        modification.Description = description; // assign passed in description to modification's Description value
        modification.Image = image; // assign passed in image value to modificaiton's Image value
        modification.Steps = steps; // assign passed in steps value to modification's Steps value
        modification.Locked = locked; // assign passed in locked value to modification's Locked value

        return await Database.InsertEquipmentModification(modification); // return the Tasks<EquipmentModifcationError> from calling the 
                                                                         // InsertEquipmentModification method from the database class
    }

    /*
    This method returns a Task<ObservableCollection><EquipmentModification>> object. This value is the result of calling
    the GetEquipmentModificationAsync from the Databsae class.
    */
    public Task<ObservableCollection<EquipmentModification>> GetEquipmentModificationsAsync()
    {
        return Database.GetEquipmentModificationsAsync(); // call the GetEquipmentModificationAsync method from the Database class
    }

    /*
    This method gets passed in an EquipmentModification object, and returns a Task<EquipmentModificationError>. This is the result
    of calling the DeleteEquipmentModificationAsync from the Database class, passing in the EquipmentModification object
    */
    public Task<EquipmentModificationError> DeleteEquipmentModificationsAsync(EquipmentModification modification)
    {
        return Database.DeleteEquipmentModificationsAsync(modification); // Calls the DeleteEquipmentModificationsAsync method from the database clas
                                                                         // passing in the modification
    }
    /* This method updates the values of a current EquipmentModification object. It is passed in all the needed values for an EquipmentModificiation object, 
    and creates an EquipmentModification object called modification, and assigns the passed in values to the modification properties. It then calls the 
    UpdateEquipmentModificationAsync method from the Database class passing the new EquipmentModification object.
    */
    public Task<EquipmentModificationError> UpdateEquipmentModificationAsync(long id, ActivityItem activity,
    string name, string description, string image, string steps, bool locked)
    {
        EquipmentModification modification = new EquipmentModification(); // creates a new EquipmentModification called modification

        modification.Id = id; // 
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
