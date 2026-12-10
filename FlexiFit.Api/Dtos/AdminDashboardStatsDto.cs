namespace FlexiFit.Api.Dtos;

/// <summary>
/// Response para sa GET /api/admin/dashboard-stats.
/// Pumapalit sa anonymous `new { TotalUsers, TotalWorkouts, TotalFoods }`.
/// </summary>
public class AdminDashboardStatsDto
{
    public int TotalUsers { get; set; }
    public int TotalWorkouts { get; set; }
    public int TotalFoods { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}
