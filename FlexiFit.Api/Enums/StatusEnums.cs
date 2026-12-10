using System.Text.Json.Serialization;

namespace FlexiFit.Api.Enums;

/// <summary>
/// User account status. Fixes "Active" vs "ACTIVE" case mismatch bug.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum UserStatus
{
    ACTIVE,
    PENDING,
    NEW
}

/// <summary>
/// Workout session status.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SessionStatus
{
    PENDING,
    COMPLETED,
    SKIPPED
}

/// <summary>
/// Workout calendar day status.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum WorkoutCalendarStatus
{
    PENDING,
    COMPLETED,
    SKIPPED,
    NOT_STARTED,
    DONE
}

/// <summary>
/// Nutrition goal.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Goal
{
    LOSE,
    GAIN,
    MAINTAIN
}

/// <summary>
/// Dietary type.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DietType
{
    BALANCED,
    KETO,
    HIGH_PROTEIN,
    VEGAN,
    VEGETARIAN,
    LACTOSE_FREE
}

/// <summary>
/// Activity level.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityLevel
{
    SEDENTARY,
    LIGHTLY_ACTIVE,
    ACTIVE,
    VERY_ACTIVE
}

/// <summary>
/// Gender.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Gender
{
    MALE,
    FEMALE,
    OTHER
}

/// <summary>
/// Fitness level.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FitnessLevel
{
    BEGINNER,
    INTERMEDIATE,
    ADVANCED,
    REHAB_LEVEL
}