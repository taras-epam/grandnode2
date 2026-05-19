using Grand.Business.Core.Interfaces.Cms;
using Grand.Business.Core.Interfaces.Common.Localization;

namespace Widgets.ActivityTracking;

public class ActivityTrackingProvider : IWidgetProvider
{
    private readonly ITranslationService _translationService;

    public ActivityTrackingProvider(ITranslationService translationService)
    {
        _translationService = translationService;
    }

    public string ConfigurationUrl => ActivityTrackingDefaults.ConfigurationUrl;
    public string SystemName => ActivityTrackingDefaults.SystemName;
    public string FriendlyName => _translationService.GetResource(ActivityTrackingDefaults.FriendlyName);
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
