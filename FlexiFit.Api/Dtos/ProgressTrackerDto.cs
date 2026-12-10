namespace FlexiFit.Api.Dtos
{
    public class ProgressTrackerDto
    {
        // Weight Metrics
        public decimal CurrentWeight { get; set; }
        public decimal WeightChange { get; set; }
        public List<ChartEntryDto> WeightHistory { get; set; } = new();

        // Workout Metrics
        public int CurrentStreak { get; set; }
        public string ComplianceSessions { get; set; } = "";
        public int TotalWorkoutDays { get; set; }           // Total scheduled workout days
        public int CompletedWorkoutDays { get; set; }       // Total actually completed
        public decimal WorkoutCompletionRate { get; set; }   // Percentage (0-100)

        // Nutrition Metrics
        public int MealsCompleted { get; set; }
        public int TotalMeals { get; set; }
        public decimal AvgWaterIntake { get; set; }

        // Advanced Nutrition Stats (Averages over the period)
        public decimal AverageTargetCalories { get; set; }   // Includes Base + Burn
        public decimal AverageConsumedCalories { get; set; }
        public decimal AverageBurnedCalories { get; set; }
        public decimal AverageNetCalories { get; set; }      // Consumed - Burned
        
        // Nutrition Compliance
        public int TotalDaysLogged { get; set; }
        public int DaysGoalMet { get; set; }
        public decimal NutritionAdherencePercentage { get; set; } // (Total Consumed / Total Target) * 100
        public decimal AverageCalorieDifference { get; set; }     // Average of (Target - Consumed) per day

        // Chart Data
        public decimal CompliancePercentage { get; set; }
        public int AvgCalories { get; set; }
        public List<ChartEntryDto> CalorieHistory { get; set; } = new();
    }

    public class ChartEntryDto
    {
        public string Label { get; set; } = "";
        public float Value { get; set; }
    }
}