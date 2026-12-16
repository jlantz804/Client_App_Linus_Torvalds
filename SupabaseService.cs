using Client_App.Models;
using System.Net.Http.Json;

namespace Client_App;

public static class SupabaseSettings
{
    public const string ProjectUrl = "https://dsczwqvcbapcnparudmg.supabase.co";
    public const string PublishableKey = "sb_publishable_pyIuG5PYJ7M-wle-Al6pWg_Zk2UzhNn";
}

public sealed class SupabaseService
{
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private readonly Supabase.Client _client = new(
        SupabaseSettings.ProjectUrl,
        SupabaseSettings.PublishableKey);
    private HttpClient _equipmentHttp = new HttpClient();
    private bool _initialized;
    public Supabase.Client Client => _client;
    public string? CurrentUserId => _client.Auth.CurrentSession?.User?.Id;

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        await _initializationLock.WaitAsync();
        try
        {
            if (!_initialized)
            {
                await _client.InitializeAsync();
                _initialized = true;
            }
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public async Task<bool> SignInAsync(string email, string password)
    {
        await InitializeAsync();
        var session = await Client.Auth.SignInWithPassword(email.Trim(), password);
        return !string.IsNullOrWhiteSpace(session?.User?.Id);
    }

    public async Task SignOutAsync()
    {
        await InitializeAsync();
        await Client.Auth.SignOut();
    }

    public async Task DeleteAccountDataAsync()
    {
        await InitializeAsync();
        var userId = CurrentUserId
            ?? throw new InvalidOperationException("Sign in before deleting account data.");
        var accessToken = await GetActivitiesAccessTokenAsync();

        await DeleteUserRowsAsync("lesson_plans", "created_by", userId, accessToken);
        await DeleteUserRowsAsync("drills", "created_by", userId, accessToken);
        await DeleteUserRowsAsync("users", "uid", userId, accessToken);

        await Client.Auth.SignOut(Supabase.Gotrue.Constants.SignOutScope.Local);
    }

    private async Task DeleteUserRowsAsync(string table, string ownerColumn, string userId, string accessToken)
    {
        var url = $"{SupabaseSettings.ProjectUrl.TrimEnd('/')}/rest/v1/{table}?{ownerColumn}=eq.{Uri.EscapeDataString(userId)}";
        using var request = new HttpRequestMessage(HttpMethod.Delete, url);
        request.Headers.TryAddWithoutValidation("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.TryAddWithoutValidation("Prefer", "return=minimal");

        using var response = await _equipmentHttp.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException("Account data deletion failed.");
        }
    }

    public async Task<bool> CreateAccountAsync(string email, string name, string password)
    {
        await InitializeAsync();
        var options = new Supabase.Gotrue.SignUpOptions
        {
            Data = new Dictionary<string, object>
            {
                ["name"] = name.Trim()
            }
        };
        var session = await Client.Auth.SignUp(email.Trim(), password, options);
        return !string.IsNullOrWhiteSpace(session?.User?.Id);
    }

    public async Task<string> UploadLessonMediaAsync(
        Stream mediaStream,
        string extension,
        string contentType)
    {
        await InitializeAsync();
        var token = await GetActivitiesAccessTokenAsync();
        var userId = CurrentUserId
            ?? throw new InvalidOperationException("Sign in before uploading lesson media.");
        var objectPath = $"{userId}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var encodedPath = string.Join("/", objectPath.Split('/').Select(Uri.EscapeDataString));
        var url = $"{SupabaseSettings.ProjectUrl.TrimEnd('/')}/storage/v1/object/lesson-media/{encodedPath}";

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("x-upsert", "false");
        request.Content = new StreamContent(mediaStream);
        request.Content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse(contentType);

        using var response = await _equipmentHttp.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException("Media upload failed.");
        }

        return $"{SupabaseSettings.ProjectUrl.TrimEnd('/')}/storage/v1/object/public/lesson-media/{encodedPath}";
    }

    public async Task DeleteLessonMediaAsync(string publicUrl)
    {
        await InitializeAsync();
        var token = await GetActivitiesAccessTokenAsync();
        var baseUri = new Uri(SupabaseSettings.ProjectUrl);
        var prefix = "/storage/v1/object/public/lesson-media/";
        if (!Uri.TryCreate(publicUrl, UriKind.Absolute, out var mediaUri) ||
            mediaUri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(mediaUri.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase) ||
            !mediaUri.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal))
        {
            return;
        }

