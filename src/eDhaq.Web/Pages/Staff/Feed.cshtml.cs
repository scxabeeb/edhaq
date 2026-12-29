using eDhaq.Data;
using eDhaq.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace eDhaq.Web.Pages.Staff;

/// <summary>
/// JSON feed polled by staff.js: recent bookings, pickups, deliveries and
/// collected payments, plus the counts shown in the sidebar.
/// </summary>
[Authorize(Roles = "Administrator,LaundryStaff")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class FeedModel : PageModel
{
    private const int MaxPerType = 25;
    private readonly AppDbContext _db;

    public FeedModel(AppDbContext db)
    {
        _db = db;
    }

    public record FeedEvent(string Key, string Type, string Title, string Text, string Url, long At);

    public async Task<IActionResult> OnGetAsync()
    {
        var from = DateTime.UtcNow.AddDays(-2);

        var bookings = await _db.Orders
            .Where(x => x.CreatedAt >= from && x.Status != OrderStatus.Cancelled)
            .OrderByDescending(x => x.CreatedAt)
            .Take(MaxPerType)
            .Select(x => new
            {
                x.Id,
                x.OrderNumber,
                x.CreatedAt,
                x.TotalAmount,
                x.Customer.User.FirstName,
                x.Customer.User.LastName
            })
            .ToListAsync();

        var jobs = await _db.DriverAssignments
            .Where(x => x.Status == DriverJobAction.Completed && x.CompletedAt != null && x.CompletedAt >= from)
            .OrderByDescending(x => x.CompletedAt)
            .Take(MaxPerType * 2)
            .Select(x => new
            {
                x.Id,
                x.IsPickup,
                CompletedAt = x.CompletedAt!.Value,
                x.Order.OrderNumber,
                x.Driver.User.FirstName,
                x.Driver.User.LastName
            })
            .ToListAsync();

        var payments = await _db.Payments
            .Where(x => x.Status == PaymentStatus.Paid && x.PaidAt != null && x.PaidAt >= from)
            .OrderByDescending(x => x.PaidAt)
            .Take(MaxPerType)
            .Select(x => new
            {
                x.Id,
                PaidAt = x.PaidAt!.Value,
                x.Amount,
                x.Method,
                x.Order.OrderNumber
            })
            .ToListAsync();

        string Manage(string orderNumber) => Url.Page("/Staff/Orders/Process", new { Search = orderNumber }) ?? "#";
        var deliveryUrl = Url.Page("/Staff/Orders/Delivery") ?? "#";

        var events = bookings
            .Select(x => new FeedEvent($"booking-{x.Id}", "booking", "New booking",
                $"{x.OrderNumber} · {x.FirstName} {x.LastName} · ${x.TotalAmount:0.00}",
                Manage(x.OrderNumber), StaffUi.UnixMs(x.CreatedAt)))
            .Concat(jobs.Select(x => new FeedEvent(
                $"{(x.IsPickup ? "pickup" : "delivery")}-{x.Id}",
                x.IsPickup ? "pickup" : "delivery",
                x.IsPickup ? "Clothes picked up" : "Order delivered",
                $"{x.OrderNumber} · by {x.FirstName} {x.LastName}",
                x.IsPickup ? Manage(x.OrderNumber) : deliveryUrl,
                StaffUi.UnixMs(x.CompletedAt))))
            .Concat(payments.Select(x => new FeedEvent($"collect-{x.Id}", "collect", "Payment collected",
                $"{x.OrderNumber} · ${x.Amount:0.00} · {x.Method}",
                deliveryUrl, StaffUi.UnixMs(x.PaidAt))))
            .OrderByDescending(x => x.At)
            .Take(60)
            .ToList();

        var active = await _db.DriverAssignments
            .Where(x => (x.Status == DriverJobAction.Pending || x.Status == DriverJobAction.Accepted)
                        && x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.IsPickup)
            .Select(g => new { IsPickup = g.Key, Count = g.Count() })
            .ToListAsync();

        var processing = new[]
        {
            OrderStatus.LaundryReceived, OrderStatus.Sorting, OrderStatus.Washing, OrderStatus.DryCleaning,
            OrderStatus.Drying, OrderStatus.Ironing, OrderStatus.Folding, OrderStatus.Packaging
        };

        return new JsonResult(new
        {
            events,
            counts = new
            {
                booking = await _db.Orders.CountAsync(x => x.Status == OrderStatus.OrderPlaced),
                pickup = active.FirstOrDefault(x => x.IsPickup)?.Count ?? 0,
                delivery = active.FirstOrDefault(x => !x.IsPickup)?.Count ?? 0,
                processing = await _db.Orders.CountAsync(x => processing.Contains(x.Status))
            }
        });
    }
}
