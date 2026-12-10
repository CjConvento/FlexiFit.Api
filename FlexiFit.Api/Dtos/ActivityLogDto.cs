namespace FlexiFit.Api.Dtos
{
    public class ActivityLogDto
    {
        public int user_id { get; set; }
        public string username { get; set; } = "";
        public string email { get; set; } = "";
        public string activity_type { get; set; } = "";
        public DateTime activity_date { get; set; }
        public string details { get; set; } = "";
    }

    public class UserActivityLogDto
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string ActivityType { get; set; } = string.Empty;
        public DateTime ActivityDate { get; set; }
        public string Details { get; set; } = string.Empty;
    }
}