using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Supabase.Gotrue;

namespace Client_App;

// NEW: Shared lesson-session API. Teachers use their signed-in Supabase session;
// students use a separate anonymous Supabase Auth session for joining lessons.
public sealed class LessonSessionService
{
    private static readonly HttpClient Http = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly SupabaseService _teacherAuth;
    private readonly Supabase.Client _studentAuth = new(
        SupabaseSettings.ProjectUrl, SupabaseSettings.PublishableKey);
    private readonly SemaphoreSlim _studentLock = new(1, 1);
    private bool _studentInitialized;

    public LessonSessionService(SupabaseService teacherAuth)
    {
        _teacherAuth = teacherAuth;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string path, string accessToken)
    {
        var request = new HttpRequestMessage(
            method, $"{SupabaseSettings.ProjectUrl.TrimEnd('/')}/rest/v1/{path}");
        request.Headers.TryAddWithoutValidation("apikey", SupabaseSettings.PublishableKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private static async Task<T> GetAsync<T>(string route, string accessToken)
    {
        using var request = CreateRequest(HttpMethod.Get, route, accessToken);
        using var response = await Http.SendAsync(request);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
            ?? throw new InvalidOperationException("Supabase returned an empty response.");
    }

    private static async Task<T> RpcAsync<T>(string function, object payload, string accessToken)
    {
        using var request = CreateRequest(HttpMethod.Post, $"rpc/{function}", accessToken);
        request.Content = JsonContent.Create(payload);
        using var response = await Http.SendAsync(request);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
            ?? throw new InvalidOperationException("Supabase returned an empty response.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var text = await response.Content.ReadAsStringAsync();
        string message = $"Supabase error {(int)response.StatusCode}.";
        try
        {
            using var json = JsonDocument.Parse(text);
            if (json.RootElement.TryGetProperty("message", out var error))
            {
                message = error.GetString() ?? message;
            }
        }
        catch (JsonException) { }
        throw new InvalidOperationException(message);
    }

    private Task<string> GetTeacherTokenAsync() => _teacherAuth.GetActivitiesAccessTokenAsync();

    private async Task<string> GetStudentTokenAsync()
    {
        await _studentLock.WaitAsync();
        try
        {
            if (!_studentInitialized)
            {
                await _studentAuth.InitializeAsync();
                _studentInitialized = true;
            }
            if (_studentAuth.Auth.CurrentSession is null)
            {
                await _studentAuth.Auth.SignInAnonymously(new SignInAnonymouslyOptions());
            }

            return _studentAuth.Auth.CurrentSession?.AccessToken
                ?? throw new InvalidOperationException("Unable to start a student session. Enable Supabase anonymous sign-ins.");
        }
        finally
        {
            _studentLock.Release();
        }
    }

    public async Task<LessonSessionInfo> StartLessonAsync(Guid lessonPlanId)
    {
        var list = await RpcAsync<List<LessonSessionInfo>>(
            "start_ape_lesson", new
            {
                p_lesson_plan_id = lessonPlanId
            },
            await GetTeacherTokenAsync());
        return list.FirstOrDefault() ?? throw new InvalidOperationException("Session was not created.");
    }

    public async Task<IReadOnlyList<LessonSessionInfo>> GetSessionsForPlanAsync(Guid lessonPlanId)
    {
        return await GetAsync<List<LessonSessionInfo>>(
            $"lesson_sessions?select=id,join_code,status,started_at&lesson_plan_id=eq.{lessonPlanId:D}&order=created_at.desc",
            await GetTeacherTokenAsync());
    }

    public async Task<LessonSessionInfo> GetSessionAsync(Guid sessionId)
    {
        var list = await GetAsync<List<LessonSessionInfo>>(
            $"lesson_sessions?select=id,join_code,status,started_at&id=eq.{sessionId:D}",
            await GetTeacherTokenAsync());
        return list.FirstOrDefault() ?? throw new InvalidOperationException("Session not found or access denied.");
    }

    public async Task<IReadOnlyList<LessonParticipantInfo>> GetRosterAsync(Guid sessionId)
    {
        return await GetAsync<List<LessonParticipantInfo>>(
            $"lesson_participants?select=display_name,joined_at&session_id=eq.{sessionId:D}&order=joined_at.asc",
            await GetTeacherTokenAsync());
    }

    public async Task CompleteLessonAsync(Guid sessionId)
    {
        await RpcAsync<bool>("complete_ape_lesson", new
        {
            p_session_id = sessionId
        },
            await GetTeacherTokenAsync());
    }

    public async Task<JoinedLessonReceipt> JoinLessonAsync(string code, string displayName)
    {
        var list = await RpcAsync<List<JoinedLessonReceipt>>(
            "join_ape_lesson",
            new
            {
                p_join_code = code.Trim().ToUpperInvariant(),
                p_display_name = displayName.Trim()
            },
            await GetStudentTokenAsync());
        return list.FirstOrDefault() ?? throw new InvalidOperationException("Unable to join lesson.");
    }

    public async Task<JoinedLessonDetails> GetJoinedLessonAsync(Guid sessionId)
    {
        var list = await RpcAsync<List<JoinedLessonDetails>>(
            "get_joined_ape_lesson", new
            {
                p_session_id = sessionId
            },
            await GetStudentTokenAsync());
        return list.FirstOrDefault() ?? throw new InvalidOperationException("Lesson details are unavailable.");
    }

    // NEW: Load the actual lesson-plan fields for a participant who joined.
    // This RPC checks the student belongs to the session before returning data.
    public async Task<JoinedLessonStructureInfo> GetJoinedLessonStructureAsync(Guid sessionId)
    {
        return await RpcAsync<JoinedLessonStructureInfo>(
            "get_ape_joined_lesson_structure", new
            {
                p_session_id = sessionId
            },
            await GetStudentTokenAsync());
    }

    // NEW: Fetch only the activity, drills, and equipment belonging to this joined
    // lesson AND created by the lesson-plan owner. The SQL RPC checks membership.
    public async Task<JoinedTeacherLessonContent> GetJoinedTeacherContentAsync(Guid sessionId)
    {
        return await RpcAsync<JoinedTeacherLessonContent>(
            "get_ape_joined_lesson_content", new
            {
                p_session_id = sessionId
            },
            await GetStudentTokenAsync());
    }

    // The lesson plan already chooses the activity (for example, Basketball).
    // Load only drills linked to that activity, grouped by their subcategory.
    public async Task<IReadOnlyList<LessonDrillOption>> GetLessonDrillOptionsAsync(Guid lessonPlanId)
    {
        return await RpcAsync<List<LessonDrillOption>>(
            "list_ape_lesson_drill_options", new
            {
                p_lesson_plan_id = lessonPlanId
            },
            await GetTeacherTokenAsync());
    }

    // Store the teacher's exact drill selections before sharing the join code.
    public async Task ConfigureSessionDrillsAsync(Guid sessionId, IReadOnlyList<long> drillIds)
    {
        var saved = await RpcAsync<bool>(
            "configure_ape_lesson_drills",
            new
            {
                p_session_id = sessionId,
                p_drill_ids = drillIds.ToArray()
            },
            await GetTeacherTokenAsync());
        if (!saved)
            throw new InvalidOperationException("Could not save the selected drills.");
    }

    public async Task<LessonSessionDrillList> GetTeacherSessionDrillsAsync(Guid sessionId) =>
        await RpcAsync<LessonSessionDrillList>(
            "get_ape_session_drills", new
            {
                p_session_id = sessionId
            },
            await GetTeacherTokenAsync());

    public async Task<LessonSessionDrillList> GetStudentSessionDrillsAsync(Guid sessionId) =>
        await RpcAsync<LessonSessionDrillList>(
            "get_ape_session_drills", new
            {
                p_session_id = sessionId
            },
            await GetStudentTokenAsync());

    // Classroom progress now tracks the selected drills rather than unrelated activities.
    public async Task SetDrillCompletedAsync(Guid sessionId, long drillId, bool completed)
    {
        var saved = await RpcAsync<bool>(
            "set_ape_lesson_drill_completed",
            new
            {
                p_session_id = sessionId,
                p_drill_id = drillId,
                p_completed = completed
            },
            await GetTeacherTokenAsync());
        if (!saved)
            throw new InvalidOperationException("Could not update drill progress.");
    }

    // NEW: Only the signed-in teacher's Activities for the plan's school level.
    public async Task<IReadOnlyList<LessonActivityOption>> GetTeacherActivityOptionsAsync(string schoolLevel)
    {
        return await RpcAsync<List<LessonActivityOption>>(
            "list_ape_teacher_activity_options", new
            {
                p_school_level = schoolLevel
            },
            await GetTeacherTokenAsync());
    }

    // NEW: The teacher chooses the classroom checklist before sharing the join code.
    public async Task ConfigureSessionActivitiesAsync(Guid sessionId, IReadOnlyList<long> activityIds)
    {
        var saved = await RpcAsync<bool>(
            "configure_ape_lesson_activities",
            new
            {
                p_session_id = sessionId,
                p_activity_ids = activityIds.ToArray()
            },
            await GetTeacherTokenAsync());
        if (!saved)
            throw new InvalidOperationException("Could not save the lesson activity checklist.");
    }

    // NEW: Same lesson outline, different authenticated roles for teacher/student.
    public async Task<LessonSessionActivityList> GetTeacherSessionActivitiesAsync(Guid sessionId)
    {
        return await RpcAsync<LessonSessionActivityList>(
            "get_ape_session_activities", new
            {
                p_session_id = sessionId
            },
            await GetTeacherTokenAsync());
    }

    public async Task<LessonSessionActivityList> GetStudentSessionActivitiesAsync(Guid sessionId)
    {
        return await RpcAsync<LessonSessionActivityList>(
            "get_ape_session_activities", new
            {
                p_session_id = sessionId
            },
            await GetStudentTokenAsync());
    }

    // NEW: Completion is teacher-controlled and shared with every enrolled student.
    public async Task SetActivityCompletedAsync(Guid sessionId, long activityId, bool completed)
    {
        var saved = await RpcAsync<bool>(
            "set_ape_lesson_activity_completed",
            new
            {
                p_session_id = sessionId,
                p_activity_id = activityId,
                p_completed = completed
            },
            await GetTeacherTokenAsync());
        if (!saved)
            throw new InvalidOperationException("Could not update activity progress.");
    }
}

public sealed class LessonSessionInfo
{
    [JsonPropertyName("id")]
    public Guid Id
    {
        get; set;
    }
    [JsonPropertyName("join_code")] public string JoinCode { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "";
    [JsonPropertyName("started_at")]
    public DateTimeOffset? StartedAt
    {
        get; set;
    }
}

public sealed class LessonParticipantInfo
{
    [JsonPropertyName("display_name")] public string DisplayName { get; set; } = "";
    [JsonPropertyName("joined_at")]
    public DateTimeOffset JoinedAt
    {
        get; set;
    }
}

public sealed class JoinedLessonReceipt
{
    [JsonPropertyName("session_id")]
    public Guid SessionId
    {
        get; set;
    }
    [JsonPropertyName("lesson_title")] public string LessonTitle { get; set; } = "";
}

public sealed class JoinedLessonDetails
{
    [JsonPropertyName("lesson_title")] public string LessonTitle { get; set; } = "";
    [JsonPropertyName("school_level")] public string SchoolLevel { get; set; } = "";
    [JsonPropertyName("activity")] public string Activity { get; set; } = "";
    [JsonPropertyName("objectives")] public string Objectives { get; set; } = "";
    [JsonPropertyName("duration_minutes")]
    public int DurationMinutes
    {
        get; set;
    }
    [JsonPropertyName("image_url")]
    public string? ImageUrl
    {
        get; set;
    }
    [JsonPropertyName("gif_url")]
    public string? GifUrl
    {
        get; set;
    }
    [JsonPropertyName("session_status")] public string SessionStatus { get; set; } = "";
}

// NEW: The complete plan outline returned only to enrolled students.
// Dates are strings because Supabase sends scheduled_date as an ISO date value.
public sealed class JoinedLessonStructureInfo
{
    [JsonPropertyName("lesson_title")] public string LessonTitle { get; set; } = "";
    [JsonPropertyName("school_level")] public string SchoolLevel { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("grade_level")] public string GradeLevel { get; set; } = "";
    [JsonPropertyName("scheduled_date")]
    public string? ScheduledDate
    {
        get; set;
    }
    [JsonPropertyName("activity")] public string Activity { get; set; } = "";
    [JsonPropertyName("objectives")] public string Objectives { get; set; } = "";
    [JsonPropertyName("duration_minutes")]
    public int DurationMinutes
    {
        get; set;
    }
    [JsonPropertyName("session_status")] public string SessionStatus { get; set; } = "";
}

// NEW: These objects represent the lesson-scoped, teacher-authored RPC result.
// Do not load the global student activity catalog into a joined lesson.
public sealed class JoinedTeacherLessonContent
{
    [JsonPropertyName("activity")]
    public JoinedActivityInfo? Activity
    {
        get; set;
    }
    [JsonPropertyName("drills")] public List<JoinedDrillInfo> Drills { get; set; } = [];
    [JsonPropertyName("equipment")] public List<JoinedEquipmentInfo> Equipment { get; set; } = [];
}

public sealed class JoinedActivityInfo
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
}

public sealed class JoinedDrillInfo
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
    [JsonPropertyName("image_url")]
    public string? ImageUrl
    {
        get; set;
    }
    [JsonPropertyName("video_url")]
    public string? VideoUrl
    {
        get; set;
    }
    [JsonPropertyName("steps")] public List<string> Steps { get; set; } = [];
}

public sealed class JoinedEquipmentInfo
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
    [JsonPropertyName("image_url")]
    public string? ImageUrl
    {
        get; set;
    }
    [JsonPropertyName("steps")]
    public string? Steps
    {
        get; set;
    }
}

// NEW: Teacher-created activity options shown before starting a classroom session.
public sealed class LessonActivityOption
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
    // The original activity was saved before creator tracking existed.
    [JsonPropertyName("is_legacy")]
    public bool IsLegacy
    {
        get; set;
    }
}

