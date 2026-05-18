using Grand.Data;
using Grand.Domain;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Models;

namespace Widgets.ActivityTracking.Services;

public class ActivityTrackingService : IActivityTrackingService
{
    private readonly IRepository<UserActivityEvent> _repository;

    public ActivityTrackingService(IRepository<UserActivityEvent> repository)
    {
        _repository = repository;
    }

    public async Task SaveEventsAsync(IList<UserActivityEvent> events)
    {
        if (events == null || events.Count == 0)
            return;

        foreach (var evt in events)
            await _repository.InsertAsync(evt);
    }

    public Task<IPagedList<UserActivityEvent>> GetEventsAsync(
        string customerId = null, string storeId = null, string eventType = null,
        DateTime? from = null, DateTime? to = null, int pageIndex = 0, int pageSize = 50)
        => throw new NotImplementedException();

    public Task<IList<ActivitySummaryItem>> GetSummaryAsync(string storeId, DateTime from, DateTime to)
        => throw new NotImplementedException();

    public Task PurgeExpiredEventsAsync(int retentionDays = 90)
        => throw new NotImplementedException();

    public Task<byte[]> ExportToCsvAsync(string storeId, DateTime from, DateTime to, IList<string> eventTypes = null)
        => throw new NotImplementedException();
}
