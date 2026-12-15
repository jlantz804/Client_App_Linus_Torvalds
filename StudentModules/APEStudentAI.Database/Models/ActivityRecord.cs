using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace APEStudentAI.Database.Models;

[Table("activities")]
public sealed class ActivityRecord : BaseModel
{
    [PrimaryKey("id", false)]
    public int Id
    {
        get; set;
    }

    [Column("category_id")]
    public int CategoryId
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
}
