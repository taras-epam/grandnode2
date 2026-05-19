using Grand.Domain;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Models;

namespace Widgets.ActivityTracking.Services;

public interface IActivityTrackingService
{
    Task SaveEventsAsync(IList<UserActivityEvent> events);

    Task<IPagedList<UserActivityEvent>> GetEventsAsync(
        string customerId = null,
        string storeId = null,
        string eventType = null,
        DateTime? from = null,
        DateTime? to = null,
        int pageIndex = 0,
        int pageSize = 50);

    Task<IList<ActivitySummaryItem>> GetSummaryAsync(
        string storeId, DateTime from, DateTime to);

    Task PurgeExpiredEventsAsync(int retentionDays = 90);

    Task<byte[]> ExportToCsvAsync(
        string storeId, DateTime from, DateTime to,
        IList<string> eventTypes = null);
}
