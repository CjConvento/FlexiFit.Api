using System.Text.Json.Serialization;

namespace FlexiFit.Api.Dtos;

/// <summary>
/// Generic paged result para sa admin list endpoints.
/// Pumapalit sa anonymous `new { data, total, page, pageSize, totalPages }`
/// sa GetFoodsAsync / GetWorkoutsAsync.
/// Wire format preserved: lowercase katulad ng dating anonymous properties.
/// </summary>
public class PagedResultDto<T>
{
    [JsonPropertyName("data")]
    public List<T> Data { get; set; } = new();

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }
}
