using System.Text.Json.Serialization;
namespace FlexiFit.Api.Dtos;

public class OnboardingCompleteResponse
{
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;
}