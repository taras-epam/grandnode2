# Widgets.ActivityTracking Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a GrandNode 2 widget plugin that captures page/product/navigation events from logged-in customers, batches them in the browser, stores them in MongoDB, and exposes an admin dashboard with four tabs (Overview, Event Log, By Customer, Export).

**Architecture:** Follows the Widgets.Slider plugin pattern exactly — domain entity (`UserActivityEvent`) backed by `IRepository<T>`, a scoped `IActivityTrackingService`, a widget view component that injects a JS tracker, and two admin controllers (config + report). A MongoDB TTL index on `CreatedOnUtc` enforces configurable data retention automatically.

**Tech Stack:** .NET 10, ASP.NET Core, MongoDB via `IRepository<T>` (Grand.Data), MSTest + Moq for tests, vanilla ES6 JS (no external deps) for browser-side tracking.

**Spec:** `docs/superpowers/specs/2026-05-18-activity-tracking-plugin-design.md`

---

## File Map

### New plugin project
```
src/Plugins/Widgets.ActivityTracking/
├── Widgets.ActivityTracking.csproj
├── Manifest.cs
├── StartupApplication.cs
├── ActivityTrackingDefaults.cs
├── ActivityTrackingSettings.cs
├── ActivityTrackingPlugin.cs
├── ActivityTrackingProvider.cs
├── Domain/
│   └── UserActivityEvent.cs
├── Services/
│   ├── IActivityTrackingService.cs
│   └── ActivityTrackingService.cs
├── Models/
│   ├── ActivityEventDto.cs
│   ├── ConfigurationModel.cs
│   └── ActivityReportModel.cs
├── Components/
│   └── WidgetsActivityTrackingViewComponent.cs
├── Controllers/
│   └── ActivityTrackingController.cs
├── Areas/Admin/Controllers/
│   ├── ActivityTrackingConfigController.cs
│   └── ActivityTrackingReportController.cs
├── Areas/Admin/Views/ActivityTrackingConfig/
│   └── Configure.cshtml
├── Areas/Admin/Views/ActivityTrackingReport/
│   ├── Index.cshtml
│   ├── _EventLog.cshtml
│   ├── _ByCustomer.cshtml
│   └── _Export.cshtml
├── Views/Shared/Components/WidgetsActivityTracking/
│   └── Default.cshtml
└── wwwroot/js/
    └── activity-tracker.js
```

### New test project
```
src/Tests/Grand.Plugins.ActivityTracking.Tests/
├── Grand.Plugins.ActivityTracking.Tests.csproj
├── Services/
│   └── ActivityTrackingServiceTests.cs
└── Controllers/
    └── ActivityTrackingControllerTests.cs
```

### Modified
- `GrandNode.sln` — add both new projects

---

## Task 1: Project scaffold, constants, and settings

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj`
- Create: `src/Plugins/Widgets.ActivityTracking/Manifest.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/ActivityTrackingDefaults.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/ActivityTrackingSettings.cs`
- Modify: `GrandNode.sln`

- [ ] **Step 1: Create the .csproj**

Create `src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <Import Project="..\..\Build\Grand.Common.props" />
  <PropertyGroup>
    <AddRazorSupportForMvc>true</AddRazorSupportForMvc>
    <StaticWebAssetsEnabled>false</StaticWebAssetsEnabled>
  </PropertyGroup>
  <PropertyGroup Condition="'$(Configuration)|$(Platform)'=='Debug|AnyCPU'">
    <OutputPath>..\..\Web\Grand.Web\Plugins\Widgets.ActivityTracking\</OutputPath>
    <OutDir>$(OutputPath)</OutDir>
  </PropertyGroup>
  <PropertyGroup Condition="'$(Configuration)|$(Platform)'=='Release|AnyCPU'">
    <OutputPath>..\..\Web\Grand.Web\Plugins\Widgets.ActivityTracking\</OutputPath>
    <OutDir>$(OutputPath)</OutDir>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\Core\Grand.Data\Grand.Data.csproj">
      <Private>false</Private>
    </ProjectReference>
    <ProjectReference Include="..\..\Business\Grand.Business.Core\Grand.Business.Core.csproj">
      <Private>false</Private>
    </ProjectReference>
    <ProjectReference Include="..\..\Core\Grand.Domain\Grand.Domain.csproj">
      <Private>false</Private>
    </ProjectReference>
    <ProjectReference Include="..\..\Core\Grand.Infrastructure\Grand.Infrastructure.csproj">
      <Private>false</Private>
    </ProjectReference>
    <ProjectReference Include="..\..\Core\Grand.SharedKernel\Grand.SharedKernel.csproj">
      <Private>false</Private>
    </ProjectReference>
    <ProjectReference Include="..\..\Web\Grand.Web.Common\Grand.Web.Common.csproj">
      <Private>false</Private>
      <ExcludeAssets>all</ExcludeAssets>
    </ProjectReference>
  </ItemGroup>
  <ItemGroup>
    <None Update="logo.jpg">
      <CopyToOutputDirectory>Always</CopyToOutputDirectory>
    </None>
  </ItemGroup>
</Project>
```

- [ ] **Step 2: Create Manifest.cs**

Create `src/Plugins/Widgets.ActivityTracking/Manifest.cs`:

```csharp
using Grand.Infrastructure.Plugins;
using Widgets.ActivityTracking;

[assembly: PluginInfo(
    FriendlyName = "Activity Tracking Widget",
    Group = "Widgets",
    SystemName = ActivityTrackingDefaults.SystemName,
    Author = "grandnode team",
    Version = "1.0.0"
)]
```

- [ ] **Step 3: Create ActivityTrackingDefaults.cs**

Create `src/Plugins/Widgets.ActivityTracking/ActivityTrackingDefaults.cs`:

```csharp
namespace Widgets.ActivityTracking;

public static class ActivityTrackingDefaults
{
    public const string SystemName = "Widgets.ActivityTracking";
    public const string ConfigurationUrl = "/Admin/ActivityTrackingConfig/Configure";
    public const string ComponentName = "WidgetsActivityTracking";

    public const string PageView = "page_view";
    public const string PageExit = "page_exit";
    public const string ProductView = "product_view";
    public const string ProductImageZoom = "product_image_zoom";
    public const string VariantSelected = "variant_selected";
    public const string AddToCart = "add_to_cart";
    public const string AddToWishlist = "add_to_wishlist";
    public const string SearchPerformed = "search_performed";
    public const string CategoryViewed = "category_viewed";
    public const string FilterApplied = "filter_applied";

    public static readonly IReadOnlyList<string> AllEventTypes = new List<string> {
        PageView, PageExit, ProductView, ProductImageZoom, VariantSelected,
        AddToCart, AddToWishlist, SearchPerformed, CategoryViewed, FilterApplied
    };
}
```

- [ ] **Step 4: Create ActivityTrackingSettings.cs**

Create `src/Plugins/Widgets.ActivityTracking/ActivityTrackingSettings.cs`:

```csharp
using Grand.Domain.Configuration;

namespace Widgets.ActivityTracking;

public class ActivityTrackingSettings : ISettings
{
    public bool IsEnabled { get; set; } = true;
    public int FlushIntervalSeconds { get; set; } = 5;
    public int MaxBatchSize { get; set; } = 50;
    public int RetentionDays { get; set; } = 90;
}
```

- [ ] **Step 5: Add a placeholder logo**

Copy any `logo.jpg` from another plugin (e.g., `src/Plugins/Widgets.GoogleAnalytics/logo.jpg`) to `src/Plugins/Widgets.ActivityTracking/logo.jpg`. The build requires this file.

```bash
cp src/Plugins/Widgets.GoogleAnalytics/logo.jpg src/Plugins/Widgets.ActivityTracking/logo.jpg
```

- [ ] **Step 6: Add projects to solution**

```bash
dotnet sln GrandNode.sln add src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

- [ ] **Step 7: Build to verify scaffold compiles**

```bash
dotnet build src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 8: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/ GrandNode.sln
git commit -m "feat: scaffold Widgets.ActivityTracking plugin project"
```

---

