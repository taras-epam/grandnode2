using Grand.Business.Core.Interfaces.Common.Configuration;
using Grand.Business.Core.Interfaces.Common.Directory;
using Grand.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Widgets.ActivityTracking.Domain;
using Widgets.ActivityTracking.Models;
using Widgets.ActivityTracking.Services;

namespace Widgets.ActivityTracking.Controllers;

[Route("activity")]
public class ActivityTrackingController : Controller
{
    private readonly IActivityTrackingService _service;
    private readonly ISettingService _settingService;
    private readonly IContextAccessor _contextAccessor;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IGroupService _groupService;
    private readonly ILogger<ActivityTrackingController> _logger;

    public ActivityTrackingController(
        IActivityTrackingService service,
        ISettingService settingService,
        IContextAccessor contextAccessor,
        IHttpContextAccessor httpContextAccessor,
        IGroupService groupService,
        ILogger<ActivityTrackingController> logger = null)
    {
        _service = service;
        _settingService = settingService;
        _contextAccessor = contextAccessor;
        _httpContextAccessor = httpContextAccessor;
        _groupService = groupService;
        _logger = logger;
    }

    [HttpPost("track")]
    public async Task<IActionResult> Track([FromBody] List<ActivityEventDto> batch)
    {
        var storeId = _contextAccessor.StoreContext.CurrentStore.Id;
        var settings = await _settingService.LoadSetting<ActivityTrackingSettings>(storeId);

        if (!settings.IsEnabled)
            return NoContent();

        var customer = _contextAccessor.WorkContext.CurrentCustomer;
        if (customer == null)
            return NoContent();
        if (!await _groupService.IsRegistered(customer))
            return NoContent();

        if (batch == null || batch.Count == 0)
            return Ok();

        if (batch.Count > settings.MaxBatchSize)
            return BadRequest();

        if (batch.Any(dto => string.IsNullOrEmpty(dto.EventType) || string.IsNullOrEmpty(dto.PageUrl)))
            return BadRequest();

        var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
        var ua = _httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString();

        var events = batch.Select(dto => new UserActivityEvent {
            CustomerId = customer.Id,
            StoreId = storeId,
            SessionId = dto.SessionId,
            EventType = dto.EventType,
            PageUrl = dto.PageUrl,
            PageTitle = dto.PageTitle,
            ScrollDepthPercent = dto.ScrollDepthPercent,
            TimeOnPageSeconds = dto.TimeOnPageSeconds,
            ProductId = dto.ProductId,
            ProductName = dto.ProductName,
            VariantId = dto.VariantId,
            SearchQuery = dto.SearchQuery,
            CategoryId = dto.CategoryId,
            FilterApplied = dto.FilterApplied,
            IpAddress = ip,
            UserAgent = ua,
            CreatedOnUtc = DateTime.UtcNow
        }).ToList();

        try
        {
            await _service.SaveEventsAsync(events);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to save activity events for customer {CustomerId}", customer.Id);
        }

        return Ok();
    }
}
