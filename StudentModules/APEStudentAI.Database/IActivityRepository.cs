using APEStudentAI.Database.Models;

namespace APEStudentAI.Database;

public interface IActivityRepository
{
    Task<IReadOnlyList<ActivityRecord>> GetActivitiesAsync(CancellationToken cancellationToken = default);
    Task<ActivityRecord?> GetActivityAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ActivityCategoryRecord>> GetActivityCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DrillRecord>> GetDrillsAsync(int activityId, CancellationToken cancellationToken = default);
    Task<DrillRecord?> GetDrillAsync(int drillId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EquipmentActivityNameRecord>> GetEquipmentActivityNamesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EquipmentModificationRecord>> GetEquipmentModificationsAsync(int? activityId = null, CancellationToken cancellationToken = default);
}
