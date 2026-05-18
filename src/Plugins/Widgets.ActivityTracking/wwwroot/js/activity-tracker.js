(function () {
  'use strict';

  try {
    var cfg = window._activityTrackerConfig;
    if (!cfg) return;

    var queue = [];
    var sessionId = (crypto && crypto.randomUUID) ? crypto.randomUUID() : Math.random().toString(36).slice(2);
    var pageStart = Date.now();
    var maxScrollDepth = 0;
    var flushing = false;

    function push(type, extra) {
      var evt = Object.assign({ sessionId: sessionId, eventType: type, pageUrl: location.pathname + location.search, pageTitle: document.title }, extra || {});
      queue.push(evt);
      if (queue.length >= cfg.maxBatchSize) flush(false);
    }

    function flush(useBeacon) {
      if (queue.length === 0 || flushing) return;
      var batch = queue.splice(0, cfg.maxBatchSize);
      var body = JSON.stringify(batch);
      if (useBeacon && navigator.sendBeacon) {
        navigator.sendBeacon(cfg.endpoint, new Blob([body], { type: 'application/json' }));
      } else {
        flushing = true;
        fetch(cfg.endpoint, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: body, keepalive: true })
          .catch(function () {})
          .finally(function () { flushing = false; });
      }
    }

    // Page view
    push('page_view');

    // Scroll depth (throttled)
    var scrollTimer;
    window.addEventListener('scroll', function () {
      clearTimeout(scrollTimer);
      scrollTimer = setTimeout(function () {
        var scrolled = window.scrollY + window.innerHeight;
        var total = document.body.scrollHeight;
        if (total > 0) {
          var depth = Math.round(scrolled / total * 100);
          if (depth > maxScrollDepth) maxScrollDepth = Math.min(depth, 100);
        }
      }, 200);
    }, { passive: true });

    // Page exit
    var exitFired = false;
    function onExit() {
      if (exitFired) return;
      exitFired = true;
      push('page_exit', {
        scrollDepthPercent: maxScrollDepth,
        timeOnPageSeconds: Math.round((Date.now() - pageStart) / 1000)
      });
      flush(true);
    }
    document.addEventListener('visibilitychange', function () { if (document.visibilityState === 'hidden') onExit(); });
    window.addEventListener('beforeunload', onExit);

    // Product view (product detail page)
    var productEl = document.querySelector('[data-productid]');
    if (productEl) push('product_view', { productId: productEl.dataset.productid, productName: document.title });

    // Image zoom
    document.addEventListener('click', function (e) {
      if (e.target.closest('[data-zoom], .product-image-zoom, .zoom-thumb')) {
        var pid = document.querySelector('[data-productid]');
        push('product_image_zoom', { productId: pid ? pid.dataset.productid : null });
      }
    });

    // Variant selection
    document.addEventListener('change', function (e) {
      var el = e.target.closest('[data-attr-seid], .product-variant-select, select[name*="attr"]');
      if (el) push('variant_selected', { variantId: el.value });
    });

    // Add to cart
    document.addEventListener('click', function (e) {
      if (e.target.closest('[data-productid] .add-to-cart-button, .add-to-cart-panel button, button.add-to-cart')) {
        var pid = document.querySelector('[data-productid]');
        push('add_to_cart', { productId: pid ? pid.dataset.productid : null });
      }
    });

    // Add to wishlist
    document.addEventListener('click', function (e) {
      if (e.target.closest('.add-to-wishlist-button, button[data-wishlist]')) push('add_to_wishlist');
    });

    // Search form submit
    document.addEventListener('submit', function (e) {
      var form = e.target.closest('form[action*="search"], form[action*="Search"]');
      if (form) {
        var input = form.querySelector('input[type="text"], input[type="search"]');
        push('search_performed', { searchQuery: input ? input.value : '' });
      }
    });

    // Category page
    if (/\/category\//i.test(location.pathname)) {
      var parts = location.pathname.split('/').filter(Boolean);
      push('category_viewed', { categoryId: parts[parts.length - 1] });
    }

    // Filter/facet changes
    document.addEventListener('change', function (e) {
      var el = e.target.closest('.filterable-facets input, .filter-item input, [data-filter]');
      if (el) push('filter_applied', { filterApplied: el.name || el.dataset.filter || el.value });
    });

    // Periodic flush
    setInterval(function () { flush(false); }, cfg.flushInterval * 1000);

  } catch (e) {
    // Silent fail — tracking errors must not surface to storefront
  }
})();
