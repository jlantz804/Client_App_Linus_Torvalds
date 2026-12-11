using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Supabase.Realtime.Socket;

namespace Client_App.Models;

public partial class Database : IDatabase
{
    private static readonly string _url = "https://dsczwqvcbapcnparudmg.supabase.co";
    private static readonly string _key = "sb_publishable_pyIuG5PYJ7M-wle-Al6pWg_Zk2UzhNn";
    private readonly Supabase.Client _client;
    private readonly Supabase.Client _readOnlyClient;
    private readonly SupabaseService? _supabaseService;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private readonly SemaphoreSlim _readOnlyInitializationLock = new(1, 1);
    private bool _initialized;
    private bool _readOnlyInitialized;
    public ObservableCollection<Drill> Drills { get; private set; } = new();
    public ObservableCollection<ActivityItem> Activities { get; private set; } = new();
    public ObservableCollection<ActivityItemSubcategory> Subcategories {get; private set; } = new();

    public Database()
    {
        _client = new Supabase.Client(_url, _key);
        _readOnlyClient = new Supabase.Client(_url, _key);
    }

    public Database(SupabaseService supabaseService)
    {
        _supabaseService = supabaseService;
        _client = supabaseService.Client;
        _readOnlyClient = new Supabase.Client(_url, _key);
    }

