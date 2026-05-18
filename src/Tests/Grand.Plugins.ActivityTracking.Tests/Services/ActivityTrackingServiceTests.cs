using Grand.Business.Core.Interfaces.Customers;
using Grand.Data;
using Grand.Domain.Customers;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Services;

namespace Grand.Plugins.ActivityTracking.Tests.Services;

[TestClass]
public class ActivityTrackingServiceTests
{
    private Mock<IRepository<UserActivityEvent>> _repositoryMock;
    private Mock<ICustomerService> _customerServiceMock;
    private ActivityTrackingService _service;

    [TestInitialize]
    public void Init()
    {
        _repositoryMock = new Mock<IRepository<UserActivityEvent>>();
        _customerServiceMock = new Mock<ICustomerService>();
        _service = new ActivityTrackingService(_repositoryMock.Object, _customerServiceMock.Object);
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
        _customerServiceMock
            .Setup(cs => cs.GetCustomerById("c1"))
            .ReturnsAsync(new Customer { Id = "c1", Email = "test@example.com" });

        var csv = await _service.ExportToCsvAsync("s1", now.AddDays(-1), now.AddDays(1));

        Assert.IsNotNull(csv);
        Assert.IsTrue(csv.Length > 0);
        var text = System.Text.Encoding.UTF8.GetString(csv);
        StringAssert.Contains(text, "timestamp");      // header row
        StringAssert.Contains(text, "customerEmail");  // new header column
        StringAssert.Contains(text, "page_view");      // data row
    }
}
