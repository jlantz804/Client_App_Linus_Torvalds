namespace APEStudentAI.App;

// UI state only. Never treat this flag as authorization for editing data.
public static class StudentModeSession
{
    public static bool IsTeacherPreview
    {
        get; set;
    }
}
