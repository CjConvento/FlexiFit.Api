namespace FlexiFit.Api.Dtos;

/// <summary>
/// Response item para sa GET /api/workout/admin/tutorials.
/// Pumapalit sa anonymous `new { WorkoutId, WorkoutName, VideoUrl }` projection.
/// </summary>
public class WorkoutTutorialDto
{
    public int WorkoutId { get; set; }
    public string WorkoutName { get; set; } = string.Empty;
    public string? VideoUrl { get; set; }
}
