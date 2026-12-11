namespace APEStudentAI.BusinessLogic.Models;

public sealed record EquipmentModification(
    int Id,
    int ActivityId,
    string Name,
    string? ImageUrl,
    string? Description,
    IReadOnlyList<string> Steps);
