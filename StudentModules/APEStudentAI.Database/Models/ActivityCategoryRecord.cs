using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace APEStudentAI.Database.Models;

[Table("activity_categories")]
public sealed class ActivityCategoryRecord : BaseModel
{
    [PrimaryKey("id", false)]
    public int Id
    {
        get; set;
    }

    [Column("school_level")]
    public string SchoolLevel { get; set; } = string.Empty;

    [Column("name")]
    public string Name { get; set; } = string.Empty;
}