## Task 2: Domain entity, service interface, and stub service

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/Domain/UserActivityEvent.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Models/ActivityEventDto.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Models/ActivityReportModel.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Services/IActivityTrackingService.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs` (stub)
- Create: `src/Plugins/Widgets.ActivityTracking/StartupApplication.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/ActivityTrackingProvider.cs`

- [ ] **Step 1: Create UserActivityEvent.cs**

Create `src/Plugins/Widgets.ActivityTracking/Domain/UserActivityEvent.cs`:

```csharp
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
```

- [ ] **Step 2: Create ActivityEventDto.cs**

Create `src/Plugins/Widgets.ActivityTracking/Models/ActivityEventDto.cs`:

```csharp
namespace Widgets.ActivityTracking.Models;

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

- [ ] **Step 3: Create ActivityReportModel.cs**

Create `src/Plugins/Widgets.ActivityTracking/Models/ActivityReportModel.cs`:

```csharp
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
```

- [ ] **Step 4: Create IActivityTrackingService.cs**

Create `src/Plugins/Widgets.ActivityTracking/Services/IActivityTrackingService.cs`:

```csharp
using Grand.SharedKernel;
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

    Task PurgeExpiredEventsAsync();

    Task<byte[]> ExportToCsvAsync(
        string storeId, DateTime from, DateTime to,
        IList<string> eventTypes = null);
}
```

- [ ] **Step 5: Create stub ActivityTrackingService.cs**

Create `src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs`:

```csharp
using Grand.Data;
using Grand.SharedKernel;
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

    public Task SaveEventsAsync(IList<UserActivityEvent> events)
        => throw new NotImplementedException();

    public Task<IPagedList<UserActivityEvent>> GetEventsAsync(
        string customerId = null, string storeId = null, string eventType = null,
        DateTime? from = null, DateTime? to = null, int pageIndex = 0, int pageSize = 50)
        => throw new NotImplementedException();

    public Task<IList<ActivitySummaryItem>> GetSummaryAsync(string storeId, DateTime from, DateTime to)
        => throw new NotImplementedException();

    public Task PurgeExpiredEventsAsync()
        => throw new NotImplementedException();

    public Task<byte[]> ExportToCsvAsync(string storeId, DateTime from, DateTime to, IList<string> eventTypes = null)
        => throw new NotImplementedException();
}
```

- [ ] **Step 6: Create ActivityTrackingProvider.cs**

Create `src/Plugins/Widgets.ActivityTracking/ActivityTrackingProvider.cs`:

```csharp
using Grand.Business.Core.Interfaces.Cms;

namespace Widgets.ActivityTracking;

public class ActivityTrackingProvider : IWidgetProvider
{
    public string ConfigurationUrl => ActivityTrackingDefaults.ConfigurationUrl;
    public string SystemName => ActivityTrackingDefaults.SystemName;
    public string FriendlyName => "Activity Tracking Widget";
    public int Priority => 10;
    public IList<string> LimitedToStores => new List<string>();
    public IList<string> LimitedToGroups => new List<string>();

    public Task<IList<string>> GetWidgetZones()
    {
        return Task.FromResult<IList<string>>(new List<string> {
            "body_end_html_tag_before",
            "clean_body_end_html_tag_before"
        });
    }

    public Task<string> GetPublicViewComponentName(string widgetZone)
    {
        return Task.FromResult(ActivityTrackingDefaults.ComponentName);
    }
}
```

- [ ] **Step 7: Create StartupApplication.cs**

Create `src/Plugins/Widgets.ActivityTracking/StartupApplication.cs`:

```csharp
using Grand.Business.Core.Interfaces.Cms;
using Grand.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Widgets.ActivityTracking.Services;

namespace Widgets.ActivityTracking;

public class StartupApplication : IStartupApplication
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IWidgetProvider, ActivityTrackingProvider>();
        services.AddScoped<IActivityTrackingService, ActivityTrackingService>();
    }

    public int Priority => 10;

    public void Configure(WebApplication application, IWebHostEnvironment webHostEnvironment) { }

    public bool BeforeConfigure => false;
}
```

- [ ] **Step 8: Build to verify**

```bash
dotnet build src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

Expected: Build succeeded with 0 errors.

- [ ] **Step 9: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/
git commit -m "feat: add domain entity, service interface, and DI wiring"
```

---

## Task 3: Test project scaffold + SaveEventsAsync (TDD)

**Files:**
- Create: `src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj`
- Create: `src/Tests/Grand.Plugins.ActivityTracking.Tests/Services/ActivityTrackingServiceTests.cs`
- Modify: `GrandNode.sln`
- Modify: `src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs`

- [ ] **Step 1: Create test project .csproj**

Create `src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="..\Grand.Tests.Common.props" />
  <ItemGroup>
    <ProjectReference Include="..\..\..\Plugins\Widgets.ActivityTracking\Widgets.ActivityTracking.csproj" />
  </ItemGroup>
</Project>
```

> **Note:** If `Grand.Tests.Common.props` doesn't exist in `src/Tests/`, check other test projects for the correct shared props filename (e.g., `Grand.TestBase.csproj` or a props file in the Tests folder). The shared props file includes MSTest and Moq package references.

- [ ] **Step 2: Add test project to solution**

```bash
dotnet sln GrandNode.sln add src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj
```

- [ ] **Step 3: Write the failing test**

Create `src/Tests/Grand.Plugins.ActivityTracking.Tests/Services/ActivityTrackingServiceTests.cs`:

```csharp
using Grand.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Services;

namespace Grand.Plugins.ActivityTracking.Tests.Services;

[TestClass]
public class ActivityTrackingServiceTests
{
    private Mock<IRepository<UserActivityEvent>> _repositoryMock;
    private ActivityTrackingService _service;

    [TestInitialize]
    public void Init()
    {
        _repositoryMock = new Mock<IRepository<UserActivityEvent>>();
        _service = new ActivityTrackingService(_repositoryMock.Object);
    }

    [TestMethod]
    public async Task SaveEventsAsync_InsertsEachEvent()
    {
        // Arrange
        var events = new List<UserActivityEvent> {
            new() { EventType = "page_view", PageUrl = "/home" },
            new() { EventType = "add_to_cart", PageUrl = "/product/1" }
        };

        // Act
        await _service.SaveEventsAsync(events);

        // Assert - InsertAsync called once per event
        _repositoryMock.Verify(r => r.InsertAsync(It.IsAny<UserActivityEvent>()), Times.Exactly(2));
    }

    [TestMethod]
    public async Task SaveEventsAsync_EmptyList_DoesNotCallInsert()
    {
        await _service.SaveEventsAsync(new List<UserActivityEvent>());

        _repositoryMock.Verify(r => r.InsertAsync(It.IsAny<UserActivityEvent>()), Times.Never);
    }
}
```

- [ ] **Step 4: Run test to verify it fails**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "SaveEventsAsync" -v n
```

Expected: FAIL — `NotImplementedException` from the stub.

- [ ] **Step 5: Implement SaveEventsAsync**

Update `ActivityTrackingService.cs` — replace the `SaveEventsAsync` stub:

```csharp
public async Task SaveEventsAsync(IList<UserActivityEvent> events)
{
    if (events == null || events.Count == 0)
        return;

    foreach (var evt in events)
        await _repository.InsertAsync(evt);
}
```

- [ ] **Step 6: Run test to verify it passes**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "SaveEventsAsync" -v n
```

Expected: PASS — 2 tests passed.

- [ ] **Step 7: Commit**

```bash
git add src/Tests/Grand.Plugins.ActivityTracking.Tests/ src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs GrandNode.sln
git commit -m "feat: implement SaveEventsAsync with tests"
```

---

## Task 4: GetEventsAsync (TDD)

**Files:**
- Modify: `src/Tests/Grand.Plugins.ActivityTracking.Tests/Services/ActivityTrackingServiceTests.cs`
- Modify: `src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs`

- [ ] **Step 1: Write failing tests**

Add these tests to `ActivityTrackingServiceTests.cs` (inside the class, after existing tests):

