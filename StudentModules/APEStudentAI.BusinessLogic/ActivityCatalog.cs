using APEStudentAI.BusinessLogic.Models;

namespace APEStudentAI.BusinessLogic;

public static class ActivityCatalog
{
    public static IReadOnlyList<Activity> DefaultActivities
    {
        get;
    } =
    [
        new(1, "Modified Basketball", "Practice dribbling, passing, and shooting with options for every student.", "Modified basketball, cones, and a lowered target", "Beginner", [
            "Stationary dribble",
            "Seated ball control",
            "Close-range shooting",
            "Partner passing"
        ]),
        new(2, "Target Soccer", "Aim, pass, and move using accessible targets and a comfortable pace.", "Soccer ball, cones, and visual targets", "Beginner", [
            "Target passing",
            "Cone dribble",
            "Seated foot taps",
            "Partner pass and stop"
        ]),
        new(3, "Softball Skills", "Build throwing, catching, and striking confidence with soft equipment.", "Softball, batting tee, and large target", "Beginner", [
            "Underhand toss",
            "Target throw",
            "Balloon catch",
            "Tee striking"
        ]),
        new(4, "Fitness Circuit", "Rotate through strength, balance, and movement stations at an individual pace.", "Cones, floor markers, and light equipment", "Beginner", [
            "Cone walk",
            "Balance hold",
            "Reach and stretch",
            "Move-and-rest circuit"
        ]),
        new(5, "Cooperative Games", "Work together through inclusive movement challenges and team activities.", "Scarves, cones, and soft balls", "Beginner", [
            "Partner mirror movements",
            "Team treasure carry",
            "Group target challenge",
            "Pass-and-follow"
        ])
    ];

    public static IReadOnlyList<string> GetDrills(string activityName) =>
        DefaultActivities.FirstOrDefault(activity =>
            string.Equals(activity.Name, activityName, StringComparison.OrdinalIgnoreCase))?.Drills
        ?? ["Choose a comfortable starting position", "Practice with adapted equipment", "Repeat at your own pace", "Celebrate progress"];
}
