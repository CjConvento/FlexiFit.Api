namespace FlexiFit.Api.Services;

/// <summary>
/// Immutable result ng macro calculation.
/// NOTE: Calories dito ay *intake target* (food), HINDI net target.
/// </summary>
public record MacroTargets(int Calories, int ProteinG, int CarbsG, int FatsG);

/// <summary>
/// Single source of truth para sa BMR, TDEE, goal adjustment, dietary split,
/// at workout-burn adjustment. Gagamitin ng onboarding, weight update,
/// update-full, at daily meal seeding — isang formula lang lahat.
/// </summary>
public class NutritionCalculator
{
    // ── Dietary split (% of calories), by dietary type ────────────────
    private static readonly Dictionary<string, (decimal Carbs, decimal Protein, decimal Fats)> DietarySplits
        = new(StringComparer.OrdinalIgnoreCase)
    {
        { "BALANCED",     (0.45m, 0.30m, 0.25m) },
        { "KETO",         (0.05m, 0.25m, 0.70m) },
        { "HIGH_PROTEIN", (0.35m, 0.40m, 0.25m) },
        { "VEGAN",        (0.50m, 0.20m, 0.30m) },
        { "VEGETARIAN",   (0.50m, 0.20m, 0.30m) },
        { "LACTOSE_FREE", (0.45m, 0.30m, 0.25m) },
    };

    // ── Protein floor (g per kg body weight), by goal ────────────────
    private static readonly Dictionary<string, decimal> ProteinPerKgByGoal
        = new(StringComparer.OrdinalIgnoreCase)
    {
        { "MAINTAIN", 1.5m },
        { "LOSE",     1.6m },
        { "GAIN",     1.8m },
    };

    public MacroTargets Calculate(
        decimal weightKg,
        decimal heightCm,
        int age,
        string? gender,
        string? activityLevel,
        string? goal,
        string? dietaryType,
        decimal workoutCaloriesBurned = 0)
    {
        // Normalize all string inputs (multi-client safe)
        bool isMale = string.Equals(gender?.Trim(), "MALE", StringComparison.OrdinalIgnoreCase);
        string actKey = NormalizeActivity(activityLevel);
        string goalKey = NormalizeGoal(goal);
        string dietKey = NormalizeDiet(dietaryType);
        bool isKeto = dietKey == "KETO";

        // 1. BMR (Mifflin-St Jeor)
        decimal bmr = isMale
            ? (10 * weightKg) + (6.25m * heightCm) - (5 * age) + 5
            : (10 * weightKg) + (6.25m * heightCm) - (5 * age) - 161;

        // 2. Activity multiplier (normalized)
        decimal multiplier = actKey switch
        {
            "SEDENTARY" => 1.2m,
            "LIGHTLY_ACTIVE" => 1.375m,
            "ACTIVE" or "MODERATELYACTIVE" => 1.55m,
            "VERY_ACTIVE" => 1.725m,
            _ => 1.2m
        };

        decimal tdee = bmr * multiplier;

        // 3. Goal adjustment
        decimal calorieTarget = tdee;
        if (goalKey == "LOSE") calorieTarget -= 500;
        else if (goalKey == "GAIN") calorieTarget += 300;

        // 4. Workout burn (Item 3 hook)
        calorieTarget += Math.Max(0, workoutCaloriesBurned);
        calorieTarget = Math.Max(calorieTarget, 1200); // safety floor

        // 5. Dietary split (primary)
        if (!DietarySplits.TryGetValue(dietKey, out var split))
            split = DietarySplits["BALANCED"];

        decimal proteinG = (calorieTarget * split.Protein) / 4.0m;
        decimal carbsG = (calorieTarget * split.Carbs) / 4.0m;
        decimal fatsG = (calorieTarget * split.Fats) / 9.0m;

        // 6. Protein floor (g/kg) — skip KETO (intentional moderate protein)
        if (!isKeto)
        {
            decimal floorG = weightKg * ProteinPerKgByGoal[goalKey];

            if (proteinG < floorG)
            {
                decimal deltaCal = (floorG - proteinG) * 4.0m;
                proteinG = floorG;
                carbsG = Math.Max(50, carbsG - (deltaCal / 4.0m));
            }
        }

        // 7. Carbs floor — skip KETO
        if (!isKeto) carbsG = Math.Max(carbsG, 50);

        return new MacroTargets(
            Calories: (int)Math.Round(calorieTarget),
            ProteinG: (int)Math.Round(proteinG),
            CarbsG: (int)Math.Round(carbsG),
            FatsG: (int)Math.Round(fatsG)
        );
    }

    // ═══════════════════════════════════════════════════════════════
    // NORMALIZATION HELPERS (multi-client safe)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Normalize goal strings from any client.
    /// "LOSE", "Lose Weight", "WEIGHT LOSS", "FAT_LOSS" → "LOSE"
    /// "GAIN", "Gain Muscle", "MUSCLE_GAIN", "BULK" → "GAIN"
    /// else → "MAINTAIN"
    /// </summary>
    public static string NormalizeGoal(string? goal)
    {
        if (string.IsNullOrWhiteSpace(goal)) return "MAINTAIN";

        string g = goal.Trim().ToUpperInvariant()
                       .Replace(" ", "").Replace("_", "").Replace("-", "");

        if (g.Contains("LOSE") || g.Contains("LOSS") || g.Contains("CUT"))
            return "LOSE";

        if (g.Contains("GAIN") || g.Contains("BULK") || g.Contains("MUSCLE"))
            return "GAIN";

        return "MAINTAIN";
    }

