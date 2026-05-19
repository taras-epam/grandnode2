# Widgets.Slider — Bootstrap Slider Plugin

**Purpose:** Adds Bootstrap 5 carousel/slider widgets to storefront pages. Admins create image-based slides with optional links, descriptions, and scheduling.

**Plugin identity:** System name `Widgets.Slider`, version 2.1.2.

## Slider Types

Sliders are scoped to one of four page types via the `SliderType` enum:

| Type | Widget Zone |
|------|-------------|
| `HomePage` | `home_page_top` |
| `Category` | `home_page_category` |
| `Collection` | `home_page_collection` |
| `Brand` | `home_page_brand` |

## Domain Model (`Domain/PictureSlider.cs`)

Each slide stores a `PictureId`, `Name`, `Description` (HTML), optional `Link`, `DisplayOrder`, `Published` flag, `FullWidth` flag, UTC start/end dates for scheduling, and a list of locale translations. Implements `ITranslationEntity` (multi-language) and `IStoreLinkEntity` (per-store visibility).

## Data Flow

**Admin (CRUD):** `WidgetsSliderController` → `SliderService` → `IRepository<PictureSlider>` (MongoDB). Mapped between `SlideModel` ↔ `PictureSlider` via custom `Extensions.cs` methods and AutoMapper.

**Frontend:** Widget zone triggers `WidgetSliderComponent`, which calls `SliderService.GetPictureSliders()` (cached, ACL-filtered, date-filtered), builds a `PublicInfoModel`, and renders `Views/Shared/Components/WidgetSlider/Default.cshtml` as a Bootstrap carousel with a 6-second autoplay interval.

## Key Behaviors

- **Caching:** Results cached per store/type/object; cache prefix `Grand.slider` cleared on any write.
- **ACL:** Filtered by current store and customer group (`SliderWidgetSettings.LimitedToStores/LimitedToGroups`).
- **Scheduling:** Slides outside their `StartDateUtc`–`EndDateUtc` window are silently skipped at render time.
- **Validation:** `SlideValidator` enforces that category/collection/brand sliders have their respective object IDs set.
- **Install:** Creates two sample banner slides and inserts 40+ localization resource strings.

## Key Files

| File | Purpose |
|------|---------|
| `Manifest.cs` | Plugin metadata and registration |
| `SliderWidgetPlugin.cs` | Install/uninstall logic, sample data |
| `SliderWidgetProvider.cs` | Widget provider interface, widget zones |
| `StartupApplication.cs` | DI registration |
| `SliderWidgetSettings.cs` | Plugin configuration (store/group restrictions) |
| `SliderWidgetDefaults.cs` | Constants and widget zone names |
| `Domain/PictureSlider.cs` | Main data entity |
| `Domain/SliderType.cs` | Slider type enumeration |
| `Services/SliderService.cs` | Data access with caching and ACL |
| `Areas/Admin/Controllers/WidgetsSliderController.cs` | Admin CRUD actions |
| `Components/WidgetSliderComponent.cs` | Frontend widget rendering logic |
| `Views/Shared/Components/WidgetSlider/Default.cshtml` | Bootstrap carousel template |
| `Infrastructure/Mapper/SliderMapperConfiguration.cs` | AutoMapper profiles |
| `Extensions.cs` | Entity↔model mapping helpers |
| `Validators/SlideValidator.cs` | FluentValidation rules |