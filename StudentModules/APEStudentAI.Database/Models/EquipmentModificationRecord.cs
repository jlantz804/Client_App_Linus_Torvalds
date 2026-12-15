using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace APEStudentAI.Database.Models;

[Table("equipment_modifications")]
public sealed class EquipmentModificationRecord : BaseModel
{
    [PrimaryKey("id", false)]
    public int Id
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

    [Column("image")]
    public string? ImageUrl
    {
        get; set;
    }

    [Column("description")]
    public string? Description
    {
        get; set;
    }

    [Column("steps")]
    public string? Steps
    {
        get; set;
    }

    [Column("school_levels")]
    public List<string> SchoolLevels { get; set; } = new();
}
