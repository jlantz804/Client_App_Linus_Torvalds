using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.IdentityModel.Tokens;

namespace Client_App.Models;

// Work Week: Summarizes each school level's save result so the UI can report partial success.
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
            // Work Week: Collect human-readable outcomes for the Add Activity confirmation.
            var messages = new List<string>();
            // Work Week: Include the levels where the database insert succeeded.
            if (Added.Count > 0)
            {
                messages.Add("Added to: " + string.Join(", ", Added));
            }
            // Work Week: Report names that already existed rather than treating them as new inserts.
            if (AlreadyExists.Count > 0)
            {
                messages.Add("Already existed in: " + string.Join(", ", AlreadyExists));
            }
            // Work Week: Describe levels that failed validation or database writes.
            if (Failed.Count > 0)
            {
                messages.Add("Could not save: " + string.Join("; ", Failed));
            }
            // Work Week: Display each outcome group on its own line in the popup.
            return string.Join("\n", messages);
        }
    }
}

public class BusinessLogic
{
    private IDatabase Database
    {
        get; set;
    }

    // Gets Drills ObservableCollection from Database.cs
    public ObservableCollection<Drill> Drills
    {
        get
        {
            return Database.Drills;
        }
    }

    // Creates Steps ObservableCollection for storing the steps of a Drill
    public ObservableCollection<StepItem> Steps { get; } = new();

    // Gets Activities ObservableCollection from Database.cs
    public ObservableCollection<ActivityItem> Activities
    {
        get
        {
            return Database.Activities;
        }
    }

