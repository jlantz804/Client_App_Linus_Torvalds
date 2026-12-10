using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;
using System.Diagnostics;
using System.Text.Json.Serialization;

namespace Client_App.Models;

[Table("activities_subcategories")]
public sealed class ActivityItemSubcategory : BaseModel
{
    [PrimaryKey("id", false)]
    [JsonPropertyName("id")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Id
    {
        get; set;
    }

    [JsonPropertyName("activity_id")]
    public long ActivityId
    {
        get; set;
    }

    [JsonIgnore]
    public string ActivityName { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description
    {
        get; set;
    }

    public ActivityItemSubcategory ()
    {
    }
    
    public ActivityItemSubcategory(long activityId, string activityName, string name)
    {
        ActivityId = activityId;
        ActivityName = activityName;
        Name = name;
    }
}