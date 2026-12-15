using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace APEStudentAI.Database.Models;

[Table("drills")]
public sealed class DrillRecord : BaseModel
{
    [PrimaryKey("drillid", false)]
    public int DrillId
    {
        get; set;
    }

    [Column("activity_id")]
    public int ActivityId
    {
        get; set;
    }

    [Column("name")]
    public string Name { get; set; } = string.Empty;

    [Column("description")]
    public string? Description
    {
        get; set;
    }

    [Column("image_url")]
    public string? ImageUrl
    {
        get; set;
    }

    [Column("video_url")]
    public string? VideoUrl
    {
        get; set;
    }

    [Column("steps")]
    public string[] Steps { get; set; } = [];

    [Column("locked")]
    public bool Locked
    {
        get; set;
    }
}
