using Widgets.ActivityTracking.Domain;

namespace Widgets.ActivityTracking.Models;

public class ActivitySummaryItem
{
    public string EventType { get; set; }
    public int Count { get; set; }
}

public class ActivityReportModel
{
    public IList<ActivitySummaryItem> Summary { get; set; } = new List<ActivitySummaryItem>();
    public DateTime From { get; set; } = DateTime.UtcNow.AddDays(-30);
    public DateTime To { get; set; } = DateTime.UtcNow;
}

public class EventLogModel
{
    public IList<UserActivityEvent> Events { get; set; } = new List<UserActivityEvent>();
    public int PageIndex { get; set; }
    public int PageSize { get; set; } = 50;
    public int TotalCount { get; set; }
    public string FilterCustomerId { get; set; }
    public string FilterEventType { get; set; }
    public DateTime? FilterFrom { get; set; }
    public DateTime? FilterTo { get; set; }
}

public class ByCustomerModel
{
    public string CustomerEmail { get; set; }
    public IList<UserActivityEvent> Events { get; set; } = new List<UserActivityEvent>();
}

public class ExportModel
{
    public string StoreId { get; set; }
    public DateTime From { get; set; } = DateTime.UtcNow.AddDays(-30);
    public DateTime To { get; set; } = DateTime.UtcNow;
    public IList<string> EventTypes { get; set; } = new List<string>();
}

public class TrackerConfigModel
{
    public string Endpoint { get; set; }
    public int FlushIntervalSeconds { get; set; }
    public int MaxBatchSize { get; set; }
}
