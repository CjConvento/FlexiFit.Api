using FlexiFit.Api.Entities;
using Microsoft.EntityFrameworkCore;
using FlexiFit.Api.Dtos;
using System.Linq;
using FlexiFit.Api.Mappers;

namespace FlexiFit.Api.Services;

public class NutritionService
{
    private readonly FlexiFitDbContext _db;
    private readonly ILogger<NutritionService> _logger;
    private readonly NutritionCalculator _nutritionCalculator;
    private readonly MealPlanGenerator _mealPlanGenerator;
    private readonly ProgramProgressionService _programProgressionService;
    private readonly NutritionTargetService _nutritionTargetService;

    public NutritionService(
        FlexiFitDbContext db,
        ILogger<NutritionService> logger,
        NutritionCalculator nutritionCalculator,
        MealPlanGenerator mealPlanGenerator,
        ProgramProgressionService programProgressionService,
        NutritionTargetService nutritionTargetService)
    {
        _db = db;
        _logger = logger;
        _nutritionCalculator = nutritionCalculator;
        _mealPlanGenerator = mealPlanGenerator;
        _programProgressionService = programProgressionService;
        _nutritionTargetService = nutritionTargetService;
    }

    /// <summary>
    /// Fetches data, performs calculations, and returns the fully mapped NutritionScreenDto.
    /// </summary>
    public async Task<NutritionScreenDto> GetNutritionHistoryDetailAsync(int userId, int day, string baseUrl)
    {
        // DIRECTLY GET THE LATEST NUTRITION CYCLE (Decoupled from Workout Programs)
        var latestCycle = await _db.NtrUserCycleTargets
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (latestCycle == null) throw new KeyNotFoundException("No active nutrition cycle found.");

        // Query by DayNo, NOT PlanDate
        var calendarDay = await _db.NtrMealPlanCalendars
            .FirstOrDefaultAsync(c => c.CycleId == latestCycle.CycleId && c.DayNo == day);
        if (calendarDay == null) throw new KeyNotFoundException($"No nutrition data found for Day {day}");

        // Ginamit ang ACTUAL PlanDate ng calendar row
        var targetDate = calendarDay.PlanDate;

        var dailyLog = await _db.NtrDailyLogs
            .Include(d => d.NtrDailyMealLogs)
            .FirstOrDefaultAsync(l => l.UserId == userId && l.PlanDate == targetDate);
        if (dailyLog == null)
            throw new KeyNotFoundException($"No daily log found for Day {day}");

        // Fetch meal groups (reusing existing method)
        var mealGroups = await GetMealGroupsAsync(
            dailyLog.DailyLogId, calendarDay.TemplateId, calendarDay.DayNo, baseUrl);

        var target = latestCycle;

        var burnedCalories = await _db.ActActivitySummaries
            .Where(a => a.UserId == userId && a.LogDate == targetDate)
            .SumAsync(a => (double?)a.CaloriesBurned) ?? 0;

        var userProfile = await _db.NtrUserNutritionProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);
        string templateName = NutritionCalculator.GetTemplateNameFromDietaryType(userProfile?.DietaryType);

        // ==========================================
        // PREPARE VARIABLES (Calculations happen HERE in the Service)
        // ==========================================
        var (baseTarget, bonusCalories, totalTarget) = await _nutritionTargetService.CalculateAndAdjustTargetAsync(
        userId, targetDate, dailyLog, latestCycle.CycleId);

        double targetProt = (double)(target?.ProteinTargetG ?? 150);

        double consumedProt = dailyLog?.NtrDailyMealLogs?.Sum(l => (double)l.ProteinG) ?? 0;

        double targetCarbsVal = (double)(target?.CarbsTargetG ?? 200);
        double consumedCarbsVal = dailyLog?.NtrDailyMealLogs?.Sum(l => (double)l.CarbsG) ?? 0;

