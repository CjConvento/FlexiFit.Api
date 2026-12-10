namespace FlexiFit.Api.Dtos
{
    // 1. Main response para sa api/nutrition/today
    public class NutritionScreenDto
    {
        // Progress Stats
        public decimal TargetCalories { get; set; }
        public decimal ConsumedCalories { get; set; }
        public decimal BurnedCalories { get; set; }
        public decimal NetCalories { get; set; }
        public decimal RemainingCalories { get; set; }

        // Breakdown fields (Base + Bonus = Total)
        public decimal BaseTarget { get; set; } // original target from onboarding
        public decimal BonusCalories { get; set; } // calories burned from workout (added to base target)
        public decimal TotalTarget { get; set; } // Base + Bonus = Total target for the day
        
        // Macro Totals
        public decimal TargetProtein { get; set; }
        public decimal ConsumedProtein { get; set; }
        public decimal TargetCarbs { get; set; }
        public decimal ConsumedCarbs { get; set; }
        public decimal TargetFats { get; set; }
        public decimal ConsumedFats { get; set; }

        // Water Info
        public int WaterConsumedMl { get; set; }
        public int WaterTargetMl { get; set; }

        public string TemplateName { get; set; } = "Balanced"; // default fallback

        // Today's Meals
        public List<MealGroupDto> Meals { get; set; } = new();

        // Session tracking
        public int DailyLogId { get; set; }

        // Day Properties
        public int DayNo { get; set; }
        public int WeekNo { get; set; }
    }

    public class MealGroupDto
    {
        public int TemplateMealId { get; set; }
        public string MealType { get; set; } = ""; // B, L, S, D
        public string Status { get; set; } = "PENDING";
        public List<FoodItemDto> FoodItems { get; set; } = new();
    }

    public class FoodItemDto
    {
        public int ItemLogId { get; set; } // added item log id for meal item updates
        public int FoodId { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string ImageUrl { get; set; } = "";
        public string DietaryType { get; set; } = "";
        public decimal Qty { get; set; }
        public string Unit { get; set; } = "";
        public decimal Calories { get; set; }
        public decimal Protein { get; set; }
        public decimal Carbs { get; set; }
        public decimal Fats { get; set; }
    }

    // 2. Request DTO para sa pag-complete ng nutrition day
    public class LogFullDayRequest
    {
        public int CycleId { get; set; }
        public List<LogMealEntry> Meals { get; set; } = new();
    }

    public class LogMealEntry
    {
        public string MealType { get; set; } = "B";
        public decimal TotalCalories { get; set; }
        public decimal TotalProtein { get; set; }
        public decimal TotalCarbs { get; set; }
        public decimal TotalFats { get; set; }
    }

    // 3. Response DTO para sa completion
    public class NutritionCompleteResultDto
    {
        public string Message { get; set; } = "";
        public bool AlreadyCompleted { get; set; }
        public int CurrentDay { get; set; }
        public bool IsCompleted { get; set; }
        public NutritionDaySummaryDto? Summary { get; set; }
    }

    public class NutritionDaySummaryDto
    {
        public decimal TargetCalories { get; set; }
        public decimal ConsumedCalories { get; set; }
        public decimal BurnedCalories { get; set; }
        public decimal NetCalories { get; set; }
        public bool GoalMet { get; set; }
    }

    // 4. DTO para sa history detail
    public class NutritionHistoryDetailDto
    {
        public int Day { get; set; }
        public int Week { get; set; }
        public NutritionScreenDto Nutrition { get; set; } = new();
    }

    // Add to NutritionDtos.cs

    // Water tracking DTOs
    public class AddWaterRequest
    {
        public int AmountMl { get; set; }
    }

    public class WaterResponse
    {
        public int WaterMl { get; set; }
    }

    // Food details DTOs
    public class FoodDetailsResponse
    {
        public int FoodId { get; set; }
        public string FoodName { get; set; } = "";
        public string? Description { get; set; }
        public decimal Calories { get; set; }
        public decimal ProteinG { get; set; }
        public decimal CarbsG { get; set; }
        public decimal FatsG { get; set; }
        public string ServingUnit { get; set; } = "";
        public string? ImgFilename { get; set; }
    }

    // Meal item update DTOs
    public class UpdateMealItemRequest
    {
        public decimal NewQty { get; set; }
    }

    public class SwapFoodRequest
    {
        public int NewFoodId { get; set; }
    }
}