using System.Text.Json.Serialization;

namespace FlexiFit.Api.Dtos;

/// <summary>
/// Response para sa DELETE /api/mobile/debug/reset-onboarding/{userId}.
/// Pumapalit sa anonymous `new { message = ... }` returns ng ResetOnboardingAsync.
/// </summary>
public class ResetResponse
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    /// <summary>True lang kapag natuluyan ang cascading delete. (Additive sa wire format — safe para sa existing clients.)</summary>
    [JsonPropertyName("success")]
    public bool Success { get; set; }
}
