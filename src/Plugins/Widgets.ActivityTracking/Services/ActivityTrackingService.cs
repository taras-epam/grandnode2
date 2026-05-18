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
    {
        var query = _repository.Table;

        if (!string.IsNullOrEmpty(customerId))
            query = query.Where(x => x.CustomerId == customerId);

        if (!string.IsNullOrEmpty(storeId))
            query = query.Where(x => x.StoreId == storeId);

        if (!string.IsNullOrEmpty(eventType))
            query = query.Where(x => x.EventType == eventType);

        if (from.HasValue)
            query = query.Where(x => x.CreatedOnUtc >= from.Value);

        if (to.HasValue)
            query = query.Where(x => x.CreatedOnUtc <= to.Value);

        query = query.OrderByDescending(x => x.CreatedOnUtc);

        var totalCount = query.Count();
        var items = query.Skip(pageIndex * pageSize).Take(pageSize).ToList();

        return Task.FromResult<IPagedList<UserActivityEvent>>(
            new PagedList<UserActivityEvent>(items, pageIndex, pageSize, totalCount));
    }

    public Task<IList<ActivitySummaryItem>> GetSummaryAsync(string storeId, DateTime from, DateTime to)
        => throw new NotImplementedException();

    public Task PurgeExpiredEventsAsync(int retentionDays = 90)
        => throw new NotImplementedException();

    public Task<byte[]> ExportToCsvAsync(string storeId, DateTime from, DateTime to, IList<string> eventTypes = null)
        => throw new NotImplementedException();
}
