# Widgets.ActivityTracking Plugin — Design Spec

**Date:** 2026-05-18  
**Status:** Approved  
**Author:** Taras Mahera (brainstormed with Claude Code)

---

## 1. Overview

`Widgets.ActivityTracking` is a GrandNode 2 widget plugin that captures detailed behavioural events from logged-in storefront customers, batches them in the browser, and POSTs them to a backend endpoint for persistent storage in MongoDB. The data is surfaced through an admin dashboard (Overview, Event Log, By Customer, Export tabs) and a CSV export API.

This is first-party analytics — no external tracking service, no consent cookie required.

---

## 2. Scope

### In scope
- Page-level events: page view, page exit (with scroll depth + time on page)
- Product interactions: product view, image zoom, variant selection, add-to-cart, add-to-wishlist
- Navigation behaviour: search performed, category viewed, filter applied
- Logged-in customers only — anonymous sessions are discarded
- Admin dashboard with four tabs: Overview, Event Log, By Customer, Export
- CSV export
- Configurable flush interval, batch size, and data retention period
- MongoDB TTL index for automatic retention enforcement

### Out of scope
- Anonymous visitor tracking / session stitching
- Cookie consent integration
- Real-time streaming / WebSocket push
- JS unit tests
- External BI integrations (raw data is accessible via export for downstream tools)

---

## 3. Architecture

The plugin follows the **Slider plugin pattern**: domain entity → repository → service layer → widget component + admin controllers.

```
src/Plugins/Widgets.ActivityTracking/
├── Manifest.cs
├── StartupApplication.cs
├── ActivityTrackingPlugin.cs
├── ActivityTrackingProvider.cs
├── ActivityTrackingDefaults.cs
├── ActivityTrackingSettings.cs
├── Domain/
│   └── UserActivityEvent.cs
├── Services/
│   ├── IActivityTrackingService.cs
│   └── ActivityTrackingService.cs
├── Components/
│   └── WidgetsActivityTrackingViewComponent.cs
├── Models/
│   ├── ConfigurationModel.cs
│   ├── ActivityEventDto.cs
│   └── ActivityReportModel.cs
├── Areas/Admin/
│   ├── Controllers/
│   │   ├── ActivityTrackingConfigController.cs
│   │   └── ActivityTrackingReportController.cs
│   └── Views/
│       ├── ActivityTrackingConfig/
│       │   └── Configure.cshtml
│       └── ActivityTrackingReport/
│           ├── Index.cshtml
│           ├── _EventLog.cshtml
│           ├── _ByCustomer.cshtml
│           └── _Export.cshtml
├── Controllers/
│   └── ActivityTrackingController.cs
└── wwwroot/js/
    └── activity-tracker.js
```

### Data flow

```
Browser (activity-tracker.js)
  → queues events in memory
  → flushes via fetch (interval) or sendBeacon (page unload)
  → POST /activity/track

ActivityTrackingController.Track()
  → validates batch (FluentValidation, max 50 events)
  → stamps CustomerId (from IWorkContext), StoreId, IpAddress, CreatedOnUtc
  → calls IActivityTrackingService.SaveEventsAsync()
  → returns 200 OK (or 204 if anonymous)

MongoDB collection: UserActivityEvent
  → TTL index on CreatedOnUtc enforces retention

Admin dashboard
  → ActivityTrackingReportController reads via IActivityTrackingService
  → Overview: GetSummaryAsync()
  → Event Log / By Customer: GetEventsAsync() → IPagedList
  → Export: ExportToCsvAsync() → streamed CSV response
```

---

## 4. Domain Entity

```csharp
// Domain/UserActivityEvent.cs
public class UserActivityEvent : BaseEntity
{
    public string CustomerId { get; set; }
    public string StoreId { get; set; }
    public string SessionId { get; set; }       // browser tab GUID, set by JS
    public string EventType { get; set; }        // see constants in ActivityTrackingDefaults

    public string PageUrl { get; set; }          // relative URL
    public string PageTitle { get; set; }

    // Page-level (populated on page_exit)
    public int? ScrollDepthPercent { get; set; }
    public int? TimeOnPageSeconds { get; set; }

    // Product interaction
    public string ProductId { get; set; }
    public string ProductName { get; set; }
    public string VariantId { get; set; }

    // Navigation / search
    public string SearchQuery { get; set; }
    public string CategoryId { get; set; }
    public string FilterApplied { get; set; }

    // Stamped server-side
    public string UserAgent { get; set; }
    public string IpAddress { get; set; }
}
```

