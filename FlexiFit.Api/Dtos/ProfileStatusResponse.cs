namespace FlexiFit.Api.Dtos
{
    public class ProfileStatusResponse
    {
        public string FirebaseUid { get; set; } = string.Empty;
        public bool IsProfileCompleted { get; set; }
    }
    public class DashboardResponseDto
    {
        public string Name { get; set; } = "";
        public string UserName { get; set; } = "";
        public string UserAvatar { get; set; } = "";
        public string? FitnessLevel { get; set; }
        public string? Goal { get; set; }
        public BmiDataDto? BmiData { get; set; }
        public NutritionDataDto? Nutrition { get; set; }

        // Para sa "Upcoming Workout" section
        public List<WorkoutExerciseDto>? UpcomingWorkouts { get; set; }

        // Ginawang List of Groups para gumana ang Spinner sa Android!
        public List<MealGroupDto>? TodayMeals { get; set; }
    }

    public class BmiDataDto
    {
        public decimal Value { get; set; }
        public string? Status { get; set; }
    }

    public class NutritionDataDto
    {
        public int? TargetCalories { get; set; }
        public int? Intake { get; set; }           // may be null if no daily log
        public decimal Burned { get; set; }         // always 0 until logs exist
        public int? NetCalories { get; set; }      // may be null if no daily log
        public int? Remaining { get; set; }        // may be null if no daily log
        public int WaterGlasses { get; set; }      // 0 initially
        public int? WaterTarget { get; set; }      // can be set later
    }
}