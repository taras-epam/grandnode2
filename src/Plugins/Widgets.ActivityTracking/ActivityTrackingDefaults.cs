namespace Widgets.ActivityTracking;

public static class ActivityTrackingDefaults
{
    public const string SystemName = "Widgets.ActivityTracking";
    public const string FriendlyName = "Widgets.ActivityTracking.FriendlyName";
    public const string ConfigurationUrl = "/Admin/ActivityTrackingConfig/Configure";
    public const string ComponentName = "WidgetsActivityTracking";

    public const string PageView = "page_view";
    public const string PageExit = "page_exit";
    public const string ProductView = "product_view";
    public const string ProductImageZoom = "product_image_zoom";
    public const string VariantSelected = "variant_selected";
    public const string AddToCart = "add_to_cart";
    public const string AddToWishlist = "add_to_wishlist";
    public const string SearchPerformed = "search_performed";
    public const string CategoryViewed = "category_viewed";
    public const string FilterApplied = "filter_applied";

    public static readonly IReadOnlyList<string> AllEventTypes = new List<string> {
        PageView, PageExit, ProductView, ProductImageZoom, VariantSelected,
        AddToCart, AddToWishlist, SearchPerformed, CategoryViewed, FilterApplied
    };
}
