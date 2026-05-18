# Widgets.GoogleAnalytics Plugin

**Version:** 2.1.1  
**Author:** grandnode team  
**Type:** Widget Plugin

## Overview

This plugin integrates Google Analytics (via gtag.js / Google Tag Manager) into GrandNode 2 storefronts. It injects the Google Analytics tracking script on every page and fires a detailed ecommerce `purchase` event on the checkout completion page.

---

## Features

- **Page tracking** — injects gtag.js on every storefront page via two widget zones (`body_end_html_tag_before`, `clean_body_end_html_tag_before`)
- **Ecommerce conversion tracking** — sends a `purchase` event on the checkout-completed page with full order and line-item data
- **Configurable scripts** — admins can customize the tracking and ecommerce script templates using placeholder tokens
- **Consent / GDPR support** — implements `IConsentCookie`; tracking can be suppressed when the user has not accepted the Google Analytics consent cookie
- **Per-store configuration** — settings are scoped per store

---

## Configuration

Settings are stored in `GoogleAnalyticsEcommerceSettings`:

| Field | Description |
|---|---|
| `GoogleId` | Google Analytics measurement ID (e.g. `G-XXXXXXXXXX`) |
| `TrackingScript` | Full gtag.js template; supports `{GOOGLEID}` and `{ECOMMERCE}` placeholders |
| `EcommerceScript` | Template for the `gtag('event', 'purchase', {...})` call; supports order-level placeholders |
| `EcommerceDetailScript` | Template for individual order-line items inside the `items` array |
| `IncludingTax` | Whether unit prices and shipping reported to GA include tax |
| `AllowToDisableConsentCookie` | When enabled, skips tracking if the user has not consented |
| `ConsentDefaultState` | Default consent state used when no explicit user preference is stored |
| `ConsentName` | Display name for the consent cookie entry ("Google Analytics") |
| `ConsentDescription` | Description shown in the cookie-consent UI |
| `DisplayOrder` | Rendering priority of the widget |

### Default tracking script template (gtag.js)

```html
<!-- Google tag (gtag.js) -->
<script async src='https://www.googletagmanager.com/gtag/js?id={GOOGLEID}'></script>
<script>
    window.dataLayer = window.dataLayer || [];
    function gtag(){dataLayer.push(arguments);}
    gtag('js', new Date());
    gtag('config', '{GOOGLEID}');
    {ECOMMERCE}
</script>
```

### Default ecommerce event template

```javascript
gtag('event', 'purchase', {
    transaction_id: '{ORDERID}',
    value: {TOTAL},
    tax: {TAX},
    shipping: {SHIP},
    currency: '{CURRENCY}',
    city: '{CITY}',
    state: '{STATEPROVINCE}',
    country: '{COUNTRY}',
    items: [{DETAILS}]
});
```

### Line-item placeholders

`{PRODUCTID}`, `{PRODUCTNAME}`, `{CATEGORYNAME}`, `{UNITPRICE}`, `{QUANTITY}`, `{SKU}`

---

## How It Works

1. **Widget rendering** — `GoogleAnalyticProvider` advertises both widget zones. When the view component (`WidgetsGoogleAnalyticsViewComponent`) is invoked:
   - If consent is required and the user has not consented, it returns empty content.
   - If the current route is the checkout-completed page, it builds the ecommerce `purchase` event by loading the order, its items, and resolving product/category/country data.
   - Otherwise it outputs only the base tracking script (with an empty `{ECOMMERCE}` slot).
2. **Script generation** — numeric values are formatted with `en-US` culture (decimal point) regardless of server locale. Special characters in product names, city, state, and country are escaped for JavaScript string safety.
3. **Category selection** — when a product belongs to multiple categories, the one with the lowest `DisplayOrder` is used.

---

## Admin Interface

Route: **Admin → Widgets → Google Analytics → Configure**

- Enter the Google ID and optionally customise the script templates.
- The "Pre-configure" button fills in the default gtag.js templates automatically.
- The `{ECOMMERCE}` placeholder only fires purchase events when the "Disable order completed page" store setting is **unchecked**.

---

## Consent / GDPR

The plugin registers a consent cookie via `GoogleAnalyticsConsentCookie` (`IConsentCookie`). When `AllowToDisableConsentCookie` is `true`, the view component checks `ICookiePreference` before outputting any script. If the user has declined or no preference exists and `ConsentDefaultState` is `false`, no tracking code is rendered.

---

## File Structure

```
Widgets.GoogleAnalytics/
├── Manifest.cs                          # Plugin metadata
├── StartupApplication.cs                # DI registration
├── GoogleAnalyticPlugin.cs              # Install / uninstall lifecycle
├── GoogleAnalyticProvider.cs            # IWidgetProvider — zone registration
├── GoogleAnalyticDefaults.cs            # String constants
├── GoogleAnalyticsEcommerceSettings.cs  # ISettings model
├── GoogleAnalyticsConsentCookie.cs      # IConsentCookie implementation
├── Components/
│   └── WidgetsGoogleAnalyticsViewComponent.cs   # Core rendering logic
├── Models/
│   └── ConfigurationModel.cs            # Admin form view-model
├── Areas/Admin/
│   └── Controllers/
│       └── WidgetsGoogleAnalyticsController.cs  # Configure GET/POST
└── Views/
    └── Shared/Components/WidgetsGoogleAnalytics/
        └── Default.cshtml               # Outputs raw tracking HTML
```

---

## Install / Uninstall

**Install** creates default settings pre-populated with the gtag.js templates and registers 16 localisation resource strings for all configuration labels.  
**Uninstall** removes all settings and the localisation strings.