```csharp
[TestMethod]
public async Task GetEventsAsync_NoFilters_ReturnsAllEventsPaged()
{
    // Arrange
    var data = new List<UserActivityEvent> {
        new() { Id = "1", CustomerId = "c1", EventType = "page_view", CreatedOnUtc = DateTime.UtcNow },
        new() { Id = "2", CustomerId = "c1", EventType = "add_to_cart", CreatedOnUtc = DateTime.UtcNow },
        new() { Id = "3", CustomerId = "c2", EventType = "page_view", CreatedOnUtc = DateTime.UtcNow }
    };
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    // Act
    var result = await _service.GetEventsAsync(pageIndex: 0, pageSize: 10);

    // Assert
    Assert.AreEqual(3, result.TotalCount);
    Assert.AreEqual(3, result.Count);
}

[TestMethod]
public async Task GetEventsAsync_FilterByCustomerId_ReturnsMatchingEvents()
{
    var data = new List<UserActivityEvent> {
        new() { Id = "1", CustomerId = "c1", EventType = "page_view", CreatedOnUtc = DateTime.UtcNow },
        new() { Id = "2", CustomerId = "c2", EventType = "page_view", CreatedOnUtc = DateTime.UtcNow }
    };
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    var result = await _service.GetEventsAsync(customerId: "c1");

    Assert.AreEqual(1, result.TotalCount);
    Assert.AreEqual("c1", result.First().CustomerId);
}

[TestMethod]
public async Task GetEventsAsync_FilterByEventType_ReturnsMatchingEvents()
{
    var data = new List<UserActivityEvent> {
        new() { Id = "1", CustomerId = "c1", EventType = "page_view", CreatedOnUtc = DateTime.UtcNow },
        new() { Id = "2", CustomerId = "c1", EventType = "add_to_cart", CreatedOnUtc = DateTime.UtcNow }
    };
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    var result = await _service.GetEventsAsync(eventType: "add_to_cart");

    Assert.AreEqual(1, result.TotalCount);
    Assert.AreEqual("add_to_cart", result.First().EventType);
}

[TestMethod]
public async Task GetEventsAsync_Pagination_RespectsPageIndexAndSize()
{
    var data = Enumerable.Range(1, 10).Select(i => new UserActivityEvent {
        Id = i.ToString(), EventType = "page_view", CreatedOnUtc = DateTime.UtcNow
    }).ToList();
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    var result = await _service.GetEventsAsync(pageIndex: 1, pageSize: 3);

    Assert.AreEqual(10, result.TotalCount);
    Assert.AreEqual(3, result.Count);
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "GetEventsAsync" -v n
```

Expected: FAIL — `NotImplementedException`.

- [ ] **Step 3: Implement GetEventsAsync**

Replace the `GetEventsAsync` stub in `ActivityTrackingService.cs`:

```csharp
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
```

Add the using at the top of `ActivityTrackingService.cs`:
```csharp
using Grand.SharedKernel;
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "GetEventsAsync" -v n
```

Expected: PASS — 4 tests passed.

- [ ] **Step 5: Commit**

```bash
git add src/Tests/Grand.Plugins.ActivityTracking.Tests/Services/ActivityTrackingServiceTests.cs \
        src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs
git commit -m "feat: implement GetEventsAsync with filtering and pagination"
```

---

## Task 5: GetSummaryAsync, PurgeExpiredEventsAsync, and ExportToCsvAsync (TDD)

**Files:**
- Modify: `src/Tests/Grand.Plugins.ActivityTracking.Tests/Services/ActivityTrackingServiceTests.cs`
- Modify: `src/Plugins/Widgets.ActivityTracking/Services/ActivityTrackingService.cs`

- [ ] **Step 1: Write failing tests**

Add to `ActivityTrackingServiceTests.cs`:

```csharp
[TestMethod]
public async Task GetSummaryAsync_ReturnsCounts_GroupedByEventType()
{
    var now = DateTime.UtcNow;
    var data = new List<UserActivityEvent> {
        new() { StoreId = "s1", EventType = "page_view",   CreatedOnUtc = now },
        new() { StoreId = "s1", EventType = "page_view",   CreatedOnUtc = now },
        new() { StoreId = "s1", EventType = "add_to_cart", CreatedOnUtc = now },
        new() { StoreId = "s2", EventType = "page_view",   CreatedOnUtc = now }  // different store
    };
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    var result = await _service.GetSummaryAsync("s1", now.AddDays(-1), now.AddDays(1));

    Assert.AreEqual(2, result.Count);
    Assert.AreEqual(2, result.Single(x => x.EventType == "page_view").Count);
    Assert.AreEqual(1, result.Single(x => x.EventType == "add_to_cart").Count);
}

[TestMethod]
public async Task PurgeExpiredEventsAsync_DeletesEventsOlderThanRetentionDays()
{
    var old = new UserActivityEvent { Id = "old", CreatedOnUtc = DateTime.UtcNow.AddDays(-100) };
    var recent = new UserActivityEvent { Id = "new", CreatedOnUtc = DateTime.UtcNow.AddDays(-1) };
    var data = new List<UserActivityEvent> { old, recent };
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    // Service with 90-day retention
    await _service.PurgeExpiredEventsAsync(retentionDays: 90);

    _repositoryMock.Verify(r => r.DeleteAsync(old), Times.Once);
    _repositoryMock.Verify(r => r.DeleteAsync(recent), Times.Never);
}

[TestMethod]
public async Task ExportToCsvAsync_ReturnsCsvBytes_WithHeaderRow()
{
    var now = DateTime.UtcNow;
    var data = new List<UserActivityEvent> {
        new() {
            StoreId = "s1", EventType = "page_view", CustomerId = "c1",
            PageUrl = "/home", CreatedOnUtc = now
        }
    };
    _repositoryMock.Setup(r => r.Table).Returns(data.AsQueryable());

    var csv = await _service.ExportToCsvAsync("s1", now.AddDays(-1), now.AddDays(1));

    Assert.IsNotNull(csv);
    Assert.IsTrue(csv.Length > 0);
    var text = System.Text.Encoding.UTF8.GetString(csv);
    StringAssert.Contains(text, "timestamp");  // header row
    StringAssert.Contains(text, "page_view");   // data row
}
```

> **Note:** `PurgeExpiredEventsAsync` needs a `retentionDays` parameter added to the interface. Update `IActivityTrackingService.cs`:
> ```csharp
> Task PurgeExpiredEventsAsync(int retentionDays = 90);
> ```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "GetSummaryAsync|PurgeExpiredEventsAsync|ExportToCsvAsync" -v n
```

Expected: FAIL — `NotImplementedException` or compile errors.

- [ ] **Step 3: Update the interface signature**

In `IActivityTrackingService.cs`, update:
```csharp
Task PurgeExpiredEventsAsync(int retentionDays = 90);
```

- [ ] **Step 4: Implement the three methods**

Replace the three stubs in `ActivityTrackingService.cs`:

```csharp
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