// NEW: Ordered activity checklist and classroom-wide completion state.
public sealed class LessonSessionActivityList
{
    [JsonPropertyName("activities")] public List<LessonSessionActivityInfo> Activities { get; set; } = [];
}

public sealed class LessonSessionActivityInfo
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
    [JsonPropertyName("position")]
    public int Position
    {
        get; set;
    }
    [JsonPropertyName("completed")]
    public bool Completed
    {
        get; set;
    }
    [JsonPropertyName("completed_at")]
    public DateTimeOffset? CompletedAt
    {
        get; set;
    }
    [JsonPropertyName("drills")] public List<JoinedDrillInfo> Drills { get; set; } = [];
    [JsonPropertyName("equipment")] public List<JoinedEquipmentInfo> Equipment { get; set; } = [];
}

// Drill options are scoped to the activity selected in the lesson plan.
public sealed class LessonDrillOption
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("subcategory_name")]
    public string? SubcategoryName
    {
        get; set;
    }
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
}

// Teacher-selected drills and classroom-wide completion status.
public sealed class LessonSessionDrillList
{
    [JsonPropertyName("activity")] public string Activity { get; set; } = "";
    [JsonPropertyName("drills")] public List<LessonSessionDrillInfo> Drills { get; set; } = [];
}

public sealed class LessonSessionDrillInfo
{
    [JsonPropertyName("id")]
    public long Id
    {
        get; set;
    }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("subcategory_name")]
    public string? SubcategoryName
    {
        get; set;
    }
    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }
    [JsonPropertyName("steps")] public List<string> Steps { get; set; } = [];
    [JsonPropertyName("image_url")]
    public string? ImageUrl
    {
        get; set;
    }
    [JsonPropertyName("video_url")]
    public string? VideoUrl
    {
        get; set;
    }
    [JsonPropertyName("position")]
    public int Position
    {
        get; set;
    }
    [JsonPropertyName("completed")]
    public bool Completed
    {
        get; set;
    }
    [JsonPropertyName("completed_at")]
    public DateTimeOffset? CompletedAt
    {
        get; set;
    }
}
