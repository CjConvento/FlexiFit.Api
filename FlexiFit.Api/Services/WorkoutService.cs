using FlexiFit.Api.Dtos;
using FlexiFit.Api.Entities;
using FlexiFit.Api.Mappers;
using Microsoft.EntityFrameworkCore;

namespace FlexiFit.Api.Services;

public class WorkoutService
{
    private readonly FlexiFitDbContext _context;
    private readonly ILogger<WorkoutService> _logger;
    private readonly ProgramProgressionService _progressionService;
    private readonly WorkoutPlanGenerator _workoutPlanGenerator;
    private readonly ProgramService _programService;

    public WorkoutService(
        FlexiFitDbContext context,
        ILogger<WorkoutService> logger,
        ProgramProgressionService progressionService,
        WorkoutPlanGenerator workoutPlanGenerator,
        ProgramService programService)
    {
        _context = context;
        _logger = logger;
        _progressionService = progressionService;
        _workoutPlanGenerator = workoutPlanGenerator;
        _programService = programService;
    }

    /// <summary>
    /// Handles the complete logic for getting today's workout plan.
    /// </summary>
    public async Task<DailyWorkoutPlanDto> GetTodayWorkoutAsync(int userId, int programNumber, string baseUrl)
    {
        var todayDateOnly = DateOnly.FromDateTime(DateTime.UtcNow);

        var activePrograms = await _programService.GetActiveProgramsAsync(userId);
        if (activePrograms.Count == 0) throw new KeyNotFoundException("No active program found.");

        int targetIndex = Math.Clamp(programNumber - 1, 0, activePrograms.Count - 1);
        var activeProgram = activePrograms[targetIndex];
        int currentProgramNo = activePrograms.IndexOf(activeProgram) + 1;
        int totalPrograms = activePrograms.Count;
        int currentDay = activeProgram.CurrentDayNo;
        int templateDayNo = ((currentDay - 1) % 7) + 1;
        int weekNo = ((currentDay - 1) / 7) + 1;
        int monthNo = ((currentDay - 1) / ProgramConstants.DaysPerCycle) + 1;

        var dayDef = await _context.WrkProgramTemplateDays
            .Where(d => d.ProgramId == activeProgram.ProgramId && d.DayNo == templateDayNo && d.WeekNo == 1)
            .Select(d => new { d.DayType })
            .FirstOrDefaultAsync() ?? throw new KeyNotFoundException($"Workout config not found for day {currentDay}");

        bool isRestDay = dayDef.DayType.Contains("REST", StringComparison.OrdinalIgnoreCase);
        var programDto = WorkoutMapper.BuildProgramDto(activeProgram, currentProgramNo, totalPrograms, monthNo, weekNo, currentDay);

        if (isRestDay)
        {
            // REST DAY: Auto-mark WORKOUT only, NOT nutrition
            // Nutrition remains PENDING until user logs meals

            // Resolve first: lahat ng queries sa baba ay dito naka-base
            var restPlanDate = await ResolvePlanDateAsync(activeProgram.CycleNo, currentDay, todayDateOnly);
                
            // Handle Rest Day Calendar Logic
            var restWorkoutCal = await GetWorkoutCalendarAsync(userId, restPlanDate, activeProgram.InstanceId);

            if (restWorkoutCal == null)
            {
                _context.WktWorkoutCalendars.Add(new WktWorkoutCalendar
                {
                    UserId = userId,
                    InstanceId = activeProgram.InstanceId,
                    DayType = dayDef.DayType,
                    CycleId = activeProgram.CycleNo,
                    PlanDate = restPlanDate,
                    WeekNo = weekNo,
                    DayNo = currentDay,
                    TemplateId = 1,
                    VariationCode = "A",
                    IsWorkoutDay = false,
                    Status = "DONE", // autodone for workout, but nutrition remains PENDING
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
            }
            // 2. DO NOT auto-mark nutrition calendar
            // Nutrition stays PENDING until user logs meals
            // TryAdvanceAsync will check both workout + nutrition before advancing

            // 3. Try to advance (will only succeed if nutrition is already DONE)
            await _progressionService.TryAdvanceAsync(userId, restPlanDate, activeProgram.InstanceId);

            return WorkoutMapper.BuildRestDayDto(currentDay, activeProgram.Program?.FitnessLevel, programDto);
        }

        // Handle Workout Day Logic
        var session = await _context.UsrUserWorkoutSessions
            .Where(s => s.UserId == userId && s.ProgramInstanceId == activeProgram.InstanceId && s.WorkoutDay == currentDay)
            .Select(s => new { s.SessionId, s.Status })
            .FirstOrDefaultAsync();

        if (session == null)
        {
            var newSession = new UsrUserWorkoutSession { UserId = userId, ProgramInstanceId = activeProgram.InstanceId, WorkoutDay = currentDay, Status = "PENDING", CreatedAt = DateTime.UtcNow, StartedAt = DateTime.UtcNow };
            _context.UsrUserWorkoutSessions.Add(newSession);
            await _context.SaveChangesAsync();

            var generatedWorkouts = await _workoutPlanGenerator.GenerateForSessionAsync(
                newSession.SessionId,
                activeProgram.ProgramId,
                dayDef.DayType,
                weekNo,
                activeProgram.Program?.FitnessLevel ?? "Beginner",
                ProgramRules.IsRehabTemplate(activeProgram.Program),
                userId);

            if (generatedWorkouts.Any())
            {
                _context.UsrUserSessionWorkouts.AddRange(generatedWorkouts);
                await _context.SaveChangesAsync();
            }
            await _workoutPlanGenerator.ReorderWorkoutsAsync(newSession.SessionId);
            await EnsureCalendarEntryExistsAsync(activeProgram.CycleNo, currentDay, activeProgram.CurrentDayNo, false);
            session = new { newSession.SessionId, Status = "PENDING" };
        }

        bool isCompleted = session.Status?.ToUpper() == "COMPLETED";
        bool isSkipped = session.Status?.ToUpper() == "SKIPPED";
        bool canSkip = !isCompleted && !isSkipped;

        var allWorkouts = await _context.UsrUserSessionWorkouts.Include(sw => sw.Workout).Where(sw => sw.SessionId == session.SessionId).OrderBy(sw => sw.OrderNo).ToListAsync();

        if (!isCompleted && !isSkipped)
        {
            var newWarmups = await _workoutPlanGenerator.EnsureWarmupsAsync(
                session.SessionId,
                activeProgram.ProgramId,
                dayDef.DayType,
                weekNo,
                activeProgram.Program?.FitnessLevel ?? "Beginner",
                ProgramRules.IsRehabTemplate(activeProgram.Program));

            if (newWarmups.Any())
            {
                _context.UsrUserSessionWorkouts.AddRange(newWarmups);
                await _context.SaveChangesAsync();
                await _workoutPlanGenerator.ReorderWorkoutsAsync(session.SessionId);
            }
        }

        var finalWorkouts = await _context.UsrUserSessionWorkouts
            .Include(sw => sw.Workout)
            .Where(sw => sw.SessionId == session.SessionId)
            .OrderBy(sw => sw.OrderNo)
            .ToListAsync();

        var warmups = finalWorkouts
            .Where(w => w.Workout != null && w.Workout.Category?.ToUpper() == "WARMUP")
            .Select(w => WorkoutMapper.ToWorkoutExerciseDto(w, baseUrl, isCompleted))
            .ToList();

        var workouts = finalWorkouts
            .Where(w => w.Workout != null && w.Workout.Category?.ToUpper() != "WARMUP")
            .Select(w => WorkoutMapper.ToWorkoutExerciseDto(w, baseUrl, isCompleted))
            .ToList();

        return WorkoutMapper.BuildDailyWorkoutPlanDto(
            currentDay, dayDef.DayType, session.Status ?? "PENDING",
            activeProgram.Program?.FitnessLevel, WorkoutMapper.GetStatusMessage(session.Status),
            canSkip, canSkip ? "Skipping will mark this day as skipped..." : null,
            session.SessionId, programDto, warmups, workouts);
    }

    // ==========================================
    // PRIVATE HELPERS
    // ==========================================

    /// <summary>
    /// The workout-calendar row for ONE program instance on a date.
    /// Never matches another program's row, so programs can't interfere with each other.
    /// </summary>
    private Task<WktWorkoutCalendar?> GetWorkoutCalendarAsync(int userId, DateOnly date, int instanceId)
        => _context.WktWorkoutCalendars
            .FirstOrDefaultAsync(w => w.UserId == userId && w.PlanDate == date && w.InstanceId == instanceId);

    /// <summary>
    /// Resolves the actual PlanDate for a given cycle-day from the seeded calendar.
    /// </summary>
    private async Task<DateOnly> ResolvePlanDateAsync(int cycleId, int dayNo, DateOnly fallback)
    {
        var cal = await _context.NtrMealPlanCalendars
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == cycleId && c.DayNo == dayNo);
        return cal?.PlanDate ?? fallback;
    }

    /// <summary>
    /// Handles the complete logic for getting a historical workout plan by date.
    /// </summary>
    public async Task<DailyWorkoutPlanDto> GetWorkoutByDateAsync(int userId, int day, int month, int programNumber, string baseUrl)
    {
        if (day < 1)
            throw new ArgumentException("Invalid day number.");

        var activePrograms = await _programService.GetActiveProgramsAsync(userId);
        if (activePrograms.Count == 0)
            throw new KeyNotFoundException("No active program found.");

        int targetIndex = Math.Clamp(programNumber - 1, 0, activePrograms.Count - 1);
        var activeProgram = activePrograms[targetIndex];

        int totalPrograms = activePrograms.Count;
        int currentProgramNo = await _programService.GetProgramNumberAsync(userId, activeProgram.InstanceId);

        int templateDayNo = ((day - 1) % 7) + 1;
        int weekNo = ((day - 1) / 7) + 1;
        int monthNo = ((day - 1) / ProgramConstants.DaysPerCycle) + 1;

        var dayDef = await _context.WrkProgramTemplateDays
            .FirstOrDefaultAsync(d => d.ProgramId == activeProgram.ProgramId && d.DayNo == templateDayNo && d.WeekNo == weekNo);

        if (dayDef == null)
            throw new KeyNotFoundException($"Workout configuration not found for day {day}.");

        bool isRestDay = dayDef.DayType.Contains("REST", StringComparison.OrdinalIgnoreCase);

        var session = await _context.UsrUserWorkoutSessions
            .FirstOrDefaultAsync(s => s.UserId == userId
                                   && s.ProgramInstanceId == activeProgram.InstanceId
                                   && s.WorkoutDay == day);

        bool isCompleted = session?.Status?.ToUpper() == "COMPLETED";
        bool isSkipped = session?.Status?.ToUpper() == "SKIPPED";

        List<WorkoutExerciseDto> warmups = new();
        List<WorkoutExerciseDto> workouts = new();

        if (!isRestDay && session != null)
        {
            var allWorkouts = await _context.UsrUserSessionWorkouts
                .Include(sw => sw.Workout)
                .Where(sw => sw.SessionId == session.SessionId)
                .OrderBy(sw => sw.OrderNo)
                .ToListAsync();

            warmups = allWorkouts
                .Where(w => w.Workout != null && w.Workout.Category?.ToUpper() == "WARMUP")
                .Select(w => WorkoutMapper.ToWorkoutExerciseDto(w, baseUrl, isCompleted))
                .ToList();

            workouts = allWorkouts
                .Where(w => w.Workout != null && w.Workout.Category?.ToUpper() != "WARMUP")
                .Select(w => WorkoutMapper.ToWorkoutExerciseDto(w, baseUrl, isCompleted))
                .ToList();
        }

        var template = await _context.WrkProgramTemplates
            .FirstOrDefaultAsync(t => t.ProgramId == activeProgram.ProgramId);

        // Determine the status for display
        string status = "NOT_STARTED";
        if (isRestDay && day <= activeProgram.CurrentDayNo)
            status = "COMPLETED";
        else if (isCompleted)
            status = "COMPLETED";
        else if (isSkipped)
            status = "SKIPPED";
        else if (day < activeProgram.CurrentDayNo)
            status = "SKIPPED";
        else if (day == activeProgram.CurrentDayNo)
            status = "PENDING";
        else
            status = "NOT_STARTED";

        var programDto = WorkoutMapper.BuildProgramDto(activeProgram, currentProgramNo, totalPrograms, monthNo, weekNo, day);

        // Use the Mapper for a clean, consistent DTO response
        return WorkoutMapper.BuildDailyWorkoutPlanDto(
            day,
            dayDef.DayType,
            status,
            template?.FitnessLevel,
            WorkoutMapper.GetStatusMessage(status),
            false, // Historical days cannot be skipped
            null,  // No skip message for history
            session?.SessionId ?? 0,
            programDto,
            warmups,
            workouts
        );
    }

    /// <summary>
    /// Handles the complete logic for completing/skipping a workout session.
    /// MULTI-PROGRAM SAFE: Per-instance ang lahat ng checks at advancement.
    /// </summary>
    public async Task<WorkoutSessionResultDto> CompleteSessionAsync(int userId, WorkoutSessionCompleteDto req, DateOnly todayDateOnly)
    {
        bool isSkipped = req.Status.ToUpper() == "SKIPPED";

        // RESOLUTION ORDER — SessionId (source of truth) → ProgramNumber fallback ──
        UsrUserWorkoutSession? session = null;
        UsrUserProgramInstance activeProgram;

        if (req.SessionId > 0)
        {
            session = await _context.UsrUserWorkoutSessions
                .FirstOrDefaultAsync(s => s.SessionId == req.SessionId && s.UserId == userId);
        }

        if (session != null)
        {
            // Alam natin ang exact na program mula sa session mismo
            activeProgram = await _context.UsrUserProgramInstances
                .Include(p => p.Program)
                .FirstOrDefaultAsync(p => p.InstanceId == session.ProgramInstanceId)
                ?? throw new KeyNotFoundException("Program instance not found for session.");

            if (activeProgram.Status != "ACTIVE")
                throw new InvalidOperationException("Program is no longer active.");
        }
        else
        {
            // Fallback: resolve by ProgramNumber (para sa legacy/rest-day calls)
            var activePrograms = await _programService.GetActiveProgramsAsync(userId);
            if (activePrograms.Count == 0) throw new KeyNotFoundException("No active program found.");
            int targetIndex = Math.Clamp(req.ProgramNumber - 1, 0, activePrograms.Count - 1);
            activeProgram = activePrograms[targetIndex];
        }

        int originalDay = session?.WorkoutDay ?? activeProgram.CurrentDayNo;

        // Resolve the actual plan date for this day in the program's cycle (not wall clock date)
        var sessionPlanDate = await ResolvePlanDateAsync(activeProgram.CycleNo, originalDay, todayDateOnly);

        // Kung hindi pa naka-load ang session via SessionId, hanapin per instance
        session ??= await _context.UsrUserWorkoutSessions
            .FirstOrDefaultAsync(s => s.UserId == userId
                                   && s.ProgramInstanceId == activeProgram.InstanceId
                                   && s.WorkoutDay == originalDay);

        if (session != null && (session.Status?.ToUpper() == "COMPLETED" || session.Status?.ToUpper() == "SKIPPED"))
        {
            return new WorkoutSessionResultDto
            {
                Message = $"This workout has already been {session.Status.ToLower()}.",
                CurrentDay = originalDay,
                NextDay = activeProgram.CurrentDayNo,
                IsProgramFinished = activeProgram.Status == "COMPLETED",
                Status = session.Status,
                WasSkipped = session.Status?.ToUpper() == "SKIPPED",
            };
        }

        // ── PER-INSTANCE calendar check (iwas collision ng 2 programs sa iisang araw) ──
        var existingCalendar = await GetWorkoutCalendarAsync(userId, sessionPlanDate, activeProgram.InstanceId);
        if (existingCalendar?.Status == "DONE")
        {
            // Grateful return na lang instead of throwing, para hindi ma-break ang flow ng app
            return new WorkoutSessionResultDto
            {
                Message = "This workout has already been completed.",
                CurrentDay = originalDay,
                NextDay = activeProgram.CurrentDayNo,
                IsProgramFinished = activeProgram.Status == "COMPLETED",
                Status = "COMPLETED",
                WasSkipped = false,
            };
        }

        int templateDayNo = ((originalDay - 1) % 7) + 1;
        var dayDef = await _context.WrkProgramTemplateDays
            .FirstOrDefaultAsync(d => d.ProgramId == activeProgram.ProgramId && d.DayNo == templateDayNo && d.WeekNo == 1);
        bool isRestDay = dayDef?.DayType?.Contains("REST", StringComparison.OrdinalIgnoreCase) ?? false;

        // ── Calendar row na may InstanceId + DayType (isolation per program) ──
        var workoutCalendar = await GetWorkoutCalendarAsync(userId, sessionPlanDate, activeProgram.InstanceId);
        string workoutStatus = isSkipped ? "SKIPPED" : "DONE";

        if (workoutCalendar == null)
        {
            _context.WktWorkoutCalendars.Add(new WktWorkoutCalendar
            {
                UserId = userId,
                InstanceId = activeProgram.InstanceId,   // KEY NA FIELD para sa isolation
                DayType = dayDef?.DayType,               // Para sa calendar UI at rest-day detection
                CycleId = activeProgram.CycleNo,
                PlanDate = sessionPlanDate,
                WeekNo = ((originalDay - 1) / 7) + 1,
                DayNo = originalDay,
                TemplateId = 1,
                VariationCode = "A",
                IsWorkoutDay = !isRestDay,
                Status = workoutStatus,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        else
        {
            if (workoutCalendar.Status == "DONE")
            {
                // Graceful return instead of throw
                return new WorkoutSessionResultDto
                {
                    Message = "Workout already marked as DONE.",
                    CurrentDay = originalDay,
                    NextDay = activeProgram.CurrentDayNo,
                    IsProgramFinished = activeProgram.Status == "COMPLETED",
                    Status = "COMPLETED",
                    WasSkipped = false,
                };
            }
            workoutCalendar.Status = workoutStatus;
            workoutCalendar.UpdatedAt = DateTime.UtcNow;
        }

        if (!isRestDay)
        {
            if (session == null && !isSkipped)
            {
                _context.UsrUserWorkoutSessions.Add(new UsrUserWorkoutSession
                {
                    UserId = userId,
                    ProgramInstanceId = activeProgram.InstanceId,
                    WorkoutDay = originalDay,
                    Status = "COMPLETED",
                    StartedAt = DateTime.UtcNow.AddMinutes(-(req.TotalMinutes > 0 ? req.TotalMinutes : 30)),
                    CompletedAt = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow,
                });
            }
            else if (session != null)
            {
                session.Status = isSkipped ? "SKIPPED" : "COMPLETED";
                session.CompletedAt = DateTime.UtcNow;
                if (!isSkipped && req.TotalMinutes > 0)
                    session.StartedAt = DateTime.UtcNow.AddMinutes(-req.TotalMinutes);
            }
        }

        await _context.SaveChangesAsync();

        if (!isSkipped && req.TotalCalories > 0)
        {
            int caloriesToLog = (int)Math.Round(Convert.ToDouble(req.TotalCalories));
            int minutesToLog = req.TotalMinutes > 0 ? req.TotalMinutes : 30;
            await UpsertActivitySummaryAsync(userId, sessionPlanDate, caloriesToLog, minutesToLog);
        }

        // ── I-PASS ANG INSTANCEID para isolated ang advancement ──
        await _progressionService.TryAdvanceAsync(userId, sessionPlanDate, activeProgram.InstanceId);

        // ── Re-fetch ang PAREHONG instance (hindi first-ACTIVE) ──
        var updatedProgram = await _context.UsrUserProgramInstances
            .FirstOrDefaultAsync(p => p.InstanceId == activeProgram.InstanceId);

        bool advanced = updatedProgram!.CurrentDayNo > originalDay;
        int nextDay = advanced ? updatedProgram.CurrentDayNo : originalDay + 1;

        string message = isSkipped ? $"Day {originalDay} skipped." : isRestDay ? "Rest day completed!" : $"🎉 Great job! Day {originalDay} completed!";
        if (advanced) message += $" Moving to Day {nextDay}!";
        else message += " Complete nutrition to unlock the next day!";

        return new WorkoutSessionResultDto
        {
            Message = message,
            CurrentDay = originalDay,
            NextDay = nextDay,
            IsProgramFinished = activeProgram.Status == "COMPLETED",
            Status = isSkipped ? "SKIPPED" : (isRestDay ? "REST_COMPLETED" : "COMPLETED"),
            WasSkipped = isSkipped,
            SkipMessage = isSkipped ? "Try not to skip too many days for best results." : null,
            TotalCalories = req.TotalCalories
        };
    }

    // ==========================================
    // WORKOUT SESSION & HISTORY LOGIC
    // ==========================================
    public async Task<object> CanSkipTodayAsync(int userId, int programNumber = 1)
    {
        var activePrograms = await _programService.GetActiveProgramsAsync(userId);
        if (activePrograms.Count == 0)
            return new { canSkip = false, reason = "No active program", currentDay = 0 };

        int targetIndex = Math.Clamp(programNumber - 1, 0, activePrograms.Count - 1);
        var activeProgram = activePrograms[targetIndex];

        int templateDayNo = ((activeProgram.CurrentDayNo - 1) % 7) + 1;
        var dayDef = await _context.WrkProgramTemplateDays
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.ProgramId == activeProgram.ProgramId && d.DayNo == templateDayNo && d.WeekNo == 1);

        bool isRestDay = dayDef?.DayType?.Contains("REST", StringComparison.OrdinalIgnoreCase) ?? false;

        var session = await _context.UsrUserWorkoutSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId
                                   && s.ProgramInstanceId == activeProgram.InstanceId
                                   && s.WorkoutDay == activeProgram.CurrentDayNo);

        bool alreadyProcessed = session != null &&
            (session.Status?.ToUpper() == "COMPLETED" || session.Status?.ToUpper() == "SKIPPED");

        return new
        {
            canSkip = !isRestDay && !alreadyProcessed,
            isRestDay = isRestDay,
            alreadyProcessed = alreadyProcessed,
            currentDay = activeProgram.CurrentDayNo,
            message = isRestDay ? "Rest days cannot be skipped" :
                      alreadyProcessed ? "This day has already been processed" :
                      "You can skip this workout if needed"
        };
    }

    /// <summary>
    /// Gets workout history for a SPECIFIC program instance.
    /// </summary>
    public async Task<object> GetWorkoutHistoryAsync(int userId, int programNumber = 1)
    {
        var activePrograms = await _programService.GetActiveProgramsAsync(userId);
        if (activePrograms.Count == 0)
            return new List<object>();

        int targetIndex = Math.Clamp(programNumber - 1, 0, activePrograms.Count - 1);
        var activeProgram = activePrograms[targetIndex];

        return await _context.UsrUserWorkoutSessions
            .AsNoTracking()
            .Where(s => s.ProgramInstanceId == activeProgram.InstanceId)
            .OrderBy(s => s.WorkoutDay)
            .Select(s => new
            {
                s.WorkoutDay,
                s.Status,
                s.CompletedAt,
                s.StartedAt
            })
            .ToListAsync();
    }

    public async Task<object> GetSessionDetailsAsync(int sessionId, int userId)
    {
        var session = await _context.UsrUserWorkoutSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.UserId == userId);

        if (session == null)
            throw new KeyNotFoundException("Session not found");

        var workouts = await _context.UsrUserSessionWorkouts
            .AsNoTracking()
            .Include(sw => sw.Workout)
            .Where(sw => sw.SessionId == sessionId)
            .OrderBy(sw => sw.OrderNo)
            .Select(sw => new
            {
                sw.SessionWorkoutId,
                sw.WorkoutId,
                WorkoutName = sw.Workout != null ? sw.Workout.WorkoutName : "Unknown",
                sw.Sets,
                sw.Reps,
                sw.OrderNo,
                sw.LoadKg
            })
            .ToListAsync();

        return new
        {
            sessionId = session.SessionId,
            workoutDay = session.WorkoutDay,
            status = session.Status,
            startedAt = session.StartedAt,
            completedAt = session.CompletedAt,
            workouts = workouts
        };
    }

    // ── Private Helpers (Moved from Controller) ──────────────────────────────
    private async Task EnsureCalendarEntryExistsAsync(int cycleNo, int dayNo, int currentDayNo, bool isRestDay)
    {
        var existingCalendar = await _context.NtrMealPlanCalendars.
            FirstOrDefaultAsync(c => c.CycleId == cycleNo && c.DayNo == dayNo);
        if (existingCalendar != null) return;

        // Derive from Day 1 anchor instead of DateTime.UtcNow
        var day1 = await _context.NtrMealPlanCalendars.AsNoTracking()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CycleId == cycleNo && c.DayNo == 1);
        var baseDate = day1?.PlanDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        _context.NtrMealPlanCalendars.Add(new NtrMealPlanCalendar
        {
            CycleId = cycleNo,
            PlanDate = baseDate.AddDays(dayNo - 1),  // pure arithmetic from Day 1
            WeekNo = ((dayNo - 1) / 7) + 1,
            DayNo = dayNo,
            TemplateId = 1,
            VariationCode = "A",
            IsWorkoutDay = !isRestDay,
            Status = isRestDay ? "DONE" : "PENDING",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
    }

    private async Task UpsertActivitySummaryAsync(int userId, DateOnly logDate, int caloriesBurned, int totalMinutes)
    {
        var existingSummary = await _context.ActActivitySummaries.FirstOrDefaultAsync(a => a.UserId == userId && a.LogDate == logDate);
        if (existingSummary != null)
        {
            existingSummary.CaloriesBurned += caloriesBurned;
            existingSummary.TotalMinutes += totalMinutes;
            existingSummary.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            _context.ActActivitySummaries.Add(new ActActivitySummary { UserId = userId, LogDate = logDate, CaloriesBurned = caloriesBurned, TotalMinutes = totalMinutes, UpdatedAt = DateTime.UtcNow });
        }
        await _context.SaveChangesAsync();
    }
}