public Task<byte[]> ExportToCsvAsync(
    string storeId, DateTime from, DateTime to, IList<string> eventTypes = null)
{
    var query = _repository.Table
        .Where(x => x.StoreId == storeId && x.CreatedOnUtc >= from && x.CreatedOnUtc <= to);

    if (eventTypes != null && eventTypes.Any())
        query = query.Where(x => eventTypes.Contains(x.EventType));

    var rows = query.OrderBy(x => x.CreatedOnUtc).ToList();

    var sb = new System.Text.StringBuilder();
    sb.AppendLine("timestamp,customerId,sessionId,eventType,pageUrl,productId,productName,searchQuery,scrollDepthPercent,timeOnPageSeconds");

    foreach (var e in rows)
    {
        sb.AppendLine(string.Join(",",
            e.CreatedOnUtc.ToString("o"),
            Escape(e.CustomerId),
            Escape(e.SessionId),
            Escape(e.EventType),
            Escape(e.PageUrl),
            Escape(e.ProductId),
            Escape(e.ProductName),
            Escape(e.SearchQuery),
            e.ScrollDepthPercent?.ToString() ?? "",
            e.TimeOnPageSeconds?.ToString() ?? ""));
    }

    return Task.FromResult(System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
}

private static string Escape(string value)
{
    if (string.IsNullOrEmpty(value)) return "";
    if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    return value;
}
```

Add `using Widgets.ActivityTracking.Models;` at the top if not already present.

- [ ] **Step 5: Run tests to verify they pass**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj -v n
```

Expected: PASS — all tests pass.

- [ ] **Step 6: Commit**

```bash
git add src/Tests/Grand.Plugins.ActivityTracking.Tests/Services/ActivityTrackingServiceTests.cs \
        src/Plugins/Widgets.ActivityTracking/Services/ 
git commit -m "feat: implement GetSummaryAsync, PurgeExpiredEventsAsync, ExportToCsvAsync"
```

---

## Task 6: Plugin lifecycle — Install, Uninstall, and MongoDB indexes

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/ActivityTrackingPlugin.cs`
- Create: `src/Tests/Grand.Plugins.ActivityTracking.Tests/Plugin/ActivityTrackingPluginTests.cs`

- [ ] **Step 1: Write failing tests**

Create `src/Tests/Grand.Plugins.ActivityTracking.Tests/Plugin/ActivityTrackingPluginTests.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Widgets.ActivityTracking;
using Widgets.ActivityTracking.Domain;

namespace Grand.Plugins.ActivityTracking.Tests.Plugin;

[TestClass]
public class ActivityTrackingPluginTests
{
    private Mock<ISettingService> _settingServiceMock;
    private Mock<IPluginTranslateResource> _translateResourceMock;
    private Mock<IRepository<UserActivityEvent>> _repositoryMock;
    private ActivityTrackingPlugin _plugin;

    [TestInitialize]
    public void Init()
    {
        _settingServiceMock = new Mock<ISettingService>();
        _translateResourceMock = new Mock<IPluginTranslateResource>();
        _repositoryMock = new Mock<IRepository<UserActivityEvent>>();
        _plugin = new ActivityTrackingPlugin(
            _settingServiceMock.Object,
            _translateResourceMock.Object);
    }

    [TestMethod]
    public async Task Install_SavesDefaultSettings()
    {
        await _plugin.Install();

        _settingServiceMock.Verify(
            s => s.SaveSetting(It.IsAny<ActivityTrackingSettings>(), It.IsAny<string>()),
            Times.Once);
    }

    [TestMethod]
    public async Task Install_RegistersLocalisationStrings()
    {
        await _plugin.Install();

        _translateResourceMock.Verify(
            t => t.AddOrUpdatePluginTranslateResource(It.IsAny<string>(), It.IsAny<string>()),
            Times.AtLeastOnce);
    }

    [TestMethod]
    public async Task Uninstall_DeletesSettings()
    {
        await _plugin.Uninstall();

        _settingServiceMock.Verify(s => s.DeleteSetting<ActivityTrackingSettings>(), Times.Once);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "ActivityTrackingPluginTests" -v n
```

Expected: FAIL — `ActivityTrackingPlugin` doesn't exist yet.

- [ ] **Step 3: Create ActivityTrackingPlugin.cs**

Create `src/Plugins/Widgets.ActivityTracking/ActivityTrackingPlugin.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Infrastructure.Plugins;

namespace Widgets.ActivityTracking;

public class ActivityTrackingPlugin(
    ISettingService settingService,
    IPluginTranslateResource pluginTranslateResource)
    : BasePlugin, IPlugin
{
    public override string ConfigurationUrl() => ActivityTrackingDefaults.ConfigurationUrl;

    public override async Task Install()
    {
        await settingService.SaveSetting(new ActivityTrackingSettings());

        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.FriendlyName", "Activity Tracking");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.IsEnabled", "Enable tracking");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.IsEnabled.Hint", "Enable or disable activity tracking across the store.");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.FlushIntervalSeconds", "Flush interval (seconds)");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.FlushIntervalSeconds.Hint", "How often the browser sends batched events to the server.");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.MaxBatchSize", "Max batch size");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.MaxBatchSize.Hint", "Maximum number of events sent in a single request.");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.RetentionDays", "Retention (days)");
        await pluginTranslateResource.AddOrUpdatePluginTranslateResource("Widgets.ActivityTracking.RetentionDays.Hint", "Events older than this many days are automatically deleted.");

        await base.Install();
    }

    public override async Task Uninstall()
    {
        await settingService.DeleteSetting<ActivityTrackingSettings>();

        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.FriendlyName");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.IsEnabled");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.IsEnabled.Hint");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.FlushIntervalSeconds");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.FlushIntervalSeconds.Hint");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.MaxBatchSize");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.MaxBatchSize.Hint");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.RetentionDays");
        await pluginTranslateResource.DeletePluginTranslationResource("Widgets.ActivityTracking.RetentionDays.Hint");

        await base.Uninstall();
    }
}
```

> **MongoDB TTL index note:** The TTL index on `UserActivityEvent.CreatedOnUtc` should be created when the plugin is first installed and recreated when `RetentionDays` changes. Because `BasePlugin.Install()` runs before the repository is seeded, the recommended place to create the index is in `ActivityTrackingService`'s constructor, guarded by a check for whether the index already exists. The index name to use is `"ttl_created_on_utc"`. Use `IRepository<UserActivityEvent>.TableCollection<UserActivityEvent>()` to get the underlying `IMongoCollection<UserActivityEvent>` and call `Indexes.CreateOneAsync(new CreateIndexModel<UserActivityEvent>(...))`. This is deferred to a follow-up task after the service is wired into the app and MongoDB driver access is confirmed.

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "ActivityTrackingPluginTests" -v n
```

Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/ActivityTrackingPlugin.cs \
        src/Tests/Grand.Plugins.ActivityTracking.Tests/Plugin/
git commit -m "feat: add plugin Install/Uninstall lifecycle"
```

---

## Task 7: Widget view component and JS tracker

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/Components/WidgetsActivityTrackingViewComponent.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Views/Shared/Components/WidgetsActivityTracking/Default.cshtml`
- Create: `src/Plugins/Widgets.ActivityTracking/wwwroot/js/activity-tracker.js`

- [ ] **Step 1: Create the view component**

Create `src/Plugins/Widgets.ActivityTracking/Components/WidgetsActivityTrackingViewComponent.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Widgets.ActivityTracking.Models;

namespace Widgets.ActivityTracking.Components;

public class WidgetsActivityTrackingViewComponent : ViewComponent
{
    private readonly ISettingService _settingService;
    private readonly IContextAccessor _contextAccessor;

    public WidgetsActivityTrackingViewComponent(
        ISettingService settingService,
        IContextAccessor contextAccessor)
    {
        _settingService = settingService;
        _contextAccessor = contextAccessor;
    }

    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeId);

        if (!settings.IsEnabled)
            return Content(string.Empty);

        var customer = _contextAccessor.WorkContext.CurrentCustomer;
        if (customer == null || customer.IsGuest())
            return Content(string.Empty);

        var model = new TrackerConfigModel {
            Endpoint = "/activity/track",
            FlushIntervalSeconds = settings.FlushIntervalSeconds,
            MaxBatchSize = settings.MaxBatchSize
        };

        return View(model);
    }
}
```

Add `TrackerConfigModel` to `Models/ActivityReportModel.cs`:

```csharp
public class TrackerConfigModel
{
    public string Endpoint { get; set; }
    public int FlushIntervalSeconds { get; set; }
    public int MaxBatchSize { get; set; }
}
```

> **Note:** `customer.IsGuest()` — check what extension method or property GrandNode uses to identify guest customers. In GrandNode 2 it's typically an extension method on `Customer` in `Grand.Domain.Customers`. If `IsGuest()` doesn't exist, check for `customer.IsSystemAccount` or `customer.Groups` containing the guest role. Search for `IsGuest` in the `Grand.Business.Core` or `Grand.Domain` project to find the correct API.

- [ ] **Step 2: Create Default.cshtml**

Create `src/Plugins/Widgets.ActivityTracking/Views/Shared/Components/WidgetsActivityTracking/Default.cshtml`:

```html
@model Widgets.ActivityTracking.Models.TrackerConfigModel
<script>
  window._activityTrackerConfig = {
    endpoint: '@Model.Endpoint',
    flushInterval: @Model.FlushIntervalSeconds,
    maxBatchSize: @Model.MaxBatchSize
  };
</script>
<script src="~/Plugins/Widgets.ActivityTracking/js/activity-tracker.js" defer></script>
```

- [ ] **Step 3: Create activity-tracker.js**

Create `src/Plugins/Widgets.ActivityTracking/wwwroot/js/activity-tracker.js`:

