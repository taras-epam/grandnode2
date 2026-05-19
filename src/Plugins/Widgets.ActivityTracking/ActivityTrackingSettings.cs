using Grand.Domain.Configuration;

namespace Widgets.ActivityTracking;

public class ActivityTrackingSettings : ISettings
{
    public bool IsEnabled { get; set; } = true;
    public int FlushIntervalSeconds { get; set; } = 5;
    public int MaxBatchSize { get; set; } = 50;
    public int RetentionDays { get; set; } = 90;
}
