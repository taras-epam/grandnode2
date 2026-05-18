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
        //load settings for a chosen store scope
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
        //load settings for a chosen store scope
        var storeScope = await _adminStoreService.GetActiveStore();
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeScope);

        settings.IsEnabled = model.IsEnabled;
        settings.FlushIntervalSeconds = model.FlushIntervalSeconds;
        settings.MaxBatchSize = model.MaxBatchSize;
        settings.RetentionDays = model.RetentionDays;

        await _settingService.SaveSetting(settings, storeScope);

        //now clear settings cache
        await _settingService.ClearCache();

        Success(_translationService.GetResource("Admin.Plugins.Saved"));

        return await Configure();
    }
}