```javascript
(function () {
  'use strict';

  var cfg = window._activityTrackerConfig;
  if (!cfg) return;

  var queue = [];
  var sessionId = (crypto && crypto.randomUUID) ? crypto.randomUUID() : Math.random().toString(36).slice(2);
  var pageStart = Date.now();
  var maxScrollDepth = 0;
  var flushing = false;

  function push(type, extra) {
    var evt = Object.assign({ sessionId: sessionId, eventType: type, pageUrl: location.pathname + location.search, pageTitle: document.title }, extra || {});
    queue.push(evt);
    if (queue.length >= cfg.maxBatchSize) flush();
  }

  function flush(useBeacon) {
    if (queue.length === 0 || flushing) return;
    var batch = queue.splice(0, cfg.maxBatchSize);
    var body = JSON.stringify(batch);
    if (useBeacon && navigator.sendBeacon) {
      navigator.sendBeacon(cfg.endpoint, new Blob([body], { type: 'application/json' }));
    } else {
      flushing = true;
      fetch(cfg.endpoint, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: body, keepalive: true })
        .catch(function () {})
        .finally(function () { flushing = false; });
    }
  }

  // Page view
  push('page_view');

  // Scroll depth (throttled)
  var scrollTimer;
  window.addEventListener('scroll', function () {
    clearTimeout(scrollTimer);
    scrollTimer = setTimeout(function () {
      var depth = Math.round((window.scrollY + window.innerHeight) / document.body.scrollHeight * 100);
      if (depth > maxScrollDepth) maxScrollDepth = Math.min(depth, 100);
    }, 200);
  }, { passive: true });

  // Page exit
  function onExit() {
    push('page_exit', {
      scrollDepthPercent: maxScrollDepth,
      timeOnPageSeconds: Math.round((Date.now() - pageStart) / 1000)
    });
    flush(true);
  }
  document.addEventListener('visibilitychange', function () { if (document.visibilityState === 'hidden') onExit(); });
  window.addEventListener('beforeunload', onExit);

  // Product view (product detail page — check for product id meta or data attr)
  var productId = document.querySelector('[data-productid]');
  if (productId) push('product_view', { productId: productId.dataset.productid, productName: document.title });

  // Image zoom
  document.addEventListener('click', function (e) {
    var el = e.target.closest('[data-zoom], .product-image-zoom, .zoom-thumb');
    if (el) push('product_image_zoom', { productId: (document.querySelector('[data-productid]') || {}).dataset && document.querySelector('[data-productid]').dataset.productid });
  });

  // Variant selection
  document.addEventListener('change', function (e) {
    var el = e.target.closest('[data-attr-seid], .product-variant-select, select[name*="attr"]');
    if (el) push('variant_selected', { variantId: el.value });
  });

  // Add to cart
  document.addEventListener('click', function (e) {
    var el = e.target.closest('[data-productid] .add-to-cart-button, .add-to-cart-panel button, button.add-to-cart');
    if (el) {
      var pid = (document.querySelector('[data-productid]') || {}).dataset;
      push('add_to_cart', { productId: pid ? pid.productid : null });
    }
  });

  // Add to wishlist
  document.addEventListener('click', function (e) {
    var el = e.target.closest('.add-to-wishlist-button, button[data-wishlist]');
    if (el) push('add_to_wishlist');
  });

  // Search form submit
  document.addEventListener('submit', function (e) {
    var form = e.target.closest('form[action*="search"], form[action*="Search"]');
    if (form) {
      var input = form.querySelector('input[type="text"], input[type="search"]');
      push('search_performed', { searchQuery: input ? input.value : '' });
    }
  });

  // Category page (detect by URL pattern /category/ or body data attribute)
  if (/\/category\//i.test(location.pathname)) {
    push('category_viewed', { categoryId: location.pathname.split('/').filter(Boolean).pop() });
  }

  // Filter/facet changes
  document.addEventListener('change', function (e) {
    var el = e.target.closest('.filterable-facets input, .filter-item input, [data-filter]');
    if (el) push('filter_applied', { filterApplied: el.name || el.dataset.filter || el.value });
  });

  // Periodic flush
  setInterval(flush, cfg.flushInterval * 1000);
})();
```

- [ ] **Step 4: Build to verify**

```bash
dotnet build src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

Expected: Build succeeded.

- [ ] **Step 5: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/Components/ \
        src/Plugins/Widgets.ActivityTracking/Views/ \
        src/Plugins/Widgets.ActivityTracking/wwwroot/
git commit -m "feat: add widget view component and JS activity tracker"
```

---

## Task 8: Public track endpoint + FluentValidation (TDD)

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/Controllers/ActivityTrackingController.cs`
- Create: `src/Tests/Grand.Plugins.ActivityTracking.Tests/Controllers/ActivityTrackingControllerTests.cs`

- [ ] **Step 1: Write failing tests**

Create `src/Tests/Grand.Plugins.ActivityTracking.Tests/Controllers/ActivityTrackingControllerTests.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Domain.Customers;
using Grand.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Widgets.ActivityTracking;
using Widgets.ActivityTracking.Controllers;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Models;
using Widgets.ActivityTracking.Services;

namespace Grand.Plugins.ActivityTracking.Tests.Controllers;

[TestClass]
public class ActivityTrackingControllerTests
{
    private Mock<IActivityTrackingService> _serviceMock;
    private Mock<ISettingService> _settingServiceMock;
    private Mock<IContextAccessor> _contextAccessorMock;
    private Mock<IHttpContextAccessor> _httpContextAccessorMock;
    private ActivityTrackingController _controller;

    [TestInitialize]
    public void Init()
    {
        _serviceMock = new Mock<IActivityTrackingService>();
        _settingServiceMock = new Mock<ISettingService>();
        _contextAccessorMock = new Mock<IContextAccessor>();
        _httpContextAccessorMock = new Mock<IHttpContextAccessor>();

        _controller = new ActivityTrackingController(
            _serviceMock.Object,
            _settingServiceMock.Object,
            _contextAccessorMock.Object,
            _httpContextAccessorMock.Object);
    }

    [TestMethod]
    public async Task Track_WhenPluginDisabled_Returns204()
    {
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(It.IsAny<string>()))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = false });

        var store = new Mock<Grand.Domain.Stores.Store>();
        store.Setup(s => s.Id).Returns("s1");
        var storeContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Stores.IStoreContext>();
        storeContextMock.Setup(sc => sc.CurrentStore).Returns(store.Object);
        _contextAccessorMock.Setup(ca => ca.StoreContext).Returns(storeContextMock.Object);

        var result = await _controller.Track(new List<ActivityEventDto>());

        Assert.IsInstanceOfType(result, typeof(NoContentResult));
        _serviceMock.Verify(s => s.SaveEventsAsync(It.IsAny<IList<UserActivityEvent>>()), Times.Never);
    }

    [TestMethod]
    public async Task Track_WhenAnonymousCustomer_Returns204()
    {
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(It.IsAny<string>()))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true });

        var store = new Mock<Grand.Domain.Stores.Store>();
        store.Setup(s => s.Id).Returns("s1");
        var storeContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Stores.IStoreContext>();
        storeContextMock.Setup(sc => sc.CurrentStore).Returns(store.Object);
        _contextAccessorMock.Setup(ca => ca.StoreContext).Returns(storeContextMock.Object);

        // Simulate guest customer (no id set — null simulates not logged in)
        var workContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Directory.IWorkContext>();
        workContextMock.Setup(wc => wc.CurrentCustomer).Returns((Customer)null);
        _contextAccessorMock.Setup(ca => ca.WorkContext).Returns(workContextMock.Object);

        var result = await _controller.Track(new List<ActivityEventDto> { new() { EventType = "page_view" } });

        Assert.IsInstanceOfType(result, typeof(NoContentResult));
    }

    [TestMethod]
    public async Task Track_ValidBatch_CallsSaveEventsAsync()
    {
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(It.IsAny<string>()))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true, MaxBatchSize = 50 });

        var store = new Mock<Grand.Domain.Stores.Store>();
        store.Setup(s => s.Id).Returns("s1");
        var storeContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Stores.IStoreContext>();
        storeContextMock.Setup(sc => sc.CurrentStore).Returns(store.Object);
        _contextAccessorMock.Setup(ca => ca.StoreContext).Returns(storeContextMock.Object);

        var customer = new Customer { Id = "c1" };
        var workContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Directory.IWorkContext>();
        workContextMock.Setup(wc => wc.CurrentCustomer).Returns(customer);
        _contextAccessorMock.Setup(ca => ca.WorkContext).Returns(workContextMock.Object);

        var httpContext = new DefaultHttpContext();
        _httpContextAccessorMock.Setup(h => h.HttpContext).Returns(httpContext);

        var batch = new List<ActivityEventDto> {
            new() { EventType = "page_view", PageUrl = "/home", SessionId = "sess1" }
        };

        var result = await _controller.Track(batch);

        Assert.IsInstanceOfType(result, typeof(OkResult));
        _serviceMock.Verify(
            s => s.SaveEventsAsync(It.Is<IList<UserActivityEvent>>(list =>
                list.Count == 1 &&
                list[0].CustomerId == "c1" &&
                list[0].StoreId == "s1" &&
                list[0].EventType == "page_view")),
            Times.Once);
    }

    [TestMethod]
    public async Task Track_OversizedBatch_ReturnsBadRequest()
    {
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(It.IsAny<string>()))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true, MaxBatchSize = 2 });

        var store = new Mock<Grand.Domain.Stores.Store>();
        store.Setup(s => s.Id).Returns("s1");
        var storeContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Stores.IStoreContext>();
        storeContextMock.Setup(sc => sc.CurrentStore).Returns(store.Object);
        _contextAccessorMock.Setup(ca => ca.StoreContext).Returns(storeContextMock.Object);

        var customer = new Customer { Id = "c1" };
        var workContextMock = new Mock<Grand.Business.Core.Interfaces.Common.Directory.IWorkContext>();
        workContextMock.Setup(wc => wc.CurrentCustomer).Returns(customer);
        _contextAccessorMock.Setup(ca => ca.WorkContext).Returns(workContextMock.Object);

        var batch = Enumerable.Range(1, 5)
            .Select(_ => new ActivityEventDto { EventType = "page_view", PageUrl = "/x" })
            .ToList();

        var result = await _controller.Track(batch);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }
}
```

> **Note on IWorkContext/IStoreContext:** If `IContextAccessor` doesn't directly expose `WorkContext` and `StoreContext` as properties with those exact types, check the actual `IContextAccessor` interface in `Grand.Infrastructure`. Adjust mock setup signatures accordingly. Look for the interface in `src/Core/Grand.Infrastructure/IContextAccessor.cs`.

- [ ] **Step 2: Run tests to verify they fail**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "ActivityTrackingControllerTests" -v n
```

