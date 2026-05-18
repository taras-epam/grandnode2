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
