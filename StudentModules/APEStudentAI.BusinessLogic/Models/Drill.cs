namespace APEStudentAI.BusinessLogic.Models;

public sealed record Drill(
    int Id,
    int ActivityId,
    string Name,
    string? Description,
    string? ImageUrl,
    string? VideoUrl,
    IReadOnlyList<string> Steps,
    bool Locked);