    /// <summary>
    /// Normalize dietary type strings.
    /// "High Protein", "HIGH_PROTEIN", "HIGH-PROTEIN" → "HIGH_PROTEIN"
    /// "Lactose Free", "LACTOSE_FREE" → "LACTOSE_FREE"
    /// else → "BALANCED"
    /// </summary>
    public static string NormalizeDiet(string? dietaryType)
    {
        if (string.IsNullOrWhiteSpace(dietaryType)) return "BALANCED";

        string d = dietaryType.Trim().ToUpperInvariant()
                              .Replace(" ", "").Replace("_", "").Replace("-", "");

        return d switch
        {
            "KETO" or "KETOGENIC" => "KETO",
            "HIGHPROTEIN" or "PROTEIN" => "HIGH_PROTEIN",
            "VEGAN" => "VEGAN",
            "VEGETARIAN" or "VEGGIE" => "VEGETARIAN",
            "LACTOSEFREE" or "DAIRYFREE" => "LACTOSE_FREE",
            "BALANCED" or "NORMAL" or "STD" => "BALANCED",
            _ => "BALANCED"
        };
    }

    /// <summary>
    /// Normalize activity level strings.
    /// "Moderately Active", "MODERATELY_ACTIVE", "ACTIVE" → "ACTIVE"
    /// else → "SEDENTARY" (safe default)
    /// </summary>
    public static string NormalizeActivity(string? activityLevel)
    {
        if (string.IsNullOrWhiteSpace(activityLevel)) return "SEDENTARY";

        string a = activityLevel.Trim().ToUpperInvariant()
                                .Replace(" ", "").Replace("_", "").Replace("-", "");

        return a switch
        {
            "SEDENTARY" or "NONE" or "LOW" => "SEDENTARY",
            "LIGHTLYACTIVE" or "LIGHT" or "LIGHTACTIVE" => "LIGHTLY_ACTIVE",
            "ACTIVE" or "MODERATELYACTIVE" or "MODERATE" => "ACTIVE",
            "VERYACTIVE" or "HIGHLYACTIVE" or "INTENSE" => "VERY_ACTIVE",
            _ => "SEDENTARY"
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // GOAL MET CHECK (Item 4: Performance indicator, NOT a blocker)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Checks if the user's net calories are within 10% of their target.
    /// This is a PERFORMANCE INDICATOR only — hindi dapat gamitin bilang
    /// blocker sa day completion o progression advance.
    /// </summary>
    public static bool CheckGoalMet(decimal netCalories, decimal targetCalories)
    {
        if (targetCalories <= 0) return false;
        return Math.Abs(netCalories - targetCalories) <= targetCalories * 0.10m;
    }

    /// <summary>
    /// Calculates the daily intake target (food calories needed)
    /// based on net target + workout burn.
    /// </summary>
    public static decimal CalculateIntakeTarget(decimal targetNetCalories, decimal workoutCaloriesBurned)
    {
        decimal intake = targetNetCalories + Math.Max(0, workoutCaloriesBurned);
        return Math.Max(intake, 500); // Safety floor
    }

    // ═══════════════════════════════════════════════════════════════
    // BMI CALCULATION (Centralized Body Metrics)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Calculates BMI and returns both the value and the category.
    /// </summary>
    public static (decimal Bmi, string Category) CalculateBmi(decimal weightKg, decimal heightCm)
    {
        if (heightCm <= 0 || weightKg <= 0)
            return (0, "Unknown");

        decimal heightM = heightCm / 100.0m;
        decimal bmi = weightKg / (heightM * heightM);

        string category = bmi switch
        {
            < 18.5m => "Underweight",
            < 25.0m => "Normal",
            < 30.0m => "Overweight",
            _ => "Obese"
        };

        return (Math.Round(bmi, 1), category);
    }

    /// <summary>
    /// Helper method to get the BMI category.
    /// </summary>
    public static string GetBmiCategory(decimal bmi)
    {
        if (bmi <= 0) return "Unknown";
        if (bmi < 18.5m) return "Underweight";
        if (bmi < 25.0m) return "Normal";
        if (bmi < 30.0m) return "Overweight";
        return "Obese";
    }

    // ═══════════════════════════════════════════════════════════════
    // NUTRITION DOMAIN HELPERS (For Controller use)
    // ═══════════════════════════════════════════════════════════════

    public static string GetVariationCode(int weekNo)
    {
        int index = (weekNo - 1) % 4;
        return ((char)('A' + index)).ToString();
    }

    public static int GetTemplateIdFromDietaryType(string? dietaryType)
    {
        return dietaryType?.ToUpper() switch
        {
            "BALANCED" => 1,
            "KETO" => 2,
            "VEGAN" => 3,
            "VEGETARIAN" => 4,
            "HIGH_PROTEIN" => 5,
            "LACTOSE_FREE" => 6,
            _ => 1 // Default to BALANCED
        };
    }

    public static string GetTemplateNameFromDietaryType(string? dietaryType)
    {
        return dietaryType?.ToUpper() switch
        {
            "BALANCED" => "Balanced",
            "KETO" => "Keto",
            "VEGAN" => "Vegan",
            "VEGETARIAN" => "Vegetarian",
            "HIGH_PROTEIN" => "High Protein",
            "LACTOSE_FREE" => "Lactose Free",
            _ => "Balanced"
        };
    }
}