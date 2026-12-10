namespace APEStudentAI.BusinessLogic.Models;

public sealed record Activity(
    int Id,
    string Name,
    string? Description,
    string Equipment = "",
    string Difficulty = "",
    IReadOnlyList<string>? Drills = null);