Expected: FAIL — `ActivityTrackingController` doesn't exist yet.

- [ ] **Step 3: Create ActivityTrackingController.cs**

Create `src/Plugins/Widgets.ActivityTracking/Controllers/ActivityTrackingController.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Models;
using Widgets.ActivityTracking.Services;

namespace Widgets.ActivityTracking.Controllers;

[Route("activity")]
public class ActivityTrackingController : Controller
{
    private readonly IActivityTrackingService _service;
    private readonly ISettingService _settingService;
    private readonly IContextAccessor _contextAccessor;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<ActivityTrackingController> _logger;

    public ActivityTrackingController(
        IActivityTrackingService service,
        ISettingService settingService,
        IContextAccessor contextAccessor,
        IHttpContextAccessor httpContextAccessor,
        ILogger<ActivityTrackingController> logger = null)
    {
        _service = service;
        _settingService = settingService;
        _contextAccessor = contextAccessor;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    [HttpPost("track")]
    public async Task<IActionResult> Track([FromBody] List<ActivityEventDto> batch)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeId);

        if (!settings.IsEnabled)
            return NoContent();

        var customer = _contextAccessor.WorkContext.CurrentCustomer;
        if (customer == null || string.IsNullOrEmpty(customer.Id))
            return NoContent();

        if (batch == null || batch.Count == 0)
            return Ok();

        if (batch.Count > settings.MaxBatchSize)
            return BadRequest();

        var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
        var ua = _httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString();

        var events = batch.Select(dto => new UserActivityEvent {
            CustomerId = customer.Id,
            StoreId = storeId,
            SessionId = dto.SessionId,
            EventType = dto.EventType,
            PageUrl = dto.PageUrl,
            PageTitle = dto.PageTitle,
            ScrollDepthPercent = dto.ScrollDepthPercent,
            TimeOnPageSeconds = dto.TimeOnPageSeconds,
            ProductId = dto.ProductId,
            ProductName = dto.ProductName,
            VariantId = dto.VariantId,
            SearchQuery = dto.SearchQuery,
            CategoryId = dto.CategoryId,
            FilterApplied = dto.FilterApplied,
            IpAddress = ip,
            UserAgent = ua,
            CreatedOnUtc = DateTime.UtcNow
        }).ToList();

        try
        {
            await _service.SaveEventsAsync(events);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to save activity events for customer {CustomerId}", customer.Id);
        }

        return Ok();
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj --filter "ActivityTrackingControllerTests" -v n
```

Expected: PASS — 4 tests passed.

- [ ] **Step 5: Build full plugin**

```bash
dotnet build src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

Expected: Build succeeded.

- [ ] **Step 6: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/Controllers/ \
        src/Tests/Grand.Plugins.ActivityTracking.Tests/Controllers/
git commit -m "feat: add public track endpoint with validation"
```

---

## Task 9: Admin settings configuration controller and view

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/Models/ConfigurationModel.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Controllers/ActivityTrackingConfigController.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingConfig/Configure.cshtml`

- [ ] **Step 1: Create ConfigurationModel.cs**

Create `src/Plugins/Widgets.ActivityTracking/Models/ConfigurationModel.cs`:

```csharp
namespace Widgets.ActivityTracking.Models;

public class ConfigurationModel
{
    public bool IsEnabled { get; set; }
    public int FlushIntervalSeconds { get; set; }
    public int MaxBatchSize { get; set; }
    public int RetentionDays { get; set; }
    public string StoreScope { get; set; }
}
```

- [ ] **Step 2: Create ActivityTrackingConfigController.cs**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Controllers/ActivityTrackingConfigController.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Domain.Permissions;
using Grand.Web.Common.Controllers;
using Grand.Web.Common.Helpers;
using Grand.Web.Common.Security.Authorization;
using Microsoft.AspNetCore.Mvc;
using Widgets.ActivityTracking.Models;

namespace Widgets.ActivityTracking.Areas.Admin.Controllers;

[PermissionAuthorize(PermissionSystemName.Widgets)]
public class ActivityTrackingConfigController : BaseAdminPluginController
{
    private readonly ISettingService _settingService;
    private readonly ITranslationService _translationService;
    private readonly IAdminStoreService _adminStoreService;

    public ActivityTrackingConfigController(
        ISettingService settingService,
        ITranslationService translationService,
        IAdminStoreService adminStoreService)
    {
        _settingService = settingService;
        _translationService = translationService;
        _adminStoreService = adminStoreService;
    }

    public async Task<IActionResult> Configure()
    {
        var storeScope = await _adminStoreService.GetActiveStore();
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeScope);

        var model = new ConfigurationModel {
            IsEnabled = settings.IsEnabled,
            FlushIntervalSeconds = settings.FlushIntervalSeconds,
            MaxBatchSize = settings.MaxBatchSize,
            RetentionDays = settings.RetentionDays,
            StoreScope = storeScope
        };

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Configure(ConfigurationModel model)
    {
        var storeScope = await _adminStoreService.GetActiveStore();
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeScope);

        settings.IsEnabled = model.IsEnabled;
        settings.FlushIntervalSeconds = model.FlushIntervalSeconds;
        settings.MaxBatchSize = model.MaxBatchSize;
        settings.RetentionDays = model.RetentionDays;

        await _settingService.SaveSetting(settings, storeScope);
        await _settingService.ClearCache();

        Success(_translationService.GetResource("Admin.Plugins.Saved"));

        return await Configure();
    }
}
```

- [ ] **Step 3: Create Configure.cshtml**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingConfig/Configure.cshtml`:

```html
@model Widgets.ActivityTracking.Models.ConfigurationModel
@{
    Layout = "_AdminLayout";
    ViewBag.Title = "Activity Tracking - Configuration";
}

<div class="content-header clearfix">
    <h1 class="pull-left">Activity Tracking — Configuration</h1>
</div>

