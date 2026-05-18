using Grand.Business.Core.Interfaces.Customers;
using Grand.Domain.Permissions;
using Grand.Infrastructure;
using Grand.Web.Common.Controllers;
using Grand.Web.Common.Security.Authorization;
using Microsoft.AspNetCore.Mvc;
using Widgets.ActivityTracking.Models;
using Widgets.ActivityTracking.Services;

namespace Widgets.ActivityTracking.Areas.Admin.Controllers;

[PermissionAuthorize(PermissionSystemName.Widgets)]
public class ActivityTrackingReportController : BaseAdminPluginController
{
    private readonly IActivityTrackingService _service;
    private readonly IContextAccessor _contextAccessor;
    private readonly ICustomerService _customerService;

    public ActivityTrackingReportController(
        IActivityTrackingService service,
        IContextAccessor contextAccessor,
        ICustomerService customerService)
    {
        _service = service;
        _contextAccessor = contextAccessor;
        _customerService = customerService;
    }

    public async Task<IActionResult> Index(DateTime? from = null, DateTime? to = null)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
        var dateFrom = from ?? DateTime.UtcNow.AddDays(-30);
        var dateTo = to ?? DateTime.UtcNow;

        var summary = await _service.GetSummaryAsync(storeId, dateFrom, dateTo);

        var model = new ActivityReportModel {
            Summary = summary,
            From = dateFrom,
            To = dateTo
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> EventLog(
        string customerId = null, string eventType = null,
        DateTime? from = null, DateTime? to = null,
        int pageIndex = 0, int pageSize = 50)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;

        var events = await _service.GetEventsAsync(
            customerId: customerId, storeId: storeId,
            eventType: eventType, from: from, to: to,
            pageIndex: pageIndex, pageSize: pageSize);

        var model = new EventLogModel {
            Events = events.ToList(),
            TotalCount = events.TotalCount,
            PageIndex = pageIndex,
            PageSize = pageSize,
            FilterCustomerId = customerId,
            FilterEventType = eventType,
            FilterFrom = from,
            FilterTo = to
        };

        return PartialView("_EventLog", model);
    }

    [HttpGet]
    public async Task<IActionResult> ByCustomer(string customerEmail = null)
    {
        var model = new ByCustomerModel { CustomerEmail = customerEmail };

        if (!string.IsNullOrWhiteSpace(customerEmail))
        {
            var customer = await _customerService.GetCustomerByEmail(customerEmail);
            if (customer != null)
            {
                var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
                var events = await _service.GetEventsAsync(
                    customerId: customer.Id, storeId: storeId,
                    pageIndex: 0, pageSize: 500);
                model.Events = events.ToList();
            }
        }

        return PartialView("_ByCustomer", model);
    }

    [HttpGet]
    public IActionResult Export()
    {
        return PartialView("_Export", new ExportModel {
            From = DateTime.UtcNow.AddDays(-30),
            To = DateTime.UtcNow
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExportCsv(ExportModel model)
    {
        var storeId = model.StoreId ?? _contextAccessor.StoreContext.CurrentStore.Id;
        var csv = await _service.ExportToCsvAsync(
            storeId,
            model.From,
            model.To,
            model.EventTypes?.Any() == true ? model.EventTypes : null);

        return File(csv, "text/csv", $"activity-export-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}
