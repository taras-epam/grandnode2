using Grand.Business.Core.Interfaces.Customers;
using Grand.Data;
using Grand.Domain;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Models;

namespace Widgets.ActivityTracking.Services;

public class ActivityTrackingService : IActivityTrackingService
{
    private readonly IRepository<UserActivityEvent> _repository;
    private readonly ICustomerService _customerService;

    public ActivityTrackingService(
        IRepository<UserActivityEvent> repository,
        ICustomerService customerService)
    {
        _repository = repository;
        _customerService = customerService;
    }

    public async Task SaveEventsAsync(IList<UserActivityEvent> events)
    {
        if (events == null || events.Count == 0)
            return;

        foreach (var evt in events)
            await _repository.InsertAsync(evt);
    }

    public async Task<IPagedList<UserActivityEvent>> GetEventsAsync(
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

        return await PagedList<UserActivityEvent>.Create(query, pageIndex, pageSize);
    }

    public Task<IList<ActivitySummaryItem>> GetSummaryAsync(string storeId, DateTime from, DateTime to)
    {
        var query = _repository.Table
            .Where(x => x.StoreId == storeId && x.CreatedOnUtc >= from && x.CreatedOnUtc <= to);

        var summary = query
            .GroupBy(x => x.EventType)
            .Select(g => new ActivitySummaryItem { EventType = g.Key, Count = g.Count() })
            .ToList();

        return Task.FromResult<IList<ActivitySummaryItem>>(summary);
    }

    public async Task PurgeExpiredEventsAsync(int retentionDays = 90)
    {
        var cutoff = DateTime.UtcNow.AddDays(-retentionDays);
        var expired = _repository.Table.Where(x => x.CreatedOnUtc < cutoff).ToList();
        foreach (var evt in expired)
            await _repository.DeleteAsync(evt);
    }

    public async Task<byte[]> ExportToCsvAsync(
        string storeId, DateTime from, DateTime to, IList<string> eventTypes = null)
    {
        var query = _repository.Table
            .Where(x => x.StoreId == storeId && x.CreatedOnUtc >= from && x.CreatedOnUtc <= to);

        if (eventTypes != null && eventTypes.Any())
            query = query.Where(x => eventTypes.Contains(x.EventType));

        var rows = query.OrderBy(x => x.CreatedOnUtc).ToList();

        var customerIds = rows.Select(r => r.CustomerId).Distinct().ToList();
        var customerEmails = new Dictionary<string, string>();
        foreach (var id in customerIds)
        {
            if (!string.IsNullOrEmpty(id))
            {
                var customer = await _customerService.GetCustomerById(id);
                customerEmails[id] = customer?.Email ?? "";
            }
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("timestamp,customerId,customerEmail,sessionId,eventType,pageUrl,productId,productName,searchQuery,scrollDepthPercent,timeOnPageSeconds");

        foreach (var e in rows)
        {
            sb.AppendLine(string.Join(",",
                e.CreatedOnUtc.ToString("o"),
                Escape(e.CustomerId),
                Escape(customerEmails.GetValueOrDefault(e.CustomerId, "")),
                Escape(e.SessionId),
                Escape(e.EventType),
                Escape(e.PageUrl),
                Escape(e.ProductId),
                Escape(e.ProductName),
                Escape(e.SearchQuery),
                e.ScrollDepthPercent?.ToString() ?? "",
                e.TimeOnPageSeconds?.ToString() ?? ""));
        }

        return System.Text.Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}