        double targetFatsVal = (double)(target?.FatsTargetG ?? 60);
        double consumedFatsVal = dailyLog?.NtrDailyMealLogs?.Sum(l => (double)l.FatsG) ?? 0;

        int dayNo = calendarDay.DayNo;
        int weekNo = (dayNo - 1) / 7 + 1;

        return NutritionMapper.BuildScreenDto(
            baseTarget, bonusCalories, totalTarget,
            dailyLog!.CaloriesConsumed, burnedCalories,
            targetProt, consumedProt,
            targetCarbsVal, consumedCarbsVal,
            targetFatsVal, consumedFatsVal,
            0, 2500, // Water defaults for history
            mealGroups, dailyLog.DailyLogId,
            templateName, dayNo, weekNo
        );
    }

    /// <summary>
    /// Fetches data, performs calculations, and returns the fully mapped DTO.
    /// </summary>
    public async Task<NutritionScreenDto> GetNutritionScreenAsync(int userId, int day, string baseUrl)
    {
        // DIRECTLY GET THE LATEST NUTRITION CYCLE (Decoupled from Workout Programs)
        var latestCycle = await _db.NtrUserCycleTargets
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync();

        if (latestCycle == null) throw new KeyNotFoundException("No active nutrition cycle found.");

        // Now Query by DayNo, NOT PlanDate
        var calendarDay = await _db.NtrMealPlanCalendars
            .FirstOrDefaultAsync(c => c.CycleId == latestCycle.CycleId && c.DayNo == day);
        if (calendarDay == null)
            throw new KeyNotFoundException($"No nutrition data found for day {day}");

        // Use the calendar's actual PlanDate for the rest of the queries
        var targetDate = calendarDay.PlanDate;

        var dailyLog = await _db.NtrDailyLogs
            .Include(d => d.NtrDailyMealLogs)
            .FirstOrDefaultAsync(l => l.UserId == userId && l.PlanDate == targetDate);

        // AUTO-CREATE ang missing daily log (sIMILAR sa WorkoutService)
        if (dailyLog == null)
        {
            _logger.LogWarning("Daily log missing for User {UserId} on {Date}. Auto-creating...", userId, day);

            dailyLog = new NtrDailyLog
            {
                UserId = userId,
                CycleId = latestCycle.CycleId,
                PlanDate = targetDate,
                TargetNetCalories = latestCycle.DailyTargetNetCalories,
                CaloriesConsumed = 0,
                CaloriesBurned = 0,
                GoalMet = false
            };

            _db.NtrDailyLogs.Add(dailyLog);
            await _db.SaveChangesAsync(); // I-save agad para makuha ang DailyLogId

            _logger.LogInformation("Successfully auto-created daily log (ID: {LogId}) for User {UserId} on {Date}", dailyLog.DailyLogId, userId, targetDate);
        }

        // ==========================================
        // CRITICAL: Check if meals need to be seeded for today
        // ==========================================
        var existingItemCount = await _db.NtrDailyMealItemLogs
            .CountAsync(i => i.DailyLogId == dailyLog.DailyLogId);

        if (existingItemCount == 0)
        {
            await SeedDailyMealsAsync(userId, dailyLog.DailyLogId, dailyLog.TargetNetCalories);

            // Reload dailyLog to ensure NtrDailyMealLogs are included after seeding
            dailyLog = await _db.NtrDailyLogs
                .Include(d => d.NtrDailyMealLogs)
                .FirstOrDefaultAsync(l => l.DailyLogId == dailyLog.DailyLogId)
                ?? throw new InvalidOperationException("Failed to reload daily log after seeding meals.");
        }

        var target = latestCycle;

        var burnedCalories = await _db.ActActivitySummaries
            .Where(a => a.UserId == userId && a.LogDate == targetDate)
            .SumAsync(a => (double?)a.CaloriesBurned) ?? 0;

        var userProfile = await _db.NtrUserNutritionProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        string templateName = NutritionCalculator.GetTemplateNameFromDietaryType(userProfile?.DietaryType);

        var mealGroups = await GetMealGroupsAsync(
            dailyLog.DailyLogId, calendarDay.TemplateId, calendarDay.DayNo, baseUrl);

        var waterTotal = await _db.NtrWaterLogs
            .Where(w => w.UserId == userId && w.LogDate == targetDate)
            .SumAsync(w => (int?)w.WaterMl) ?? 0;

        // ==========================================
        // CALCULATIONS HAPPEN HERE (Service Layer)
        // ==========================================
        var (baseTarget, bonusCalories, totalTarget) = await _nutritionTargetService.CalculateAndAdjustTargetAsync(
        userId, targetDate, dailyLog, latestCycle.CycleId);

        double consumedCal = dailyLog.CaloriesConsumed;
        double netCalories = consumedCal - burnedCalories;
        double remainingCalories = Math.Max(0, totalTarget - consumedCal);

        double targetProt = (double)(target?.ProteinTargetG ?? 150);
        double consumedProt = dailyLog.NtrDailyMealLogs?.Sum(l => (double)l.ProteinG) ?? 0;

        double targetCarbs = (double)(target?.CarbsTargetG ?? 200);
        double consumedCarbs = dailyLog.NtrDailyMealLogs?.Sum(l => (double)l.CarbsG) ?? 0;

        double targetFats = (double)(target?.FatsTargetG ?? 60);
        double consumedFats = dailyLog.NtrDailyMealLogs?.Sum(l => (double)l.FatsG) ?? 0;

        int dayNo = calendarDay.DayNo;
        int weekNo = (dayNo - 1) / 7 + 1;

        // ==========================================
        // CALL MAPPER (Pure Assignment)
        // ==========================================
        return NutritionMapper.BuildScreenDto(
            baseTarget, bonusCalories, totalTarget,
            consumedCal, burnedCalories,
            targetProt, consumedProt,
            targetCarbs, consumedCarbs,
            targetFats, consumedFats,
            waterTotal, 2500, mealGroups, dailyLog.DailyLogId,
            templateName, dayNo, weekNo
        );
    }

    /// <summary>
    /// Fetches and maps meal groups for a specific daily log.
    /// </summary>
    public async Task<List<MealGroupDto>> GetMealGroupsAsync(int dailyLogId, int templateId, int dayNo, string baseUrl)
    {
        // GetVariationCode calculated based on the week number (A, B, C, D)
        string variationCode = GetVariationCodeForDay(dayNo);

        var mealGroups = new List<MealGroupDto>();

        // 1. Get the template day that was used for seeding (matching the calendar)
        var templateDay = await _db.NtrTemplateDays
            .FirstOrDefaultAsync(td => td.TemplateId == templateId && td.DayNo == dayNo && td.VariationCode == variationCode);

        // 2. Fallback to any variation for that day if not found
        if (templateDay == null)
        {
            templateDay = await _db.NtrTemplateDays
                .FirstOrDefaultAsync(td => td.TemplateId == templateId && td.DayNo == dayNo);
        }

        // 3. Ultimate fallback to day 1
        if (templateDay == null)
        {
            templateDay = await _db.NtrTemplateDays
                .FirstOrDefaultAsync(td => td.TemplateId == templateId && td.DayNo == 1);
        }

        if (templateDay == null)
        {
            _logger.LogWarning("No template day found for TemplateId={TemplateId}, DayNo={DayNo}", templateId, dayNo);
            return mealGroups;
        }

        // 4. Get all template meals for that day (safe – unique per meal type)
        var templateMeals = await _db.NtrTemplateDayMeals
            .Where(tdm => tdm.TemplateDayId == templateDay.TemplateDayId)
            .ToDictionaryAsync(tdm => tdm.MealType, tdm => tdm.TemplateMealId);

        // 5. Get logged items
        var loggedItems = await _db.NtrDailyMealItemLogs
            .Include(i => i.Food)
            .Where(i => i.DailyLogId == dailyLogId)
            .OrderBy(i => i.SortOrder)
            .ToListAsync();

        var itemsByMeal = loggedItems
            .GroupBy(i => i.MealType)
            .ToDictionary(g => g.Key, g => g.ToList());

        // 6. Build DTO for each meal type
        foreach (var mealType in new[] { "B", "L", "S", "D" })
        {
            if (!itemsByMeal.TryGetValue(mealType, out var items))
                continue;

            var foodItems = items.Select(i => new FoodItemDto
            {
                ItemLogId = i.ItemLogId, // added itemlogid here for meal item update
                FoodId = i.FoodId,
                Name = i.Food.FoodName,
                Description = i.Food.Description ?? "",
                ImageUrl = NutritionMapper.BuildFoodImageUrl(baseUrl, i.Food.ImgFilename),
                DietaryType = i.Food.DietaryType ?? "balanced",
                Qty = (double)i.Qty,
                Unit = i.Food.ServingUnit,
                Calories = (double)i.Calories,
                Protein = (double)i.ProteinG,
                Carbs = (double)i.CarbsG,
                Fats = (double)i.FatsG
            }).ToList();

            mealGroups.Add(new MealGroupDto
            {
                TemplateMealId = templateMeals.GetValueOrDefault(mealType, 0),
                MealType = mealType,
                Status = "PENDING",
                FoodItems = foodItems
            });
        }

        return mealGroups;
    }

    // ==========================================
    // FOOD DETAILS
    // ==========================================
    public async Task<FoodDetailsResponse> GetFoodDetailsAsync(int foodId, string baseUrl)
    {
        var food = await _db.NtrFoodItems.FirstOrDefaultAsync(f => f.FoodId == foodId);
        if (food == null)
            throw new KeyNotFoundException("Food not found");

        string imgUrl = string.IsNullOrEmpty(food.ImgFilename) || !food.ImgFilename.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? $"{baseUrl}/images/foods/default.png"
            : food.ImgFilename;

        return new FoodDetailsResponse
        {
            FoodId = food.FoodId,
            FoodName = food.FoodName,
            Description = food.Description,
            Calories = (double)food.Calories,
            ProteinG = (double)food.ProteinG,
            CarbsG = (double)food.CarbsG,
            FatsG = (double)food.FatsG,
            ServingUnit = food.ServingUnit,
            ImgFilename = imgUrl
        };
    }

    // ==========================================
    // MEAL ITEM UPDATES
    // ==========================================
    public async Task UpdateMealItemAsync(int mealItemId, int userId, UpdateMealItemRequest request)
    {
        var mealItem = await _db.NtrDailyMealItemLogs
            .Include(m => m.DailyLog)
            .FirstOrDefaultAsync(m => m.ItemLogId == mealItemId);

        if (mealItem == null)
            throw new KeyNotFoundException("Meal item not found");

        if (mealItem.DailyLog.UserId != userId)
            throw new UnauthorizedAccessException("You do not own this meal item");

        mealItem.Qty = request.NewQty;

        var food = await _db.NtrFoodItems.FindAsync(mealItem.FoodId);
        if (food != null)
        {
            mealItem.Calories = food.Calories * request.NewQty;
            mealItem.ProteinG = food.ProteinG * request.NewQty;
            mealItem.CarbsG = food.CarbsG * request.NewQty;
            mealItem.FatsG = food.FatsG * request.NewQty;
        }

        await UpdateDailyMealTotalsAsync(mealItem.DailyLogId);
        await _db.SaveChangesAsync();
    }

    public async Task SwapFoodItemAsync(int mealItemId, int userId, SwapFoodRequest request)
    {
        var currentItem = await _db.NtrDailyMealItemLogs
            .Include(m => m.DailyLog)
            .FirstOrDefaultAsync(m => m.ItemLogId == mealItemId);

        if (currentItem == null)
            throw new KeyNotFoundException("Meal item not found");

        if (currentItem.DailyLog.UserId != userId)
            throw new UnauthorizedAccessException("You do not own this meal item");

        var newFood = await _db.NtrFoodItems.FirstOrDefaultAsync(f => f.FoodId == request.NewFoodId);
        if (newFood == null)
            throw new KeyNotFoundException("New food not found");

        currentItem.FoodId = newFood.FoodId;
        currentItem.Calories = newFood.Calories * currentItem.Qty;
        currentItem.ProteinG = newFood.ProteinG * currentItem.Qty;
        currentItem.CarbsG = newFood.CarbsG * currentItem.Qty;
        currentItem.FatsG = newFood.FatsG * currentItem.Qty;

        await UpdateDailyMealTotalsAsync(currentItem.DailyLogId);
        await _db.SaveChangesAsync();
    }

    // ==========================================
    // WATER INTAKE
    // ==========================================
    // Current meal date: pinaka-nahuhuling ACTIVE program, fallback sa UTC today
    private async Task<DateOnly> GetCurrentPlanDateAsync(int userId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var program = await _db.UsrUserProgramInstances
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.Status == "ACTIVE")
            .OrderBy(p => p.CurrentDayNo)
            .ThenBy(p => p.InstanceId)
            .FirstOrDefaultAsync();

        if (program == null) return today;

        return await _db.NtrMealPlanCalendars
            .Where(c => c.CycleId == program.CycleNo && c.DayNo == program.CurrentDayNo)
            .Select(c => (DateOnly?)c.PlanDate)
            .FirstOrDefaultAsync() ?? today;
    }

    public async Task<WaterResponse> AddWaterAsync(int userId, AddWaterRequest request)
    {
        var today = await GetCurrentPlanDateAsync(userId);
        var waterLog = await _db.NtrWaterLogs.FirstOrDefaultAsync(w => w.UserId == userId && w.LogDate == today);

        if (waterLog == null)
        {
            waterLog = new NtrWaterLog
            {
                UserId = userId,
                WaterMl = request.AmountMl,
                LogDate = today,
                CreatedAt = DateTime.UtcNow
            };
            _db.NtrWaterLogs.Add(waterLog);
        }
        else
        {
            waterLog.WaterMl += request.AmountMl;
        }

        await _db.SaveChangesAsync();
        return new WaterResponse { WaterMl = waterLog.WaterMl };
    }

    public async Task<WaterResponse> GetWaterTodayAsync(int userId)
    {
        var today = await GetCurrentPlanDateAsync(userId);
        var waterLog = await _db.NtrWaterLogs.FirstOrDefaultAsync(w => w.UserId == userId && w.LogDate == today);
        return new WaterResponse { WaterMl = waterLog?.WaterMl ?? 0 };
    }

    public async Task ResetWaterAsync(int userId)
    {
        var today = await GetCurrentPlanDateAsync(userId);
        var waterLog = await _db.NtrWaterLogs.FirstOrDefaultAsync(w => w.UserId == userId && w.LogDate == today);

        if (waterLog != null)
        {
            waterLog.WaterMl = 0;
            await _db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Updates the daily meal totals based on item logs.
    /// </summary>
    public async Task UpdateDailyMealTotalsAsync(int dailyLogId)
    {
        var dailyLog = await _db.NtrDailyLogs
            .Include(d => d.NtrDailyMealLogs)
            .FirstOrDefaultAsync(d => d.DailyLogId == dailyLogId);

        if (dailyLog == null) return;

        foreach (var mealLog in dailyLog.NtrDailyMealLogs)
        {
            var items = await _db.NtrDailyMealItemLogs
                .Where(i => i.DailyLogId == dailyLogId && i.MealType == mealLog.MealType)
                .ToListAsync();

            mealLog.Calories = (int)items.Sum(i => i.Calories);
            mealLog.ProteinG = items.Sum(i => i.ProteinG);
            mealLog.CarbsG = items.Sum(i => i.CarbsG);
            mealLog.FatsG = items.Sum(i => i.FatsG);
        }

        dailyLog.CaloriesConsumed = dailyLog.NtrDailyMealLogs.Sum(m => m.Calories);
        await _db.SaveChangesAsync();
    }

    /// <summary>
    /// Seeds daily meals based on user profile and macro targets.
    /// </summary>
    public async Task SeedDailyMealsAsync(int userId, int dailyLogId, decimal targetIntakeCalories)
    {
        _logger.LogInformation("Seeding meals: UserId={UserId}, DailyLogId={DailyLogId}", userId, dailyLogId);

        // 1. Kunin ang DailyLog at CalendarDay para malaman ang DayNo at TemplateId
        var dailyLog = await _db.NtrDailyLogs.FirstOrDefaultAsync(d => d.DailyLogId == dailyLogId);
        if (dailyLog == null) return;

        var calendarDay = await _db.NtrMealPlanCalendars
            .FirstOrDefaultAsync(c => c.CycleId == dailyLog.CycleId && c.PlanDate == dailyLog.PlanDate);

        if (calendarDay == null)
        {
            _logger.LogWarning("No calendar day found for CycleId {CycleId}, Date {Date}. Falling back.", dailyLog.CycleId, dailyLog.PlanDate);
            await FallbackToGeneratorAsync(userId, dailyLogId);
            return;
        }

        // 2. Kalkulahin ang Variation Code (A, B, C, D) base sa Week No
        string variationCode = GetVariationCodeForDay(calendarDay.DayNo);


        // 3. Hanapin ang Template Day kasama ang mga Meals at Items (Eager Loading)
        var templateDay = await _db.NtrTemplateDays
            .Include(td => td.NtrTemplateDayMeals)
                .ThenInclude(tdm => tdm.NtrTemplateMealItems)
                    .ThenInclude(tmi => tmi.Food)
            .FirstOrDefaultAsync(td => td.TemplateId == calendarDay.TemplateId
                                    && td.DayNo == calendarDay.DayNo
                                    && td.VariationCode == variationCode);

        if (templateDay == null)
        {
            _logger.LogWarning("No template day found for Variation {Code}, Day {DayNo}. Falling back.", variationCode, calendarDay.DayNo);
            await FallbackToGeneratorAsync(userId, dailyLogId);
            return;
        }

        // 4. Kunin ang mga Allergies ng User
        var userAllergyIds = await _db.NtrUserAllergies
            .Where(ua => ua.UserId == userId)
            .Select(ua => ua.AllergyId)
            .ToListAsync();

        var mealLogsToAdd = new List<NtrDailyMealLog>();
        var itemLogsToAdd = new List<NtrDailyMealItemLog>();
        bool hasValidMeals = false;

        // 5. I-process ang bawat meal (Breakfast, Lunch, Snacks, Dinner)
        foreach (var tMeal in templateDay.NtrTemplateDayMeals)
        {
            // I-filter: Dapat Active ang food at HINDI kasama sa allergies ng user
            var validItems = tMeal.NtrTemplateMealItems
                .Where(tmi => tmi.Food.IsActive &&
                            !tmi.Food.FoodAllergies.Any(fa => userAllergyIds.Contains(fa.AllergyId)))
                .OrderBy(tmi => tmi.SortOrder)
                .ToList();

            if (!validItems.Any())
            {
                _logger.LogWarning("No valid items for MealType {MealType} after filtering. Skipping this meal.", tMeal.MealType);
                continue; 
            }

            hasValidMeals = true;
            decimal totalCal = 0, totalProt = 0, totalCarb = 0, totalFat = 0;
            int sortOrder = 1;

            // I-build ang Item Logs para sa meal na ito
            foreach (var item in validItems)
            {
                var qty = item.DefaultQty;
                var cal = item.Food.Calories * qty;
                var prot = item.Food.ProteinG * qty;
                var carb = item.Food.CarbsG * qty;
                var fat = item.Food.FatsG * qty;

                totalCal += cal;
                totalProt += prot;
                totalCarb += carb;
                totalFat += fat;

                itemLogsToAdd.Add(new NtrDailyMealItemLog
                {
                    DailyLogId = dailyLogId,
                    MealType = tMeal.MealType,
                    FoodId = item.FoodId,
                    Qty = qty,
                    IsAddon = item.IsOptionalAddon,
                    Calories = cal,
                    ProteinG = prot,
                    CarbsG = carb,
                    FatsG = fat,
                    SortOrder = sortOrder++
                });
            }

            // I-build ang Meal Log (Summary) para sa meal na ito
            mealLogsToAdd.Add(new NtrDailyMealLog
            {
                DailyLogId = dailyLogId,
                MealType = tMeal.MealType,
                Calories = (int)totalCal,
                ProteinG = totalProt,
                CarbsG = totalCarb,
                FatsG = totalFat
            });
        }

        // 6. Kung wala talagang naging valid na meal (e.g., na-filter lahat), mag-fallback
        if (!hasValidMeals)
        {
            _logger.LogWarning("No usable template meals found after filtering for UserId={UserId}. Falling back.", userId);
            await FallbackToGeneratorAsync(userId, dailyLogId);
            return;
        }

        // 7. I-save sa Database
        if (mealLogsToAdd.Any()) _db.NtrDailyMealLogs.AddRange(mealLogsToAdd);
        if (itemLogsToAdd.Any()) _db.NtrDailyMealItemLogs.AddRange(itemLogsToAdd);
        
        await _db.SaveChangesAsync();
        _logger.LogInformation("Successfully seeded {MealCount} meals and {ItemCount} items from template.", mealLogsToAdd.Count, itemLogsToAdd.Count);
    }

    /// <summary>
    /// Handles the complete logic for a nutrition day.
    /// </summary>
    public async Task<object?> CompleteNutritionDayAsync(int userId, DateOnly todayDateOnly)
    {
        // Resolve the actual plan date for today based on the user's nutrition calendar (not wall clock date)
        // Yung pinaka-nahuhuling ACTIVE program ang basehan ng meal day
        var activeProgram = await _db.UsrUserProgramInstances
            .Where(p => p.UserId == userId && p.Status == "ACTIVE")
            .OrderBy(p => p.CurrentDayNo)
            .ThenBy(p => p.InstanceId)
            .FirstOrDefaultAsync();

        int currentDay = activeProgram?.CurrentDayNo ?? 1;

        int cycleNo = activeProgram?.CycleNo ?? 0;

        var mealCal = await _db.NtrMealPlanCalendars
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == cycleNo && c.DayNo == currentDay);
        var targetDate = mealCal?.PlanDate ?? todayDateOnly;

        var dailyLog = await _db.NtrDailyLogs
            .Include(d => d.NtrDailyMealLogs)
            .FirstOrDefaultAsync(l => l.UserId == userId && l.PlanDate == targetDate);

        if (dailyLog == null)
            throw new KeyNotFoundException("No daily log found for today.");

        if (dailyLog.MarkedDoneAt != null)
        {
            // Grafeful throwing instead of breaking the flow
            return new { message = "Nutrition day already completed.", alreadyCompleted = true };
        }

        await UpdateDailyMealTotalsAsync(dailyLog.DailyLogId);

        // Reload to get updated totals
        dailyLog = await _db.NtrDailyLogs
            .Include(d => d.NtrDailyMealLogs)
            .FirstOrDefaultAsync(l => l.DailyLogId == dailyLog.DailyLogId)
            ?? throw new InvalidOperationException("Failed to reload daily log after update.");

        var burnedCalories = await _db.ActActivitySummaries
            .Where(a => a.UserId == userId && a.LogDate == targetDate)
            .SumAsync(a => (double?)a.CaloriesBurned) ?? 0;

        double net = dailyLog.CaloriesConsumed - burnedCalories;
        double target = dailyLog.TargetNetCalories;

        dailyLog.GoalMet = NutritionCalculator.CheckGoalMet(net, target);
        dailyLog.MarkedDoneAt = DateTime.UtcNow;

        var nutritionCalendar = await _db.NtrMealPlanCalendars
            .FirstOrDefaultAsync(c => c.CycleId == dailyLog.CycleId && c.PlanDate == targetDate);

        if (nutritionCalendar != null)
        {
            if (nutritionCalendar.Status == "DONE")
            {
                // Graceful return instead of throw
                return new { message = "Nutrition day already marked as DONE.", alreadyCompleted = true };
            }
            nutritionCalendar.Status = "DONE";
            nutritionCalendar.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();

        var activePrograms = await _db.UsrUserProgramInstances
            .Include(p => p.Program)
            .Where(p => p.UserId == userId && p.Status == "ACTIVE")
            .ToListAsync();

        foreach (var program in activePrograms)
        {
            await _programProgressionService.TryAdvanceAsync(userId, targetDate, program.InstanceId);
        }

        return new
        {
            message = "Nutrition day completed successfully! 🍎",
            currentDay = nutritionCalendar?.DayNo ?? 1,
            isCompleted = true,
            summary = new
            {
                targetCalories = target,
                consumedCalories = dailyLog.CaloriesConsumed,
                burnedCalories = burnedCalories,
                netCalories = net,
                goalMet = dailyLog.GoalMet
            }
        };
    }

    //==========================================
    // PRIVATE HELPER METHODS
    //==========================================

    private async Task FallbackToGeneratorAsync(int userId, int dailyLogId)
    {
        _logger.LogInformation("Fallback triggered: Generating meals programmatically for DailyLogId={DailyLogId}", dailyLogId);

        var nutProfile = await _db.NtrUserNutritionProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        var userProfile = await _db.UsrUserProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        var latestMetric = await _db.UsrUserMetrics.Where(m => m.UserId == userId).OrderByDescending(m => m.RecordedAt).FirstOrDefaultAsync();

        double weight = (double)(latestMetric?.CurrentWeightKg ?? nutProfile?.WeightKg ?? 70m);
        double height = (double)(nutProfile?.HeightCm ?? 170m);
        int age = (int)(nutProfile?.Age ?? 25);
        string gender = userProfile?.Gender ?? "MALE";
        string activityLevel = nutProfile?.ActivityLevel ?? "SEDENTARY";
        string goal = nutProfile?.NutritionGoal ?? "MAINTAIN";
        string dietaryType = nutProfile?.DietaryType ?? "BALANCED";

        var targets = _nutritionCalculator.Calculate(weight, height, age, gender, activityLevel, goal, dietaryType, 0);
        var seedResult = await _mealPlanGenerator.GenerateForDayAsync(userId, dailyLogId, targets);

        if (seedResult.ItemLogs.Any())
            _db.NtrDailyMealItemLogs.AddRange(seedResult.ItemLogs);

        foreach (var (mealCode, totals) in seedResult.MealSummaries)
        {
            _db.NtrDailyMealLogs.Add(new NtrDailyMealLog
            {
                DailyLogId = dailyLogId,
                MealType = mealCode,
                Calories = totals.cal,
                ProteinG = totals.prot,
                CarbsG = totals.carb,
                FatsG = totals.fats
            });
        }
        await _db.SaveChangesAsync();
    }

    private string GetVariationCodeForDay(int dayNo)
    {
        int weekNo = (dayNo - 1) / 7 + 1;
        return NutritionCalculator.GetVariationCode(weekNo);
    }
}