using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Localization;
using Grand.Infrastructure.Plugins;

namespace Widgets.ActivityTracking;

public class ActivityTrackingPlugin(
    ISettingService settingService,
    IPluginTranslateResource pluginTranslateResource)
    : BasePlugin, IPlugin
{
    /// <summary>
    ///     Gets a configuration page URL
    /// </summary>
    public override string ConfigurationUrl()
    {
        return ActivityTrackingDefaults.ConfigurationUrl;
    }

    /// <summary>
    ///     Install plugin
    /// </summary>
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

    /// <summary>
    ///     Uninstall plugin
    /// </summary>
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
