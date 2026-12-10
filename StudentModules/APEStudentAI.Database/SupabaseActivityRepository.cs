using APEStudentAI.Database.Models;
using Supabase;
using Supabase.Gotrue;
using SupabaseClient = Supabase.Client;

namespace APEStudentAI.Database;

public sealed class SupabaseActivityRepository : IActivityRepository
{
    private readonly SupabaseClient _client;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private bool _initialized;

    public SupabaseActivityRepository(string url, string anonKey)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(anonKey))
            throw new InvalidOperationException("Configure Supabase URL and anon key before using the database layer.");

        _client = new SupabaseClient(url, anonKey);
    }

    private async Task EnsureInitializedAsync()
    {
        await _initializationLock.WaitAsync();
        try
        {
            if (!_initialized)
            {
                await _client.InitializeAsync();

                // The mobile app has no email/password login yet. An anonymous
                // Supabase session is still required when RLS policies use
                // auth.uid() or authenticated/anon role checks.
                if (_client.Auth.CurrentSession is null)
                    await _client.Auth.SignInAnonymously(new SignInAnonymouslyOptions());

                _initialized = true;
            }
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    public async Task<IReadOnlyList<ActivityRecord>> GetActivitiesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var response = await _client.From<ActivityRecord>().Get();
        return response.Models;
    }

    public async Task<ActivityRecord?> GetActivityAsync(int id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var response = await _client.From<ActivityRecord>().Where(activity => activity.Id == id).Get();
        return response.Models.FirstOrDefault();
    }

    public async Task<IReadOnlyList<ActivityCategoryRecord>> GetActivityCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var response = await _client.From<ActivityCategoryRecord>().Get();
        return response.Models;
    }

    public async Task<IReadOnlyList<DrillRecord>> GetDrillsAsync(int activityId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var response = await _client.From<DrillRecord>()
            .Where(drill => drill.ActivityId == activityId)
            .Get();
        return response.Models;
    }

    public async Task<DrillRecord?> GetDrillAsync(int drillId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var response = await _client.From<DrillRecord>()
            .Where(drill => drill.DrillId == drillId)
            .Get();
        return response.Models.FirstOrDefault();
    }

    public async Task<IReadOnlyList<EquipmentActivityNameRecord>> GetEquipmentActivityNamesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var response = await _client.From<EquipmentActivityNameRecord>().Get(cancellationToken);
        return response.Models;
    }

    public async Task<IReadOnlyList<EquipmentModificationRecord>> GetEquipmentModificationsAsync(
        int? activityId = null, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync();
        var table = _client.From<EquipmentModificationRecord>();
        var response = activityId is int id
            ? await table.Where(modification => modification.ActivityId == id).Get(cancellationToken)
            : await table.Get(cancellationToken);
        return response.Models;
    }
}