    public ObservableCollection<ActivityItemSubcategory> Subcategories
    {
        get
        {
            return Database.Subcategories;
        }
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

    // All activities for a school level, across its categories
    public async Task<List<ActivityItem>> GetActivitiesBySchoolAsync(string schoolCode)
    {
        var activities = new List<ActivityItem>();
        foreach (ActivityCategory category in await GetActivityCategoriesAsync(schoolCode))
        {
            activities.AddRange(await GetActivitiesByCategoryAsync(category.Id));
        }
        return activities.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Subcategories come from the cache that SelectAllDrills already loads, so no new query
    public List<ActivityItemSubcategory> GetSubcategoriesForActivity(long activityId)
    {
        return Subcategories
            .Where(s => s.ActivityId == activityId)   // use your model's real FK property name
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Separate list for the "New activity" form rows
    public ObservableCollection<ActivityItemSubcategory> NewSubcategories { get; } = new();

    /* Calls InsertDrill in Database but also validates the values input when creating
    a drill and checks the link entered for an image or video */
    public async Task<DrillError> AddDrill(
        ActivityItem activity,
        ActivityItemSubcategory? subcategory,
        string name,
        string description,
        string image,
        string video,
        List<string> steps,
        bool locked,
        string user)
    {
        image = NormalizeDriveUrl(image, isVideo: false);
        video = NormalizeDriveUrl(video, isVideo: true);
        DrillError fieldsValid = DrillFieldsValid(name, description, image, video, steps);
        if (fieldsValid == DrillError.NoError)
        {
            return await Database.InsertDrill(new Drill(
                activity.Id, activity.Name, subcategory?.Id, subcategory?.Name,
                name, description, image, video, steps, locked, user));
        }

        return fieldsValid;
    }

    private static bool IsCreator(Drill drill, string currentUser) =>
        string.Equals(drill.CreatedBy, currentUser, StringComparison.OrdinalIgnoreCase);

    private static bool CanModifyDrill(Drill drill, string currentUser, bool isAdmin) =>
        isAdmin || !drill.Locked || IsCreator(drill, currentUser);

    /* Calls UpdateDrill in Database but also validates the values input/changed when
    editing a drill and checks the link entered for an image and video and validates
    that the user can edit a drill based on their access */
    public async Task<DrillError> EditDrill(
        Drill drillToEdit,
        ActivityItem activity,
        ActivityItemSubcategory? subcategory,
        string name,
        string description,
        string image,
        string video,
        List<string> steps,
        bool locked,
        string currentUser,
        bool isAdmin)
    {
        image = NormalizeDriveUrl(image, isVideo: false);
        video = NormalizeDriveUrl(video, isVideo: true);

        if (!CanModifyDrill(drillToEdit, currentUser, isAdmin))
        {
            return DrillError.PermissionDenied;
        }

        if (drillToEdit.Locked != locked && !isAdmin && !IsCreator(drillToEdit, currentUser))
        {
            return DrillError.PermissionDenied;
        }

        DrillError fieldsValid = DrillFieldsValid(name, description, image, video, steps);
        if (fieldsValid != DrillError.NoError)
        {
            return fieldsValid;
        }

        return await Database.UpdateDrill(
            drillToEdit, activity.Id, activity.Name, subcategory?.Id, subcategory?.Name,
            name, description, image, video, steps, locked);
    }

    /* Calls DeleteDrill in Database and validates that the user can delete a drill
    based on their access or if they created the locked drill */
    public async Task<DrillError> DeleteDrill(Drill drillToDelete, string currentUser, bool isAdmin)
    {
        if (!CanModifyDrill(drillToDelete, currentUser, isAdmin))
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
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }
        url = url.Trim();

        if (!url.Contains("drive.google.com", StringComparison.OrdinalIgnoreCase))
        {
            return url; // not Drive, leave it alone
        }

        // Matches /file/d/FILE_ID/..., open?id=FILE_ID and uc?id=FILE_ID
        var match = System.Text.RegularExpressions.Regex.Match(
            url, @"(?:/file/d/|[?&]id=)([A-Za-z0-9_-]{10,})");

        if (!match.Success)
        {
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
        else if (IsDriveFolderLink(image))
        {
            return DrillError.InvalidImageLink;
        }
        else if (IsDriveFolderLink(video))
        {
            return DrillError.InvalidVideoLink;
        }
        else if (steps.Count == 0)
        {
            return DrillError.StepsEmpty;
        }
        else
        {
            foreach (string step in steps)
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
    string name, string description, string image, string steps, bool locked, List<string> schoolLevels)
    {
        EquipmentModification modification = new EquipmentModification(); // create a new equipment modification object called modification

        modification.ActivityId = activity.Id; // asign passed in activity id to modificaiton's activityId value
        modification.Name = name; // assign passed in name value to modification's Name value
        modification.Description = description; // assign passed in description to modification's Description value
        modification.Image = image; // assign passed in image value to modificaiton's Image value
        modification.Steps = steps; // assign passed in steps value to modification's Steps value
        modification.Locked = locked; // assign passed in locked value to modification's Locked value
        modification.SchoolLevels = schoolLevels; // assign the pased in list of school levels to modifications SchoolLevels value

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
    string name, string description, string image, string steps, bool locked, List<string> schoolLevels)
    {
        EquipmentModification modification = new EquipmentModification(); // creates a new EquipmentModification called modification

        modification.Id = id; //
        modification.ActivityId = activity.Id;
        modification.Name = name;
        modification.Description = description;
        modification.Image = image;
        modification.Steps = steps;
        modification.Locked = locked;
        modification.SchoolLevels = schoolLevels;

        return Database.UpdateEquipmentModificationAsync(modification);
    }
    // Rishi: Add the same named activity to each chosen school level.
    // Existing schema has one category per level, so each level gets a separate row.
    // Work Week: Allow one activity name to be saved against several school levels.
    public async Task<ActivityBatchResult> AddActivityToLevelsAsync(
        string? name,
        IEnumerable<string> schoolLevels,
        string? elementaryCategory)
    {
        // Work Week: Track successful inserts separately for the confirmation message.
        var added = new List<string>();
        // Work Week: Track pre-existing activities to avoid reporting duplicate saves as success.
        var duplicates = new List<string>();
        // Work Week: Track errors per level instead of stopping the entire batch.
        var failed = new List<string>();
        // Work Week: Remove leading or trailing spaces from the entered activity name.
        string cleanName = name?.Trim() ?? string.Empty;

        // Work Week: Reject blank or overly long names before any database requests.
        if (cleanName.Length == 0 || cleanName.Length > 100)
        {
            // Work Week: Explain the invalid name to the teacher.
            failed.Add("Activity name must be between 1 and 100 characters.");
            // Work Week: Return the validation result without making writes.
            return new ActivityBatchResult(added, duplicates, failed);
        }

        // Work Week: Remove duplicate level selections without making the comparison case-sensitive.
        var levels = schoolLevels.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        // Work Week: An activity must be assigned to at least one school level.
        if (levels.Length == 0)
        {
            // Work Week: Explain that a school selection is required.
            failed.Add("Select at least one school level.");
            // Work Week: Return immediately because there are no destination levels.
            return new ActivityBatchResult(added, duplicates, failed);
        }

        // Work Week: Process each chosen level independently so partial saves are possible.
        foreach (string level in levels)
        {
            // Work Week: Translate internal level codes into teacher-friendly labels.
            string displayLevel = level switch
            {
                "elementary" => "Elementary",
                "middle" => "Middle School",
                "high" => "High School",
                _ => level
            };

            // Work Week: Resolve the activity category separately for each school level.
            string? categoryName = level switch
            {
                // Work Week: Elementary schools use the category chosen in the popup.
                "elementary" => elementaryCategory,
                // Work Week: Middle and high school activities use the shared sports category name.
                "middle" or "high" => "Sports & Activities",
                _ => null
            };
            // Work Week: Skip this level if the category could not be determined.
            if (string.IsNullOrWhiteSpace(categoryName))
            {
                // Work Week: Record the reason the level cannot be saved.
                failed.Add($"{displayLevel}: choose a valid category");
                // Work Week: Continue to the remaining selected school levels.
                continue;
            }

            // Work Week: Isolate failures to one school level so other saves can still finish.
            try
            {
                // Work Week: Load this level's available activity categories from Supabase.
                var categories = await GetActivityCategoriesAsync(level);
                // Work Week: Find the requested category by name without case sensitivity.
                var target = categories.FirstOrDefault(c =>
                    string.Equals(c.Name, categoryName, StringComparison.OrdinalIgnoreCase));
                // Work Week: Prevent inserts when the expected category is not in the database.
                if (target is null)
                {
                    // Work Week: Include the missing category in the batch failure summary.
                    failed.Add($"{displayLevel}: category '{categoryName}' not found");
                    // Work Week: Skip an insert that would have an invalid category ID.
                    continue;
                }

                // Work Week: Validate duplicates and insert this activity under its target category.
                ActivityError status = await AddActivityAsync(target.Id, cleanName);
                // Work Week: Classify the result for the final teacher-facing status message.
                switch (status)
                {
                    // Work Week: A successful insert is counted only for the current level.
                    case ActivityError.NoError:
                        added.Add(displayLevel);
                        break;
                    // Work Week: Duplicates are reported but do not stop the other levels.
                    case ActivityError.DuplicateActivity:
                        duplicates.Add(displayLevel);
                        break;
                    // Work Week: Unexpected database failures keep their descriptive error text.
                    default:
                        failed.Add($"{displayLevel}: {status.ToUserMessage()}");
                        break;
                }
            }
            // Work Week: Catch exceptions for this level without aborting the rest of the batch.
            catch (Exception ex)
            {
                // Work Week: Associate the exception details with the level being processed.
                failed.Add($"{displayLevel}: {ex.Message}");
            }
        }

        // Work Week: Return all successes, duplicates, and failures to the Activities page.
        return new ActivityBatchResult(added, duplicates, failed);
    }

    // Rishi: Activities logic
    // Work Week: Give the teacher only categories for a supported school level.
    public Task<IReadOnlyList<ActivityCategory>> GetActivityCategoriesAsync(string schoolLevel)
    {
        // Work Week: Allow only the three level codes defined in school_levels.
        if (schoolLevel != "elementary" && schoolLevel != "middle" && schoolLevel != "high")
        {
            // Work Week: Return an empty result rather than querying with an invalid level.
            return Task.FromResult<IReadOnlyList<ActivityCategory>>([]);
        }

        // Work Week: Use the database implementation to retrieve matching categories.
        return Database.GetActivityCategoriesAsync(schoolLevel);
    }

    // Work Week: Load the activities belonging to a specific category.
    public Task<IReadOnlyList<ActivityItem>> GetActivitiesByCategoryAsync(long categoryId)
    {
        // Work Week: A nonpositive category ID cannot reference a stored category.
        if (categoryId <= 0)
        {
            // Work Week: Avoid a database request when the category ID is invalid.
            return Task.FromResult<IReadOnlyList<ActivityItem>>([]);
        }

        // Work Week: Retrieve the category's activity rows from Supabase.
        return Database.GetActivitiesByCategoryAsync(categoryId);
    }

    // Work Week: Validate a single activity before it is inserted.
    public async Task<ActivityError> AddActivityAsync(long categoryId, string? name)
    {
        // Work Week: Reject nonpositive category IDs before checking the activity name.
        if (categoryId <= 0)
        {
            // Work Week: Return a clear error for an invalid category selection.
            return ActivityError.InvalidCategory;
        }

        // Work Week: Reject names that are missing or longer than 100 characters.
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
        {
            // Work Week: Return a name-specific validation result to the UI.
            return ActivityError.InvalidActivityName;
        }

        // Work Week: Normalize whitespace before comparing and saving the name.
        string cleanName = name.Trim();
        // Work Week: Read existing activities in the same category to detect duplicates.
        var activities = await Database.GetActivitiesByCategoryAsync(categoryId);
        // Work Week: Compare names without case sensitivity to prevent duplicate-looking entries.
        if (activities.Any(a => string.Equals(a.Name, cleanName, StringComparison.OrdinalIgnoreCase)))
        {
            // Work Week: Tell the teacher that this activity already exists in the category.
            return ActivityError.DuplicateActivity;
        }

        // Work Week: Insert only when both validation and duplicate checks succeed.
        return await Database.InsertActivityAsync(categoryId, cleanName);
    }

    // Work Week: Delete the selected activity using its unique database ID.
    public Task<ActivityError> RemoveActivityAsync(long activityId)
    {
        // Work Week: Never issue a delete request using an invalid record ID.
        if (activityId <= 0)
        {
            // Work Week: Report an invalid selection instead of deleting anything.
            return Task.FromResult(ActivityError.InvalidActivityId);
        }

        // Work Week: Delegate deletion to the database tier, which targets the precise row.
        return Database.DeleteActivityByIdAsync(activityId);
    }

}
