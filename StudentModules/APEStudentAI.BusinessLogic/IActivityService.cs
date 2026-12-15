using APEStudentAI.BusinessLogic.Models;

namespace APEStudentAI.BusinessLogic;

public interface IActivityService
{
    Task<IReadOnlyList<Activity>> GetActivitiesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Activity>> GetActivitiesAsync(string schoolLevel, CancellationToken cancellationToken = default);
    Task<Activity?> GetActivityAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Drill>> GetDrillsAsync(int activityId, CancellationToken cancellationToken = default);
    Task<Drill?> GetDrillAsync(int drillId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EquipmentModificationActivity>> GetEquipmentModificationActivitiesAsync(string schoolLevel, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EquipmentModification>> GetEquipmentModificationsAsync(int activityId, string schoolLevel, CancellationToken cancellationToken = default);
}
