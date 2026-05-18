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
}