        var objectPath = Uri.UnescapeDataString(mediaUri.AbsolutePath[prefix.Length..]);
        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            $"{SupabaseSettings.ProjectUrl.TrimEnd('/')}/storage/v1/object/lesson-media");
        request.Headers.TryAddWithoutValidation("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new
        {
            prefixes = new[] { objectPath }
        });

        using var response = await _equipmentHttp.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException("Media cleanup failed.");
        }
    }

    public async Task<bool> IsCurrentUserAdminAsync()
    {
        var userId = CurrentUserId;
        if (string.IsNullOrWhiteSpace(userId))
        {
            return false;
        }

        var response = await Client.From<UserProfile>().Get();
        return response.Models.Any(profile => profile.Uid == userId && profile.IsAdmin);
    }

    public async Task<string> GetActivitiesAccessTokenAsync()
    {
        await InitializeAsync();
        return _client.Auth.CurrentSession?.AccessToken
            ?? throw new InvalidOperationException("Sign in before accessing this feature.");
    }

    //Methods for EquipmentModifications - ALEX
    public async Task<List<ActivityItem>?> GetEquipmentActivitiesAsync()
    {
        string token = await GetActivitiesAccessTokenAsync();

        string url = SupabaseSettings.ProjectUrl
            + "/rest/v1/activities?select=id,name&order=name.asc";

        using HttpRequestMessage request =
            new HttpRequestMessage(HttpMethod.Get, url);

        request.Headers.Add("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Add("Authorization", "Bearer " + token);

        using HttpResponseMessage response =
            await _equipmentHttp.SendAsync(request);

        return await response.Content
            .ReadFromJsonAsync<List<ActivityItem>>();
    }

    public async Task AddEquipmentModificationAsync(
        EquipmentModification modification)
    {
        string token = await GetActivitiesAccessTokenAsync();

        string url = SupabaseSettings.ProjectUrl
            + "/rest/v1/equipment_modifications";

        using HttpRequestMessage request =
            new HttpRequestMessage(HttpMethod.Post, url);

        request.Headers.Add("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Add("Authorization", "Bearer " + token);
        request.Headers.Add("Prefer", "return=minimal");

        request.Content = JsonContent.Create(modification);

        using HttpResponseMessage response =
            await _equipmentHttp.SendAsync(request);
    }
    // DrillsPage Methods - Gavin
    private async Task<HttpResponseMessage> SendRestAsync(HttpMethod method, string path, object? body = null)
    {
        string token = await GetActivitiesAccessTokenAsync();

        using var request = new HttpRequestMessage(method, SupabaseSettings.ProjectUrl + "/rest/v1/" + path);
        request.Headers.Add("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Add("Authorization", "Bearer " + token);
        if (method != HttpMethod.Get)
        {
            request.Headers.Add("Prefer", "return=minimal");
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }


        var response = await _equipmentHttp.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            string error = await response.Content.ReadAsStringAsync();
            int status = (int)response.StatusCode;
            response.Dispose();
            throw new HttpRequestException($"Supabase error {status}: {error}");
        }
        return response;
    }

    public async Task<List<ActivityItem>> GetAllActivitiesAsync()
    {
        using var response = await SendRestAsync(HttpMethod.Get,
            "activities?select=id,category_id,name&order=name.asc");
        return await response.Content.ReadFromJsonAsync<List<ActivityItem>>() ?? [];
    }


    public async Task<List<Drill>> GetDrillsAsync()
    {
        using var response = await SendRestAsync(HttpMethod.Get, "drills?select=*&order=drillid.asc");
        var drills = await response.Content.ReadFromJsonAsync<List<Drill>>() ?? [];


        var activities = (await GetAllActivitiesAsync()).ToDictionary(a => a.Id);
        foreach (var drill in drills)
        {
            if (drill.ActivityId is long id && activities.TryGetValue(id, out var activity))
            {
                drill.ActivityName = activity.Name;
                drill.CategoryId = activity.CategoryId;
            }
            else
            {
                drill.ActivityName = "No activity";
            }
        }
        return drills;
    }


    // Gavin: Drills create, update, and delete operations.
    public async Task AddDrillAsync(Drill drill)
    {
        // The database generates drillid.
        using var response = await SendRestAsync(HttpMethod.Post, "drills", new
        {
            activity_id = drill.ActivityId,
            name = drill.Name,
            description = drill.Description,
            image_url = drill.ImageUrl,
            video_url = drill.VideoUrl,
            steps = drill.Steps
        });
    }

    public async Task UpdateDrillAsync(Drill drill)
    {
        using var response = await SendRestAsync(HttpMethod.Patch,
            $"drills?drillid=eq.{drill.DrillId}", new
            {
                activity_id = drill.ActivityId,
                name = drill.Name,
                description = drill.Description,
                image_url = drill.ImageUrl,
                video_url = drill.VideoUrl,
                steps = drill.Steps
            });
    }

    public async Task DeleteDrillAsync(long drillId)
    {
        using var response = await SendRestAsync(HttpMethod.Delete,
            $"drills?drillid=eq.{drillId}");
    }

}
