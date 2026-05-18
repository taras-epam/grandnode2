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