### Event type constants (`ActivityTrackingDefaults`)

| Constant | String value |
|---|---|
| `PageView` | `"page_view"` |
| `PageExit` | `"page_exit"` |
| `ProductView` | `"product_view"` |
| `ProductImageZoom` | `"product_image_zoom"` |
| `VariantSelected` | `"variant_selected"` |
| `AddToCart` | `"add_to_cart"` |
| `AddToWishlist` | `"add_to_wishlist"` |
| `SearchPerformed` | `"search_performed"` |
| `CategoryViewed` | `"category_viewed"` |
| `FilterApplied` | `"filter_applied"` |

### MongoDB indexes

| Index | Purpose |
|---|---|
| `{ CustomerId: 1, CreatedOnUtc: -1 }` | Customer history queries |
| `{ EventType: 1, CreatedOnUtc: -1 }` | Event type aggregations |
| `{ StoreId: 1, CreatedOnUtc: -1 }` | Store-scoped queries |
| TTL on `CreatedOnUtc` (value = `RetentionDays`) | Automatic purge |

---

## 5. Settings

```csharp
// ActivityTrackingSettings.cs — implements ISettings
public class ActivityTrackingSettings : ISettings
{
    public bool IsEnabled { get; set; } = true;
    public int FlushIntervalSeconds { get; set; } = 5;
    public int MaxBatchSize { get; set; } = 50;
    public int RetentionDays { get; set; } = 90;
}
```

When `RetentionDays` changes in the admin config, the controller drops and recreates the TTL index. If that fails, the error is logged and the old TTL remains in effect; a warning is displayed to the admin.

---

## 6. Service Interface

```csharp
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

    Task PurgeExpiredEventsAsync();   // manual fallback; TTL index is primary mechanism

    Task<byte[]> ExportToCsvAsync(
        string storeId, DateTime from, DateTime to,
        IList<string> eventTypes = null);
}

// Used by Overview tab
public class ActivitySummaryItem
{
    public string EventType { get; set; }
    public int Count { get; set; }
}
```

---

## 7. Public Track Endpoint

**Route:** `POST /activity/track`  
**Controller:** `ActivityTrackingController` (storefront area)

Behaviour:
1. If plugin is disabled (`IsEnabled = false`), return `204 No Content`.
2. If customer is not authenticated, return `204 No Content` — silently discard.
3. Validate request body with FluentValidation: list must not be empty, max `MaxBatchSize` items, each event must have a non-empty `EventType` and `PageUrl`.
4. For each event: copy allowed fields from DTO, stamp `CustomerId`, `StoreId`, `IpAddress`, `UserAgent`, `CreatedOnUtc` server-side.
5. Call `SaveEventsAsync()`. On exception, log at `Error` level and return `200 OK` anyway — tracking failures must not surface to the storefront.
6. Return `200 OK` with no body.

**DTO:**
```csharp
public class ActivityEventDto
{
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
}
```

---

## 8. Frontend — activity-tracker.js

The widget view component renders an inline config block followed by a script tag on every storefront page:

```html
<script>
  window._activityTrackerConfig = {
    endpoint: '/activity/track',
    flushInterval: 5,
    maxBatchSize: 50,
    enabled: true
  };
</script>
<script src="/Plugins/Widgets.ActivityTracking/js/activity-tracker.js"></script>
```

The script is injected into widget zones `body_end_html_tag_before` and `clean_body_end_html_tag_before` (same as Google Analytics plugin).

### Event capture hooks

| Browser signal | Event(s) produced |
|---|---|
| Page load | `page_view` |
| `visibilitychange` (hidden) / `beforeunload` | `page_exit` with accumulated scroll depth + time on page |
| Scroll (throttled; fires at 25/50/75/100% thresholds) | Updates internal max depth — emitted only on `page_exit` |
| Click on `[data-productid]` or product detail page load | `product_view` |
| Click on image zoom trigger | `product_image_zoom` |
| `change` on variant/attribute `<select>` | `variant_selected` |
| Click on add-to-cart button | `add_to_cart` |
| Click on add-to-wishlist button | `add_to_wishlist` |
| Search form submit | `search_performed` (query from input value) |
| Category page load (URL pattern) | `category_viewed` |
| Filter/facet change | `filter_applied` |

Selectors match GrandNode's existing Razor markup. If a selector is absent on a given page, the event is simply not captured — no JS errors.

