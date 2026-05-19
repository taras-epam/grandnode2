using Grand.Domain;

namespace Widgets.ActivityTracking.Domain;

public class UserActivityEvent : BaseEntity
{
    public string CustomerId { get; set; }
    public string StoreId { get; set; }
    public string SessionId { get; set; }
    public string EventType { get; set; }
    public string PageUrl { get; set; }
    public string PageTitle { get; set; }
    public int? ScrollDepthPercent { get; set; }
    public int? TimeOnPageSeconds { get; set; }
    public string ProductId { get; set; }
    public string ProductName { get; set; }
    public string VariantId { get; set; }
    public string SearchQuery { get; set; }
    public string CategoryId { get; set; }
    public string FilterApplied { get; set; }
    public string UserAgent { get; set; }
    public string IpAddress { get; set; }
}
