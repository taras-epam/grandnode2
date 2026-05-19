# Widgets.ActivityTracking Plugin

## Overview

A GrandNode 2 widget plugin that captures detailed user behavior events on the storefront and exposes admin dashboard reporting and analytics. Tracks 10 event types (page views, product interactions, cart/wishlist, search, category, filters) for registered customers only.

- **System Name:** `Widgets.ActivityTracking`
- **Version:** 1.0.0
- **Author:** grandnode team
- **Type:** Widget Plugin (`IWidgetProvider`)
- **Target Framework:** .NET 10.0

---

## Architecture

```
Client Layer (Browser)
├── activity-tracker.js          — autonomous JS tracker
└── Default.cshtml               — injects config, loads script

API Layer
├── POST /activity/track         — batch event ingest endpoint
└── ActivityEventDto             — request DTO

Business Logic
├── IActivityTrackingService
└── ActivityTrackingService      — LINQ queries + CSV export

Data Layer
├── UserActivityEvent            — MongoDB document
└── IRepository<UserActivityEvent>

Admin / Reporting
├── ActivityTrackingConfigController   — settings form
└── ActivityTrackingReportController   — 4 reporting views
```

---

## Configuration (ActivityTrackingSettings)

Store-scoped settings managed at `/Admin/ActivityTrackingConfig/Configure`.

| Setting | Type | Default | Purpose |
|---------|------|---------|---------|
| `IsEnabled` | bool | true | Master on/off switch |
| `FlushIntervalSeconds` | int | 5 | Browser batch flush interval |
| `MaxBatchSize` | int | 50 | Max events per POST request |
| `RetentionDays` | int | 90 | Auto-purge threshold |

---

## Data Model (UserActivityEvent)

MongoDB document stored per event.

| Field | Type | Notes |
|-------|------|-------|
| `CustomerId` | string | Customer reference |
| `StoreId` | string | Multi-store support |
| `SessionId` | string | Client UUID per browsing session |
| `EventType` | string | One of 10 event type constants |
| `PageUrl` | string | pathname + querystring |
| `PageTitle` | string | Document title |
| `ScrollDepthPercent` | int? | Max scroll % (page exit only) |
| `TimeOnPageSeconds` | int? | Time on page before exit |
| `ProductId` | string | Product-related events |
| `ProductName` | string | Cached for search indexing |
| `VariantId` | string | Selected variant/SKU |
| `SearchQuery` | string | User search term |
| `CategoryId` | string | Category view events |
| `FilterApplied` | string | Filter/facet name |
| `UserAgent` | string | Browser UA string |
| `IpAddress` | string | Client IP |
| `CreatedOnUtc` | DateTime | Inherited from BaseEntity |

**Event types** (from `ActivityTrackingDefaults`):
`page_view`, `page_exit`, `product_view`, `product_image_zoom`, `variant_selected`, `add_to_cart`, `add_to_wishlist`, `search_performed`, `category_viewed`, `filter_applied`

---

## Service Layer (IActivityTrackingService)

```csharp
Task SaveEventsAsync(IList<UserActivityEvent> events)
Task<IPagedList<UserActivityEvent>> GetEventsAsync(
    string customerId, string storeId, string eventType,
    DateTime? from, DateTime? to, int pageIndex, int pageSize)
Task<IList<ActivitySummaryItem>> GetSummaryAsync(
    string storeId, DateTime from, DateTime to)
Task PurgeExpiredEventsAsync(int retentionDays)
Task<byte[]> ExportToCsvAsync(
    string storeId, DateTime from, DateTime to, IList<string> eventTypes)
```

`ExportToCsvAsync` resolves customer emails via `ICustomerService`.

---

## Client-Side Tracker (activity-tracker.js)

Deferred script injected at bottom of `<body>`. Reads config from `window._activityTrackerConfig`.

