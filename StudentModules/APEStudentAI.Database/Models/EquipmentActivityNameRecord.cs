using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace APEStudentAI.Database.Models;

[Table("equipment_activity_names")]
public sealed class EquipmentActivityNameRecord : BaseModel
{
    [PrimaryKey("activity_id", false)]
    public int ActivityId
    {
        get; set;
    }

    [Column("name")]
    public string Name { get; set; } = string.Empty;
}