### Batching

```
queue = []
sessionId = crypto.randomUUID()            // one per tab session

on event captured → queue.push(event)
on interval (flushInterval seconds) → flush()
on visibilitychange=hidden / beforeunload → flush() via navigator.sendBeacon()

flush():
  if queue.length === 0 → return
  batch = queue.splice(0, maxBatchSize)
  if sendBeacon available and page unloading → navigator.sendBeacon(endpoint, JSON)
  else → fetch(endpoint, { method:'POST', body:JSON, keepalive:true })
  errors swallowed silently
```

Entire tracker init is wrapped in `try/catch`; any startup error fails silently.

---

## 9. Admin Dashboard

**Route base:** `/Admin/ActivityTrackingReport/`

Four tabs, all rendered as AJAX partials loaded into a single shell view (`Index.cshtml`):

### Overview tab
- Date range picker (default: last 30 days)
- Summary tiles: Page Views, Product Views, Add-to-Cart, Searches (counts via `GetSummaryAsync`)
- Top 10 viewed products table (product name, view count, add-to-cart count)
- Top 10 search queries table (query, count)

### Event Log tab
- Filter bar: customer email, event type dropdown, date range
- Paginated table: timestamp, customer email, event type (colour-coded badge), page URL / product name, session ID
- Served by `GetEventsAsync()` → `IPagedList`

### By Customer tab
- Customer email search input
- On submit: full event timeline for that customer, ordered chronologically, grouped by session ID
- Useful for support lookups and understanding individual journeys

### Export tab
- Store selector (multi-store)
- Date range picker
- Event type multi-select checkboxes
- "Download CSV" button → calls `ExportToCsvAsync()` → streamed `text/csv` response
- CSV columns: `timestamp`, `customerId`, `customerEmail`, `sessionId`, `eventType`, `pageUrl`, `productId`, `productName`, `searchQuery`, `scrollDepthPercent`, `timeOnPageSeconds`

### Settings page
**Route:** `/Admin/ActivityTrackingConfig/Configure`  
Fields: Enable/disable toggle, Flush Interval (seconds), Max Batch Size, Retention Days.  
On save: if `RetentionDays` changed, recreates TTL index.

---

## 10. Error Handling

| Scenario | Behaviour |
|---|---|
| JS error at init | Silently caught; no storefront impact |
| JS selector not found | Event not captured; no error |
| fetch/sendBeacon failure | Silently swallowed; events lost for that batch |
| Track endpoint — anonymous customer | `204 No Content`; batch discarded |
| Track endpoint — oversized batch | `400 Bad Request` (FluentValidation) |
| Track endpoint — MongoDB write failure | Logged at `Error`; returns `200 OK` to client |
| Plugin disabled | `204 No Content` from endpoint; JS config `enabled:false` skips all hooks |
| TTL index recreation failure | Logged at `Error`; warning shown in admin; old TTL remains |

---

## 11. Install / Uninstall

**Install:**
- Create default `ActivityTrackingSettings`
- Create MongoDB indexes (3 compound + 1 TTL)
- Register localisation strings for all admin labels

**Uninstall:**
- Delete `ActivityTrackingSettings`
- Drop `UserActivityEvent` collection (or leave data — TBD based on preference)
- Remove localisation strings

---

## 12. Testing

Test project: `src/Tests/Grand.Plugins.ActivityTracking.Tests/`  
Framework: MSTest + Moq (matches existing test pattern).

| Area | Tests |
|---|---|
| `ActivityTrackingService.SaveEventsAsync` | Inserts correct number of docs; stamps are applied |
| `ActivityTrackingService.GetEventsAsync` | Filters by customerId, eventType, date range; pagination works |
| `ActivityTrackingService.ExportToCsvAsync` | Returns valid CSV bytes; correct column count |
| `ActivityTrackingController.Track` | Rejects anonymous; rejects oversized batch; returns 200 on write failure |
| `ActivityTrackingPlugin.Install` | Settings created; locales registered |

---

## 13. Open Questions / Deferred Decisions

- **On uninstall: drop collection or preserve data?** Default proposal: preserve data (admin can purge manually).
- **Anti-bot / rate limiting on `/activity/track`?** Not in scope for v1; can be added as middleware later.
- **Summary aggregation performance at high volume?** Current design uses live MongoDB aggregation. If it becomes slow, pre-aggregated summary documents (nightly scheduled task) can be layered on without changing the API surface.