**Tracked interactions:**
1. Page load → `page_view`
2. Tab hidden / `beforeunload` → `page_exit` (includes scroll depth + time on page)
3. `[data-productid]` present → `product_view`
4. `.zoom-thumb` / `[data-zoom]` click → `product_image_zoom`
5. `[data-attr-seid]` / variant select change → `variant_selected`
6. `.add-to-cart-button` click → `add_to_cart`
7. `.add-to-wishlist-button` click → `add_to_wishlist`
8. Form with `action*="search"` submit → `search_performed`
9. `/category/` in pathname → `category_viewed`
10. `.filterable-facets input` / `[data-filter]` change → `filter_applied`

**Delivery:**
- Events queued in-memory; flushed on interval, batch-size limit, or page exit
- Regular flush: `fetch()` with `keepalive: true` to `POST /activity/track`
- Page exit: `navigator.sendBeacon()` for reliability
- All errors silently suppressed to protect storefront

---

## API Endpoint

**POST `/activity/track`**

- Requires registered (non-guest) customer
- Validates plugin enabled for current store
- Validates batch size ≤ `MaxBatchSize`
- Rejects events missing `EventType` or `PageUrl`
- Always returns HTTP 200 (errors logged server-side)

---

## Admin Interface

| URL | Purpose |
|-----|---------|
| `/Admin/ActivityTrackingConfig/Configure` | Plugin settings form |
| `/Admin/ActivityTrackingReport/Index` | Summary dashboard (30-day event counts) |
| `/Admin/ActivityTrackingReport/EventLog` | AJAX paginated event log with filters |
| `/Admin/ActivityTrackingReport/ByCustomer` | Per-customer session history |
| `/Admin/ActivityTrackingReport/ExportCsv` | CSV download with date/event-type filters |

All admin routes require `PermissionSystemName.Widgets` authorization.

---

## Data Flow

```
1. Storefront page loads
2. View component injects JS config + script tag
3. activity-tracker.js initializes, attaches event listeners
4. User interacts → event pushed to in-memory queue
5. Queue flush → POST /activity/track (JSON batch)
6. Controller validates → maps DTOs to domain objects
7. ActivityTrackingService.SaveEventsAsync() → MongoDB
8. Admin queries via report controller
9. Service aggregates/filters → rendered in tabs or CSV
```

---

## Integration

**StartupApplication** registers:
- `IActivityTrackingService` (scoped)
- `ActivityTrackingProvider` as `IWidgetProvider` (scoped, priority 10)

**Widget zones:** `body_end_html_tag_before`, `clean_body_end_html_tag_before`

**Plugin lifecycle:**
- **Install:** Creates default settings + 9 localization keys
- **Uninstall:** Removes settings + localization keys (event data retained)

---

## File Structure

```
Widgets.ActivityTracking/
├── Manifest.cs
├── ActivityTrackingPlugin.cs
├── ActivityTrackingSettings.cs
├── ActivityTrackingDefaults.cs
├── ActivityTrackingProvider.cs
├── StartupApplication.cs
├── Domain/UserActivityEvent.cs
├── Services/
│   ├── IActivityTrackingService.cs
│   └── ActivityTrackingService.cs
├── Models/
│   ├── ActivityEventDto.cs
│   ├── ActivityReportModel.cs
│   └── ConfigurationModel.cs
├── Controllers/ActivityTrackingController.cs
├── Areas/Admin/
│   ├── Controllers/
│   │   ├── ActivityTrackingConfigController.cs
│   │   └── ActivityTrackingReportController.cs
│   └── Views/ActivityTrackingReport/
│       ├── Index.cshtml
│       ├── _EventLog.cshtml
│       ├── _ByCustomer.cshtml
│       └── _Export.cshtml
├── Components/WidgetsActivityTrackingViewComponent.cs
├── Views/Shared/Components/WidgetsActivityTracking/Default.cshtml
└── wwwroot/js/activity-tracker.js
```
