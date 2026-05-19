using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Widgets.ActivityTracking.Models;

namespace Widgets.ActivityTracking.Components;

public class WidgetsActivityTrackingViewComponent : ViewComponent
{
    private readonly ISettingService _settingService;
    private readonly IContextAccessor _contextAccessor;
    private readonly IGroupService _groupService;

    public WidgetsActivityTrackingViewComponent(
        ISettingService settingService,
        IContextAccessor contextAccessor,
        IGroupService groupService)
    {
        _settingService = settingService;
        _contextAccessor = contextAccessor;
        _groupService = groupService;
    }

    public async Task<IViewComponentResult> InvokeAsync(string widgetZone, object additionalData)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeId);

        if (!settings.IsEnabled)
            return Content(string.Empty);

        var customer = _contextAccessor.WorkContext.CurrentCustomer;
        if (customer == null || await _groupService.IsGuest(customer))
            return Content(string.Empty);

        var model = new TrackerConfigModel {
            Endpoint = "/activity/track",
            FlushIntervalSeconds = settings.FlushIntervalSeconds,
            MaxBatchSize = settings.MaxBatchSize
        };

        return View(model);
    }
}