<form asp-controller="ActivityTrackingConfig" asp-action="Configure" method="post">
    <input asp-for="StoreScope" type="hidden" />
    <div class="container-fluid">
        <div class="form-horizontal">

            <div class="form-group row">
                <div class="col-md-3">
                    <label asp-for="IsEnabled" class="control-label">
                        @T("Widgets.ActivityTracking.IsEnabled")
                    </label>
                </div>
                <div class="col-md-9">
                    <input asp-for="IsEnabled" type="checkbox" />
                    <span asp-description-for="IsEnabled"></span>
                </div>
            </div>

            <div class="form-group row">
                <div class="col-md-3">
                    <label asp-for="FlushIntervalSeconds" class="control-label">
                        @T("Widgets.ActivityTracking.FlushIntervalSeconds")
                    </label>
                </div>
                <div class="col-md-9">
                    <input asp-for="FlushIntervalSeconds" class="form-control" type="number" min="1" max="60" />
                    <span asp-description-for="FlushIntervalSeconds"></span>
                </div>
            </div>

            <div class="form-group row">
                <div class="col-md-3">
                    <label asp-for="MaxBatchSize" class="control-label">
                        @T("Widgets.ActivityTracking.MaxBatchSize")
                    </label>
                </div>
                <div class="col-md-9">
                    <input asp-for="MaxBatchSize" class="form-control" type="number" min="1" max="200" />
                    <span asp-description-for="MaxBatchSize"></span>
                </div>
            </div>

            <div class="form-group row">
                <div class="col-md-3">
                    <label asp-for="RetentionDays" class="control-label">
                        @T("Widgets.ActivityTracking.RetentionDays")
                    </label>
                </div>
                <div class="col-md-9">
                    <input asp-for="RetentionDays" class="form-control" type="number" min="1" />
                    <span asp-description-for="RetentionDays"></span>
                </div>
            </div>

            <div class="form-group row">
                <div class="col-md-9 offset-md-3">
                    <button type="submit" class="btn btn-primary">Save</button>
                </div>
            </div>

        </div>
    </div>
</form>
```

- [ ] **Step 4: Build to verify**

```bash
dotnet build src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

Expected: Build succeeded.

- [ ] **Step 5: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/Models/ConfigurationModel.cs \
        src/Plugins/Widgets.ActivityTracking/Areas/Admin/
git commit -m "feat: add admin config controller and configure view"
```

---

## Task 10: Admin report controller and all four tab views

**Files:**
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Controllers/ActivityTrackingReportController.cs`
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/Index.cshtml`
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/_EventLog.cshtml`
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/_ByCustomer.cshtml`
- Create: `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/_Export.cshtml`

- [ ] **Step 1: Create ActivityTrackingReportController.cs**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Controllers/ActivityTrackingReportController.cs`:

```csharp
using Grand.Business.Core.Interfaces.Common.Customers;
using Grand.Domain.Permissions;
using Grand.Infrastructure;
using Grand.Web.Common.Controllers;
using Grand.Web.Common.Security.Authorization;
using Microsoft.AspNetCore.Mvc;
using Widgets.ActivityTracking.Models;
using Widgets.ActivityTracking.Services;

namespace Widgets.ActivityTracking.Areas.Admin.Controllers;

[PermissionAuthorize(PermissionSystemName.Widgets)]
public class ActivityTrackingReportController : BaseAdminPluginController
{
    private readonly IActivityTrackingService _service;
    private readonly IContextAccessor _contextAccessor;
    private readonly ICustomerService _customerService;

    public ActivityTrackingReportController(
        IActivityTrackingService service,
        IContextAccessor contextAccessor,
        ICustomerService customerService)
    {
        _service = service;
        _contextAccessor = contextAccessor;
        _customerService = customerService;
    }

    public async Task<IActionResult> Index(
        DateTime? from = null, DateTime? to = null)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
        var dateFrom = from ?? DateTime.UtcNow.AddDays(-30);
        var dateTo = to ?? DateTime.UtcNow;

        var summary = await _service.GetSummaryAsync(storeId, dateFrom, dateTo);

        var model = new ActivityReportModel {
            Summary = summary,
            From = dateFrom,
            To = dateTo
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> EventLog(
        string customerId = null, string eventType = null,
        DateTime? from = null, DateTime? to = null,
        int pageIndex = 0, int pageSize = 50)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;

        var events = await _service.GetEventsAsync(
            customerId: customerId, storeId: storeId,
            eventType: eventType, from: from, to: to,
            pageIndex: pageIndex, pageSize: pageSize);

        var model = new EventLogModel {
            Events = events.ToList(),
            TotalCount = events.TotalCount,
            PageIndex = pageIndex,
            PageSize = pageSize,
            FilterCustomerId = customerId,
            FilterEventType = eventType,
            FilterFrom = from,
            FilterTo = to
        };

        return PartialView("_EventLog", model);
    }

    [HttpGet]
    public async Task<IActionResult> ByCustomer(string customerEmail = null)
    {
        var model = new ByCustomerModel { CustomerEmail = customerEmail };

        if (!string.IsNullOrWhiteSpace(customerEmail))
        {
            var customer = await _customerService.GetCustomerByEmail(customerEmail);
            if (customer != null)
            {
                var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
                var events = await _service.GetEventsAsync(
                    customerId: customer.Id, storeId: storeId,
                    pageIndex: 0, pageSize: 500);
                model.Events = events.ToList();
            }
        }

        return PartialView("_ByCustomer", model);
    }

    [HttpGet]
    public IActionResult Export()
    {
        return PartialView("_Export", new ExportModel());
    }

    [HttpPost]
    public async Task<IActionResult> ExportCsv(ExportModel model)
    {
        var csv = await _service.ExportToCsvAsync(
            model.StoreId ?? _contextAccessor.StoreContext.CurrentStore.Id,
            model.From,
            model.To,
            model.EventTypes?.Any() == true ? model.EventTypes : null);

        return File(csv, "text/csv", $"activity-export-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
```

- [ ] **Step 2: Create Index.cshtml (tab shell)**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/Index.cshtml`:

```html
@model Widgets.ActivityTracking.Models.ActivityReportModel
@{
    Layout = "_AdminLayout";
    ViewBag.Title = "Activity Tracking — Reports";
}

<div class="content-header clearfix">
    <h1 class="pull-left">Activity Tracking — Reports</h1>
</div>

<div class="container-fluid">

    <ul class="nav nav-tabs" id="activityTabs">
        <li class="nav-item"><a class="nav-link active" data-tab="overview" href="#tab-overview">Overview</a></li>
        <li class="nav-item"><a class="nav-link" data-tab="eventlog" href="#tab-eventlog">Event Log</a></li>
        <li class="nav-item"><a class="nav-link" data-tab="bycustomer" href="#tab-bycustomer">By Customer</a></li>
        <li class="nav-item"><a class="nav-link" data-tab="export" href="#tab-export">Export</a></li>
    </ul>

    <div class="tab-content" style="padding-top:20px;">

        <!-- Overview tab -->
        <div id="tab-overview" class="tab-pane active">
            <div class="row mb-3">
                @foreach (var item in Model.Summary)
                {
                    <div class="col-md-3">
                        <div class="card text-center p-3">
                            <h3>@item.Count</h3>
                            <p>@item.EventType.Replace("_", " ")</p>
                        </div>
                    </div>
                }
            </div>
        </div>

        <!-- Event Log tab (loaded via AJAX) -->
        <div id="tab-eventlog" class="tab-pane" style="display:none;">
            <div id="eventlog-container">Loading...</div>
        </div>

        <!-- By Customer tab (loaded via AJAX) -->
        <div id="tab-bycustomer" class="tab-pane" style="display:none;">
            <div id="bycustomer-container">
                <form id="bycustomer-form">
                    <div class="input-group mb-3" style="max-width:400px;">
                        <input type="email" id="customer-email-input" class="form-control" placeholder="Customer email" />
                        <button class="btn btn-primary" type="submit">Search</button>
                    </div>
                </form>
                <div id="bycustomer-results"></div>
            </div>
        </div>

        <!-- Export tab (loaded via AJAX) -->
        <div id="tab-export" class="tab-pane" style="display:none;">
            <div id="export-container">Loading...</div>
        </div>
    </div>
</div>

<script>
document.querySelectorAll('[data-tab]').forEach(function(link) {
    link.addEventListener('click', function(e) {
        e.preventDefault();
        document.querySelectorAll('.tab-pane').forEach(function(p) { p.style.display = 'none'; });
        document.querySelectorAll('.nav-link').forEach(function(l) { l.classList.remove('active'); });
        this.classList.add('active');
        var pane = document.getElementById('tab-' + this.dataset.tab);
        pane.style.display = '';

        if (this.dataset.tab === 'eventlog' && !pane.dataset.loaded) {
            fetch('@Url.Action("EventLog")').then(r => r.text()).then(function(html) {
                document.getElementById('eventlog-container').innerHTML = html;
                pane.dataset.loaded = '1';
            });
        }
        if (this.dataset.tab === 'export' && !pane.dataset.loaded) {
            fetch('@Url.Action("Export")').then(r => r.text()).then(function(html) {
                document.getElementById('export-container').innerHTML = html;
                pane.dataset.loaded = '1';
            });
        }
    });
});