    private async Task InitializeClientAsync()
    {
        await _initializationLock.WaitAsync();
        try
        {
            if (!_initialized)
            {
                if (_supabaseService is not null)
                {
                    await _supabaseService.InitializeAsync();
                }
                else
                {
                    await _client.InitializeAsync();
                }
                _initialized = true;
            }

            if (_client.Auth.CurrentSession is null)
            {
                throw new InvalidOperationException("Sign in before accessing this feature.");
            }
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    private async Task InitializeReadOnlyClientAsync()
    {
        await _readOnlyInitializationLock.WaitAsync();
        try
        {
            if (!_readOnlyInitialized)
            {
                await _readOnlyClient.InitializeAsync();
                _readOnlyInitialized = true;
            }
        }
        finally
        {
            _readOnlyInitializationLock.Release();
        }
    }

    /* Selects all the Drills from Supabase and populates the ObservableCollection
    with Drills that are created from Supabase */
    public async Task SelectAllDrills()
    {
        try
        {
            await InitializeClientAsync();

            var activities = (await _client.From<ActivityItem>().Get()).Models;
            var subcategories = (await _client.From<ActivityItemSubcategory>().Get()).Models;
            var drills = (await _client.From<Drill>().Get()).Models;

            var activityNames = activities.ToDictionary(a => a.Id, a => a.Name);
            var subcatNames = subcategories.ToDictionary(s => s.Id, s => s.Name);
           
            var names = activities.ToDictionary(a => a.Id, a => a.Name); // uses Dictionary to get relating activity name from id

            Activities.Clear();
            // populates an ObservableCollection with all Activities
            foreach (var a in activities) {
                Activities.Add(a);
            }

            Subcategories.Clear();
            foreach (var s in subcategories)
            {
                Subcategories.Add(s);
            }

            // populates an ObservableCollection with all Drills and properties from other tables
            Drills.Clear();
            foreach (var drill in drills)
            {
                drill.ActivityName = activityNames.GetValueOrDefault(drill.ActivityId ?? -1, "");
                drill.SubcategoryName = subcatNames.GetValueOrDefault(drill.SubcategoryId ?? -1, "");
                Drills.Add(drill);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching drills: {ex.Message}");
        }
    }

    /* Inserts a Drill adds it to Supabase and also to the Observable Collection
    and returns a DrillError */
    public async Task<DrillError> InsertDrill(Drill drillToInsert)
    {
        try
        {
            var response = await _client.From<Drill>().Insert(drillToInsert);
            if (response.Models.Any())
            {
                var addedDrill = response.Models.First();
                // get other values that aren't input to the addedDrill
                addedDrill.ActivityName = drillToInsert.ActivityName;
                addedDrill.SubcategoryName = drillToInsert.SubcategoryName;
                Drills.Add(addedDrill); // adds to ObservableCollection
            }
            else
            {
                return DrillError.DuplicateDrill;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Insert failed: {ex}");
            return ex.Message.Contains("already exists") || ex.Message.Contains("duplicate key") ? DrillError.DuplicateDrill : DrillError.DBAdditionError;
        }
        return DrillError.NoError;
    }

    /* Updates the drillToEdit with the input from the user creates a new Drill
    to pass into Supabase with all the changed or unchanged values as well as add
    to the Drills ObservableCollection the updated drill */
    public async Task<DrillError> UpdateDrill(Drill drillToEdit, long activityId, string activityName, long? subcategoryId, 
        string? subcategoryName, string drillName, string description, string? image, string? video, List<string> steps, bool locked)
    {
        try
        {
            // created an updated new Drill with user inputs
            var updated = new Drill
            {
                DrillId = drillToEdit.DrillId,
                ActivityId = activityId,
                SubcategoryId = subcategoryId,
                SubcategoryName = subcategoryName,
                Name = drillName.Trim(),
                Description = description.Trim(),
                ImageUrl = string.IsNullOrWhiteSpace(image) ? null : image.Trim(),
                VideoUrl = string.IsNullOrWhiteSpace(video) ? null : video.Trim(),
                Steps = steps,
                Locked = locked
            };

            var response = await _client.From<Drill>().Update(updated);
            if (response.Models.Any())
            {
                var updatedDrill = response.Models.First();
                // gets other values that aren't user input from existing Drill
                updatedDrill.ActivityName = activityName;
                updatedDrill.SubcategoryName = subcategoryName;
                updatedDrill.SchoolLevel = drillToEdit.SchoolLevel;
                updatedDrill.CreatedBy = drillToEdit.CreatedBy;

                // replaces Drill in the ObservableCollection
                var index = Drills.IndexOf(drillToEdit);
                if (index >= 0)
                {
                    Drills[index] = updatedDrill;
                }
            }
            else
            {
                return DrillError.DrillNotFound;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Update failed: {ex}");
            return ex.Message.Contains("already exists") || ex.Message.Contains("duplicate key")
                ? DrillError.DuplicateDrill
                : DrillError.DBEditError;
        }
        return DrillError.NoError;
    }

    /* Deletes a Drill from the Supabase database as well as the Drills
    ObservableCollection and returns a DrillError based on if it succeeds */
    public async Task<DrillError> DeleteDrill(Drill drillToDelete)
    {
        try
        {
            var response = await _client.From<Drill>().Delete(drillToDelete);
            if (response.Models.Any())
            {
                Drills.Remove(drillToDelete);
            }
            else
            {
                return DrillError.DrillNotFound;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("Delete failed: {0}", ex);
            return DrillError.DBDeleteError;
        }
        return DrillError.NoError;
    }

    public async Task<ActivityError> InsertSubcategory(ActivityItemSubcategory subcategory)
    {
        try
        {
            var response = await _client.From<ActivityItemSubcategory>().Insert(subcategory);
            if (response.Models.Any())
            {
                var addedSubcategory = response.Models.First();
                Subcategories.Add(addedSubcategory);
            }
            else
            {
                return ActivityError.DuplicateActivity;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Insert failed: {ex}");
            System.Diagnostics.Debug.WriteLine($"Insert failed: {ex}");
            return ex.Message.Contains("already exists") || ex.Message.Contains("duplicate key") ? ActivityError.DuplicateActivity : ActivityError.DBAdditionError;
        }
        return ActivityError.NoError;
    }

    public async Task<IReadOnlyList<LessonPlan>> GetLessonPlansAsync()
    {
        await InitializeReadOnlyClientAsync();
        // Fetch in bounded batches to stay within Supabase/PostgREST response limits.
        const int pageSize = 1000;
        var plans = new List<LessonPlan>();

        for (var offset = 0; ; offset += pageSize)
        {
            var response = await _readOnlyClient.From<LessonPlan>()
                .Range(offset, offset + pageSize - 1)
                .Get();

            plans.AddRange(response.Models);
            if (response.Models.Count < pageSize)
            {
                break;
            }
        }

        return plans;
    }

    public async Task AddLessonPlanAsync(LessonPlan plan)
    {
        await InitializeClientAsync();
        await _client.From<LessonPlan>().Insert(plan); // Insert the new lesson plan into the Supabase table
    }

    public async Task UpdateLessonPlanAsync(LessonPlan plan)
    {
        await InitializeClientAsync();
        await _client.From<LessonPlan>().Update(plan); // Update the existing lesson plan in the Supabase table
    }

    public async Task DeleteLessonPlanAsync(LessonPlan plan)
    {
        await InitializeClientAsync();
        await _client.From<LessonPlan>().Delete(plan); // Delete the specified lesson plan from the Supabase table
    }

    //Alex Method for EquipmentModification
    /*
    This gets passed in an EquipmentModification called modification, and inserts it into the database and returns
    a Task containing an EquipmentModificationError
    */
    public async Task<EquipmentModificationError> InsertEquipmentModification(EquipmentModification modification)
    {
        try
        {
            await InitializeClientAsync(); // initializes the client
            await _client.From<EquipmentModification>().Insert(modification); // inserts the modification into the EquipmentModification table and
        }
        catch (Exception ex) // catches any potential exceptions
        {
            Console.WriteLine($"Insert failed: {ex}"); // prints the caught exception
            if (ex.Message.Contains("already exists") || ex.Message.Contains("duplicate key")) // checks if the exception contains alreadyy exists or duplication key
            {
                return EquipmentModificationError.DuplicateEquipmentModiifcation; // returns a EquipmentModificationError called DuplicateEquipmentModifcation
            }

            return EquipmentModificationError.DBAdditionError; // returns an EquipmentModificationError called DBAdditionError
        }
        return EquipmentModificationError.NoError; // returns an EquipmentModificationEror called NoError
    }

    /*
    This method returns an Task containing an ObservableCollection of EquipmentModifications 
    */ 
    public async Task<ObservableCollection<EquipmentModification>> GetEquipmentModificationsAsync()
    {
        await InitializeClientAsync(); // initializes the client

        var response = await _client.From<EquipmentModification>().Get(); // Get all the equipment modifiations in the equipmentModification table
                                                                          // and save into a variable called response
        return new ObservableCollection<EquipmentModification>(response.Models); // returns a new Observable collection containing an EquipmentModification object from response.Models
    }

    /*
    This method gets passed in an EquipmentModification object, and deletes it from the EquipmentModification table, and returns a Task
    containing an EquipmentModificationError.
    */
    public async Task<EquipmentModificationError> DeleteEquipmentModificationsAsync(EquipmentModification modification)
    {
        try
        {
            await InitializeClientAsync(); // initializes the client

            var response = await _client.From<EquipmentModification>().Delete(modification); // Deletes the modification from the EquipmentModification table and assigns it the variable response

            if(response.Models.Count == 0) // checks if response contains no rows
            {
                return EquipmentModificationError.NoRowDeleted; // returns an EquipmentModificationError called NoRowDeleted
            }
            return EquipmentModificationError.NoError; // returns an EquipmentModiifcationError called NoError
        }
        catch (Exception ex) // catches a potential exception
        {
            Console.WriteLine($"Deletion failed: {ex}"); // prints the caught exception
            return EquipmentModificationError.DBDeleteError; // returns an EquipmentModificationError called DBDeleteError
        }
    }

    /*
    This method gets passed in an EquipmentModification object called modification, and updates it
    */
    public async Task<EquipmentModificationError> UpdateEquipmentModificationAsync(EquipmentModification modification)
    {
        try
        {
            await InitializeClientAsync(); // initialize the client

            var response = await _client.From<EquipmentModification>().Update(modification); // from the Equipment modification updates the modification and assigns it to response variable

            if(response.Models.Count == 0) // checks if no response contains no rows
            {
                return EquipmentModificationError.EditError; // returns an EquipmentModificationError called EditError
            }

            return EquipmentModificationError.NoError; // retursn an EquipmentModificationError called NoError
        }
        catch(Exception ex) // catches a potential exception
        {
            Console.WriteLine($"Edit failed: {ex}"); // prints the exception caught
            return EquipmentModificationError.EditError; // returns an EquipmentModificationError called EditError
        }
    }

    // Work Week: The following methods implement Rishi's Teacher Activities requests.
    // Rishi: Supabase activities queries. Other database methods are unchanged.
    private static readonly HttpClient _activityHttp = new();

    // Work Week: Build a signed REST request for the activity categories and activity rows.
    private async Task<HttpRequestMessage> CreateActivityRequestAsync(HttpMethod method, string route)
    {
        // Work Week: Initialize the client before retrieving the current sign-in token.
        await InitializeClientAsync();
        // Work Week: Fetch the user's access token for Supabase Row Level Security.
        string token = _client.Auth.CurrentSession?.AccessToken
            ?? throw new InvalidOperationException("Could not start a Supabase session. Enable Anonymous Sign-Ins in Supabase Authentication settings.");

        // Work Week: Build the REST endpoint from the configured project URL and table route.
        var request = new HttpRequestMessage(method,
            $"{SupabaseSettings.ProjectUrl.TrimEnd('/')}/rest/v1/{route}");
        // Work Week: Send the publishable key that identifies the Supabase project.
        request.Headers.TryAddWithoutValidation("apikey", SupabaseSettings.PublishableKey);
        // Work Week: Attach the user's bearer token to apply their database permissions.
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        // Work Week: Return the fully configured request to the calling method.
        return request;
    }

    // Work Week: Read activity category metadata for the selected school level.
    public async Task<IReadOnlyList<ActivityCategory>> GetActivityCategoriesAsync(string schoolLevel)
    {
        // Work Week: Encode the level code so it is safe to include in the REST query.
        string code = Uri.EscapeDataString(schoolLevel);
        // Work Week: Filter categories by school_level and sort them consistently.
        using var request = await CreateActivityRequestAsync(HttpMethod.Get,
            $"activity_categories?select=id,school_level,name&school_level=eq.{code}&order=id.asc");
        using var response = await _activityHttp.SendAsync(request);
        string json = await ReadActivityResponseAsync(response);
        // Work Week: Convert JSON rows into ActivityCategory models, or return an empty list.
        return JsonSerializer.Deserialize<List<ActivityCategory>>(json) ?? [];
    }

    // Work Week: Load all activities belonging to one category ID.
    public async Task<IReadOnlyList<ActivityItem>> GetActivitiesByCategoryAsync(long categoryId)
    {
        // Work Week: Request the activity fields needed by the Activities screen.
        using var request = await CreateActivityRequestAsync(HttpMethod.Get,
            $"activities?select=id,category_id,name,description&category_id=eq.{categoryId}&order=id.asc");
        using var response = await _activityHttp.SendAsync(request);
        string json = await ReadActivityResponseAsync(response);
        // Work Week: Deserialize the activity rows for the Teacher UI.
        return JsonSerializer.Deserialize<List<ActivityItem>>(json) ?? [];
    }

    // Work Week: Save an activity chosen in the Add Activity popup.
    public async Task<ActivityError> InsertActivityAsync(long categoryId, string name)
    {
        try
        {
            // Work Week: Create a POST request for the activities table.
            using var request = await CreateActivityRequestAsync(HttpMethod.Post, "activities");
            // Work Week: Serialize the category foreign key and name as JSON.
            request.Content = new StringContent(
                JsonSerializer.Serialize(new { category_id = categoryId, name }),
                Encoding.UTF8, "application/json");
            // Work Week: Avoid downloading a full inserted record when the UI only needs success.
            request.Headers.TryAddWithoutValidation("Prefer", "return=minimal");

            using var response = await _activityHttp.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                // Work Week: Return success immediately when the server confirms the write.
                return ActivityError.NoError;
            }

            // Work Week: Read the server's error details for failed insert requests.
            string error = await response.Content.ReadAsStringAsync();
            // Work Week: Write the failed status code and response to the debug log.
            Debug.WriteLine($"Add activity failed ({(int)response.StatusCode}): {error}");
            // Work Week: Treat conflict status or Postgres 23505 as a duplicate activity.
            if (response.StatusCode == HttpStatusCode.Conflict || error.Contains("23505", StringComparison.OrdinalIgnoreCase))
            {
                // Work Week: Return a duplicate-specific message to the Teacher UI.
                return ActivityError.DuplicateActivity;
            }
            // Work Week: Distinguish permission failures from data-validation errors.
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
            {
                // Work Week: Return the permission error to the calling business logic.
                return ActivityError.PermissionDenied;
            }
            // Work Week: Treat Postgres 23503 as a missing or invalid category foreign key.
            if (error.Contains("23503", StringComparison.OrdinalIgnoreCase))
            {
                // Work Week: Report the bad category instead of calling it a general failure.
                return ActivityError.InvalidCategory;
            }
            // Work Week: Return a generic insertion error for unexpected server responses.
            return ActivityError.DBAdditionError;
        }
        // Work Week: Catch connection and parsing failures during the POST request.
        catch (Exception ex)
        {
            // Work Week: Log the exception for diagnostics while keeping the UI stable.
            Debug.WriteLine($"Add activity failed: {ex}");
            // Work Week: Return the expected database-addition error code.
            return ActivityError.DBAdditionError;
        }
    }

    // Work Week: Delete one activity by its database ID, not by its display name.
    public async Task<ActivityError> DeleteActivityByIdAsync(long activityId)
    {
        try
        {
            // Delete by ID, not name, so only the chosen activity gets removed.
            // Work Week: Request the matching activity ID and ask Supabase to return deleted IDs.
            using var request = await CreateActivityRequestAsync(HttpMethod.Delete,
                $"activities?id=eq.{activityId}&select=id");
            // Work Week: Enable a response payload so we can tell if a row was actually deleted.
            request.Headers.TryAddWithoutValidation("Prefer", "return=representation");
            using var response = await _activityHttp.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                // Work Week: Read API error details when the delete request fails.
                string error = await response.Content.ReadAsStringAsync();
                // Work Week: Record the HTTP error for debugging.
                Debug.WriteLine($"Delete activity failed ({(int)response.StatusCode}): {error}");
                // Work Week: Return a permission-specific error for forbidden or unauthorized deletes.
                return response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized
                    ? ActivityError.PermissionDenied : ActivityError.DBDeletionError;
            }

            // Work Week: Read the JSON list of deleted activity IDs.
            string json = await response.Content.ReadAsStringAsync();
            // Work Week: Deserialize it into activity models.
            var deleted = JsonSerializer.Deserialize<List<ActivityItem>>(json) ?? [];
            // Work Week: Return NotFound when Supabase reports that no rows were deleted.
            return deleted.Count > 0 ? ActivityError.NoError : ActivityError.ActivityNotFound;
        }
        // Work Week: Catch network or parsing errors for delete operations.
        catch (Exception ex)
        {
            // Work Week: Log the failed deletion for later investigation.
            Debug.WriteLine($"Delete activity failed: {ex}");
            // Work Week: Report the deletion failure to the Activities screen.
            return ActivityError.DBDeletionError;
        }
    }

    // Work Week: Convert failed Supabase HTTP responses into useful exception messages.
    private static async Task<string> ReadActivityResponseAsync(HttpResponseMessage response)
    {
        // Work Week: Read the entire response body once for success and error handling.
        string body = await response.Content.ReadAsStringAsync();
        // Work Week: Successful responses can be passed directly to JSON deserialization.
        if (response.IsSuccessStatusCode)
        {
            // Work Week: Return the response body without further processing.
            return body;
        }

        // Work Week: Start with the raw error body as a fallback description.
        string detail = body;
        try
        {
            // Work Week: Attempt to read structured error details from Supabase JSON.
            using var json = JsonDocument.Parse(body);
            // Work Week: Look for the most informative message field available.
            foreach (string field in new[] { "message", "msg", "error_description", "details", "error" })
            {
                // Work Week: Prefer a string message field over the full JSON payload.
                if (json.RootElement.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    // Work Week: Use the extracted field as the error description.
                    detail = value.GetString() ?? body;
                    // Work Week: Stop once a readable error message is found.
                    break;
                }
            }
        }
        // Work Week: Ignore malformed error JSON and use the original response body.
        catch (JsonException) { }

        // Work Week: Throw an error containing the HTTP status and server description.
        throw new InvalidOperationException($"Supabase error {(int)response.StatusCode}: {detail}");
    }

}