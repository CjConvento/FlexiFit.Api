namespace FlexiFit.Api.Dtos
{
    public class BootstrapResponse
    {
        public bool ProfileComplete { get; set; }
        public int? UserId { get; set; }

        // Ito yung status summary para sa dashboard preview
        public BootstrapStatusDto? Status { get; set; }

        public BootstrapProfileSnapshotDto? ExistingProfile { get; set; }
    }

    public class BootstrapStatusDto
    {
        public string Code { get; set; } = "NEW"; // e.g., "ACTIVE", "INCOMPLETE"
        public bool HasActiveProgram { get; set; }
        public ActiveSessionDto? CurrentWorkoutSession { get; set; }
    }

    public class ActiveSessionDto
    {
        public int SessionId { get; set; }
        public int WorkoutDay { get; set; }
        public string Status { get; set; } = "PENDING";
        public int ExerciseCount { get; set; }
    }

    /// <summary>
    /// Snapshot ng saved onboarding data para sa "continue where you left off" flow.
    /// Pinagmumulan: usr_user_profiles + usr_user_onboarding_details.
    /// </summary>
    public class BootstrapProfileSnapshotDto
    {
        public string? Name { get; set; }
        public string? Username { get; set; }
        public string? AvatarUrl { get; set; }
        public string? Gender { get; set; }
        public string? FitnessLevel { get; set; }
        public string? ActivityLevel { get; set; }
        public string? Goal { get; set; }
        public string? DietType { get; set; }
    }
}