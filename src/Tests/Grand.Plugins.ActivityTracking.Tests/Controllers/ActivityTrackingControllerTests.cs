using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Domain.Customers;
using Grand.Domain.Stores;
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
    private Mock<IGroupService> _groupServiceMock;
    private ActivityTrackingController _controller;

    [TestInitialize]
    public void Init()
    {
        _serviceMock = new Mock<IActivityTrackingService>();
        _settingServiceMock = new Mock<ISettingService>();
        _contextAccessorMock = new Mock<IContextAccessor>();
        _httpContextAccessorMock = new Mock<IHttpContextAccessor>();
        _groupServiceMock = new Mock<IGroupService>();

        _serviceMock.Setup(s => s.SaveEventsAsync(It.IsAny<IList<UserActivityEvent>>()))
            .Returns(Task.CompletedTask);

        _controller = new ActivityTrackingController(
            _serviceMock.Object,
            _settingServiceMock.Object,
            _contextAccessorMock.Object,
            _httpContextAccessorMock.Object,
            _groupServiceMock.Object);
    }

    private void SetupStore(string storeId = "s1")
    {
        _contextAccessorMock
            .Setup(ca => ca.StoreContext.CurrentStore)
            .Returns(new Store { Id = storeId });
    }

    private void SetupCustomer(Customer customer)
    {
        _contextAccessorMock
            .Setup(ca => ca.WorkContext.CurrentCustomer)
            .Returns(customer);
    }

    [TestMethod]
    public async Task Track_WhenPluginDisabled_Returns204()
    {
        // Arrange
        var storeId = "s1";
        SetupStore(storeId);
        SetupCustomer(new Customer { Id = "c1" });
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(storeId))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = false });

        // Act
        var result = await _controller.Track(new List<ActivityEventDto>());

        // Assert
        Assert.IsInstanceOfType(result, typeof(NoContentResult));
        _serviceMock.Verify(s => s.SaveEventsAsync(It.IsAny<IList<UserActivityEvent>>()), Times.Never);
    }

    [TestMethod]
    public async Task Track_WhenAnonymousCustomer_Returns204()
    {
        var storeId = "s1";
        SetupStore(storeId);
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(storeId))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true });

        // Simulate null customer
        SetupCustomer(null);

        var result = await _controller.Track(new List<ActivityEventDto> { new() { EventType = "page_view" } });

        Assert.IsInstanceOfType(result, typeof(NoContentResult));
    }

    [TestMethod]
    public async Task Track_WhenGuestCustomerWithValidId_Returns204()
    {
        var storeId = "s1";
        SetupStore(storeId);
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(storeId))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true });

        // Guest customer has a valid Id but is NOT registered
        var guestCustomer = new Customer { Id = "guest-123" };
        SetupCustomer(guestCustomer);
        _groupServiceMock.Setup(g => g.IsRegistered(guestCustomer)).ReturnsAsync(false);

        var result = await _controller.Track(new List<ActivityEventDto> { new() { EventType = "page_view" } });

        Assert.IsInstanceOfType(result, typeof(NoContentResult));
    }

    [TestMethod]
    public async Task Track_ValidBatch_CallsSaveEventsAsync()
    {
        var storeId = "s1";
        var customerId = "c1";
        SetupStore(storeId);
        var registeredCustomer = new Customer { Id = customerId };
        SetupCustomer(registeredCustomer);
        _groupServiceMock.Setup(g => g.IsRegistered(It.IsAny<Customer>())).ReturnsAsync(true);
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(storeId))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true, MaxBatchSize = 50 });

        _httpContextAccessorMock.Setup(h => h.HttpContext).Returns(new DefaultHttpContext());

        var batch = new List<ActivityEventDto> {
            new() { EventType = "page_view", PageUrl = "/home", SessionId = "sess1" }
        };

        var result = await _controller.Track(batch);

        Assert.IsInstanceOfType(result, typeof(OkResult));
        _serviceMock.Verify(
            s => s.SaveEventsAsync(It.Is<IList<UserActivityEvent>>(list =>
                list.Count == 1 &&
                list[0].CustomerId == customerId &&
                list[0].StoreId == storeId &&
                list[0].EventType == "page_view")),
            Times.Once);
    }

    [TestMethod]
    public async Task Track_OversizedBatch_ReturnsBadRequest()
    {
        var storeId = "s1";
        SetupStore(storeId);
        SetupCustomer(new Customer { Id = "c1" });
        _groupServiceMock.Setup(g => g.IsRegistered(It.IsAny<Customer>())).ReturnsAsync(true);
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(storeId))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true, MaxBatchSize = 2 });

        var batch = Enumerable.Range(1, 5)
            .Select(_ => new ActivityEventDto { EventType = "page_view", PageUrl = "/x" })
            .ToList();

        var result = await _controller.Track(batch);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }

    [TestMethod]
    public async Task Track_BatchWithMissingEventType_ReturnsBadRequest()
    {
        var storeId = "s1";
        SetupStore(storeId);
        _settingServiceMock
            .Setup(s => s.LoadSetting<ActivityTrackingSettings>(storeId))
            .ReturnsAsync(new ActivityTrackingSettings { IsEnabled = true, MaxBatchSize = 50 });

        var customer = new Customer { Id = "c1" };
        SetupCustomer(customer);
        _groupServiceMock.Setup(g => g.IsRegistered(customer)).ReturnsAsync(true);

        var batch = new List<ActivityEventDto> {
            new() { EventType = "", PageUrl = "/home" }  // missing EventType
        };

        var result = await _controller.Track(batch);

        Assert.IsInstanceOfType(result, typeof(BadRequestResult));
    }
}
