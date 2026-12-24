using FlowDesk.Application.Common;
using FlowDesk.Application.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Notifications;

/// <summary>The caller's own notifications from every workspace they belong to.</summary>
[ApiController]
[Route("api/me/notifications")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class NotificationsController(NotificationService notifications) : ControllerBase
{
    /// <summary>Lists notifications, newest first.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<NotificationDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<NotificationDto>> List([FromQuery] NotificationQuery query, CancellationToken ct) =>
        notifications.ListAsync(query, ct);

    /// <summary>Counts unread notifications.</summary>
    [HttpGet("unread-count")]
    [ProducesResponseType<UnreadCountDto>(StatusCodes.Status200OK)]
    public Task<UnreadCountDto> UnreadCount(CancellationToken ct) => notifications.CountUnreadAsync(ct);

    /// <summary>Marks one notification as read.</summary>
    [HttpPost("{notificationId:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Read(Guid notificationId, CancellationToken ct)
    {
        await notifications.MarkReadAsync(notificationId, ct);
        return NoContent();
    }

    /// <summary>Marks all notifications as read.</summary>
    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReadAll(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(ct);
        return NoContent();
    }
}
