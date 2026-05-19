namespace Widgets.ActivityTracking.Models;

public class ConfigurationModel
{
    public bool IsEnabled { get; set; }
    public int FlushIntervalSeconds { get; set; }
    public int MaxBatchSize { get; set; }
    public int RetentionDays { get; set; }
    public string StoreScope { get; set; }
}