document.getElementById('bycustomer-form').addEventListener('submit', function(e) {
    e.preventDefault();
    var email = document.getElementById('customer-email-input').value;
    fetch('@Url.Action("ByCustomer")?customerEmail=' + encodeURIComponent(email))
        .then(r => r.text())
        .then(function(html) { document.getElementById('bycustomer-results').innerHTML = html; });
});
</script>
```

- [ ] **Step 3: Create _EventLog.cshtml**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/_EventLog.cshtml`:

```html
@model Widgets.ActivityTracking.Models.EventLogModel

<form method="get" asp-action="EventLog" class="mb-3 d-flex gap-2 flex-wrap">
    <input name="customerId" value="@Model.FilterCustomerId" placeholder="Customer ID" class="form-control" style="width:160px;" />
    <select name="eventType" class="form-control" style="width:160px;">
        <option value="">All event types</option>
        @foreach (var t in Widgets.ActivityTracking.ActivityTrackingDefaults.AllEventTypes)
        {
            <option value="@t" selected="@(Model.FilterEventType == t)">@t.Replace("_", " ")</option>
        }
    </select>
    <input name="from" type="date" value="@Model.FilterFrom?.ToString("yyyy-MM-dd")" class="form-control" style="width:140px;" />
    <input name="to" type="date" value="@Model.FilterTo?.ToString("yyyy-MM-dd")" class="form-control" style="width:140px;" />
    <button type="submit" class="btn btn-primary">Search</button>
</form>

<table class="table table-bordered table-striped">
    <thead>
        <tr>
            <th>Time</th>
            <th>Customer ID</th>
            <th>Event</th>
            <th>Page / Product</th>
            <th>Session</th>
        </tr>
    </thead>
    <tbody>
        @foreach (var e in Model.Events)
        {
            <tr>
                <td>@e.CreatedOnUtc.ToString("yyyy-MM-dd HH:mm:ss")</td>
                <td>@e.CustomerId</td>
                <td><span class="badge bg-primary">@e.EventType</span></td>
                <td>@(e.ProductName ?? e.PageUrl)</td>
                <td style="font-size:0.8em;color:#888;">@e.SessionId</td>
            </tr>
        }
    </tbody>
</table>

<p>Showing @Model.Events.Count of @Model.TotalCount total events.</p>
```

- [ ] **Step 4: Create _ByCustomer.cshtml**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/_ByCustomer.cshtml`:

```html
@model Widgets.ActivityTracking.Models.ByCustomerModel

@if (Model.Events.Any())
{
    var sessions = Model.Events.GroupBy(e => e.SessionId).OrderByDescending(g => g.Max(e => e.CreatedOnUtc));
    <p>Found <strong>@Model.Events.Count</strong> events across <strong>@sessions.Count()</strong> sessions for <strong>@Model.CustomerEmail</strong>.</p>

    @foreach (var session in sessions)
    {
        <div class="card mb-3">
            <div class="card-header">Session: @session.Key — @session.Min(e => e.CreatedOnUtc).ToString("yyyy-MM-dd HH:mm") to @session.Max(e => e.CreatedOnUtc).ToString("HH:mm")</div>
            <ul class="list-group list-group-flush">
                @foreach (var e in session.OrderBy(x => x.CreatedOnUtc))
                {
                    <li class="list-group-item d-flex justify-content-between">
                        <span><span class="badge bg-secondary">@e.EventType</span> @(e.ProductName ?? e.PageUrl)</span>
                        <small class="text-muted">@e.CreatedOnUtc.ToString("HH:mm:ss")</small>
                    </li>
                }
            </ul>
        </div>
    }
}
else if (!string.IsNullOrEmpty(Model.CustomerEmail))
{
    <p class="text-muted">No events found for <strong>@Model.CustomerEmail</strong>.</p>
}
```

- [ ] **Step 5: Create _Export.cshtml**

Create `src/Plugins/Widgets.ActivityTracking/Areas/Admin/Views/ActivityTrackingReport/_Export.cshtml`:

```html
@model Widgets.ActivityTracking.Models.ExportModel

<form method="post" asp-action="ExportCsv">
    <div class="row mb-3">
        <div class="col-md-3">
            <label>From</label>
            <input asp-for="From" type="date" class="form-control" value="@Model.From.ToString("yyyy-MM-dd")" />
        </div>
        <div class="col-md-3">
            <label>To</label>
            <input asp-for="To" type="date" class="form-control" value="@Model.To.ToString("yyyy-MM-dd")" />
        </div>
    </div>

    <div class="mb-3">
        <label>Event types (leave all unchecked to export all)</label>
        <div class="d-flex flex-wrap gap-2 mt-1">
            @foreach (var t in Widgets.ActivityTracking.ActivityTrackingDefaults.AllEventTypes)
            {
                <div class="form-check">
                    <input class="form-check-input" type="checkbox" name="EventTypes" value="@t" id="et_@t" />
                    <label class="form-check-label" for="et_@t">@t.Replace("_", " ")</label>
                </div>
            }
        </div>
    </div>

    <button type="submit" class="btn btn-success">Download CSV</button>
</form>
```

- [ ] **Step 6: Build to verify**

```bash
dotnet build src/Plugins/Widgets.ActivityTracking/Widgets.ActivityTracking.csproj
```

Expected: Build succeeded.

- [ ] **Step 7: Run all tests**

```bash
dotnet test src/Tests/Grand.Plugins.ActivityTracking.Tests/Grand.Plugins.ActivityTracking.Tests.csproj -v n
```

Expected: All tests pass.

- [ ] **Step 8: Commit**

```bash
git add src/Plugins/Widgets.ActivityTracking/Areas/Admin/
git commit -m "feat: add admin report controller and tabbed dashboard views"
```

---

## Task 11: Full solution build and integration smoke test

- [ ] **Step 1: Build the entire solution**

```bash
dotnet build GrandNode.sln --configuration Debug
```

Expected: Build succeeded. Any errors at this stage are likely namespace mismatches or missing `using` statements — fix them before proceeding.

- [ ] **Step 2: Run all tests**

```bash
dotnet test GrandNode.sln
```

Expected: All tests pass, including the new `Grand.Plugins.ActivityTracking.Tests` project.

- [ ] **Step 3: Start MongoDB (required for manual test)**

```bash
docker run -d -p 127.0.0.1:27017:27017 --name mongodb mongo
```

Skip if MongoDB is already running.

- [ ] **Step 4: Run the app and install the plugin**

```bash
dotnet run --project src/Web/Grand.Web
```

1. Open `http://localhost:5000` (or configured port).
2. Log in to the admin panel.
3. Go to **Configuration → Plugins → Manage Plugins**.
4. Find "Activity Tracking Widget" and click **Install**.
5. Go to **Widgets → Activity Tracking → Configure** and verify settings save correctly.
6. Visit the storefront as a logged-in customer — open browser DevTools Network tab, look for `POST /activity/track` requests firing after `FlushIntervalSeconds`.
7. Go to **Widgets → Activity Tracking → Reports** — verify the Overview tab shows event counts.

- [ ] **Step 5: Final commit**

```bash
git add .
git commit -m "feat: complete Widgets.ActivityTracking plugin"
```

---

## Known Caveats

1. **`IsGuest()` method** — verify the exact API for checking if a customer is a guest in `Grand.Domain.Customers.Customer`. Search for `IsGuest` in the codebase. It may be a property or extension method.

2. **`IPagedList` / `PagedList`** — if `PagedList<T>` is not found in `Grand.SharedKernel`, search for it across `Grand.Data` and `Grand.Domain`. Adjust the `using` statement accordingly.

3. **`TableCollection` for TTL index** — the TTL index creation (deferred from Task 6) requires access to the underlying MongoDB collection via `IRepository<T>`. Once the app is running and the collection confirmed, add index creation to `ActivityTrackingService`'s constructor using `_repository.TableCollection<UserActivityEvent>()`.

4. **Admin layout and Tag Helpers** — the Razor views use `_AdminLayout` and tag helpers from `Grand.Web.Admin`. If the views don't resolve these, check `_ViewImports.cshtml` in other admin plugin views (e.g., `Widgets.GoogleAnalytics/Areas/Admin/Views/`) and add a matching `_ViewImports.cshtml` to the report and config view folders.

5. **`Grand.Tests.Common.props`** — if the test project can't find this shared props file, look at neighbouring test projects' `.csproj` files for the correct import path and package references (`MSTest.TestFramework`, `MSTest.TestAdapter`, `Moq`), and replicate them directly in the new `.csproj`.
