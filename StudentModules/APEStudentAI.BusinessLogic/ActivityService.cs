using System.Text.RegularExpressions;
using APEStudentAI.BusinessLogic.Models;
using APEStudentAI.Database;
using APEStudentAI.Database.Models;

namespace APEStudentAI.BusinessLogic;

public sealed class ActivityService(IActivityRepository repository) : IActivityService
{
    public async Task<IReadOnlyList<Activity>> GetActivitiesAsync(CancellationToken cancellationToken = default)
    {
        var records = await repository.GetActivitiesAsync(cancellationToken);
        return records.Select(ToDomain).ToList();
    }

    public async Task<IReadOnlyList<Activity>> GetActivitiesAsync(string schoolLevel, CancellationToken cancellationToken = default)
    {
        var level = schoolLevel switch
        {
            "Elementary School" => "elementary",
            "Middle School" => "middle",
            "High School" => "high",
            _ => schoolLevel.Trim().ToLowerInvariant()
        };
        var categories = await repository.GetActivityCategoriesAsync(cancellationToken);
        if (categories.Count == 0)
            throw new InvalidOperationException("Supabase returned no activity categories for this client. The app is unauthenticated, so the database must allow read access for the anon role (or the app must use a signed-in account).");

        var categoryIds = categories
            .Where(category => string.Equals(category.SchoolLevel, level, StringComparison.OrdinalIgnoreCase))
            .Select(category => category.Id)
            .ToHashSet();
        if (categoryIds.Count == 0)
            throw new InvalidOperationException($"No activity categories matched school level '{level}'. Available levels: {string.Join(", ", categories.Select(category => category.SchoolLevel).Distinct())}.");

        var activities = await repository.GetActivitiesAsync(cancellationToken);
        var matchingActivities = activities
            .Where(activity => categoryIds.Contains(activity.CategoryId))
            .Select(ToDomain)
            .OrderBy(activity => activity.Name)
            .ToList();
        if (matchingActivities.Count == 0)
            throw new InvalidOperationException($"Supabase returned no activities for school level '{level}' (category IDs: {string.Join(", ", categoryIds)}).");

        return matchingActivities;
    }

    public async Task<Activity?> GetActivityAsync(int id, CancellationToken cancellationToken = default)
    {
        var record = await repository.GetActivityAsync(id, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<Drill>> GetDrillsAsync(int activityId, CancellationToken cancellationToken = default)
    {
        var records = await repository.GetDrillsAsync(activityId, cancellationToken);
        return records.Select(ToDomain).OrderBy(drill => drill.Name).ToList();
    }

    public async Task<Drill?> GetDrillAsync(int drillId, CancellationToken cancellationToken = default)
    {
        var record = await repository.GetDrillAsync(drillId, cancellationToken);
        return record is null ? null : ToDomain(record);
    }

    public async Task<IReadOnlyList<EquipmentModificationActivity>> GetEquipmentModificationActivitiesAsync(string schoolLevel, CancellationToken cancellationToken = default)
    {
        var modifications = await repository.GetEquipmentModificationsAsync(cancellationToken: cancellationToken);
        if (modifications.Count == 0)
            return [];

        var activityNames = await repository.GetEquipmentActivityNamesAsync(cancellationToken);
        return modifications
            .Where(modification => modification.SchoolLevels.Contains(schoolLevel))
            .OrderBy(modification => modification.Name)
            .GroupBy(modification => modification.ActivityId)
            .Join(activityNames, group => group.Key, activity => activity.ActivityId,
                (group, activity) => new EquipmentModificationActivity(
                    activity.ActivityId,
                    activity.Name,
                    string.Join(" · ", group.Select(modification => modification.Name)),
                    group.Select(modification => modification.ImageUrl).FirstOrDefault(url => !string.IsNullOrWhiteSpace(url))))
            .OrderBy(activity => activity.Name)
            .ToArray();
    }

    public async Task<IReadOnlyList<EquipmentModification>> GetEquipmentModificationsAsync(int activityId, string schoolLevel, CancellationToken cancellationToken = default)
    {
        var records = await repository.GetEquipmentModificationsAsync(activityId, cancellationToken);
        return records.Where(modification => modification.SchoolLevels.Contains(schoolLevel))
            .Select(ToDomain).OrderBy(modification => modification.Name).ToArray();
    }

    private static Activity ToDomain(ActivityRecord record) =>
        new(record.Id, record.Name, record.Description);

    private static Drill ToDomain(DrillRecord record) =>
        new(record.DrillId, record.ActivityId, record.Name, record.Description, record.ImageUrl, record.VideoUrl, record.Steps, record.Locked);

    private static EquipmentModification ToDomain(EquipmentModificationRecord record) =>
        new(record.Id, record.ActivityId, record.Name, record.ImageUrl, record.Description, ParseEquipmentSteps(record.Steps));

    private static IReadOnlyList<string> ParseEquipmentSteps(string? steps) =>
        string.IsNullOrWhiteSpace(steps)
            ? []
            : Regex.Split(steps.Trim(), @"(?:^|\s+)\d+\.\s+|\r?\n")
                .Select(step => step.Trim())
                .Where(step => step.Length > 0)
                .ToArray();
}
