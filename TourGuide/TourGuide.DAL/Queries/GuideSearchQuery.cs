namespace TourGuide.DAL.Queries;

public class GuideSearchQuery
{
    public string? Name { get; set; }
    public string? CountryCode { get; set; }
    public int? LanguageId { get; set; }
    public int? SpecializationId { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; }
}
