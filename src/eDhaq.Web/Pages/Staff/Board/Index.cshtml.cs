using eDhaq.Data;
using eDhaq.Common.DTOs;
using eDhaq.Models.Entities;
using eDhaq.Models.Enums;
using eDhaq.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace eDhaq.Web.Pages.Staff.Board;

[Authorize(Roles = "Administrator,LaundryStaff")]
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IOrderService _orderService;

    public IndexModel(AppDbContext db, IOrderService orderService)
    {
        _db = db;
        _orderService = orderService;
    }

    public Dictionary<OrderStatus, List<Order>> Board { get; private set; } = [];

    [BindProperty]
    public int OrderId { get; set; }

    [BindProperty]
    public OrderStatus CurrentStatus { get; set; }

    public async Task OnGetAsync()
    {
        var statuses = new[]
        {
            OrderStatus.ClothesPickedUp,
            OrderStatus.LaundryReceived,
            OrderStatus.Sorting,
            OrderStatus.Washing,
            OrderStatus.DryCleaning,
            OrderStatus.Drying,
            OrderStatus.Ironing,
            OrderStatus.Folding,
            OrderStatus.Packaging,
            OrderStatus.ReadyForDelivery
        };

        var orders = await _db.Orders
            .Where(x => statuses.Contains(x.Status))
            .Include(x => x.Customer)
            .ThenInclude(x => x.User)
            .Include(x => x.Items)
            .ThenInclude(x => x.Service)
            .Include(x => x.DriverAssignments)
            .ThenInclude(x => x.Driver)
            .ThenInclude(x => x.User)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        Board = statuses.ToDictionary(s => s, s => orders.Where(x => x.Status == s).Take(20).ToList());
    }

    public async Task<IActionResult> OnPostMoveNextAsync()
    {
        var next = GetNextStatus(CurrentStatus);
        if (!next.HasValue)
        {
            return RedirectToPage();
        }

        var updated = await _orderService.UpdateStatusAsync(new UpdateOrderStatusDto
        {
            OrderId = OrderId,
            Status = next.Value,
            Note = "Advanced from staff board"
        }, User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, User.Identity?.Name);

        if (updated)
        {
            TempData["SuccessMessage"] = $"Order moved to {StaffUi.Label(next.Value)}.";
        }
        else
        {
            TempData["ErrorMessage"] = "Could not move this order. It may already be in a different stage.";
        }

        return RedirectToPage();
    }

    private static OrderStatus? GetNextStatus(OrderStatus status)
    {
        return status switch
        {
            OrderStatus.ClothesPickedUp => OrderStatus.LaundryReceived,
            OrderStatus.LaundryReceived => OrderStatus.Sorting,
            OrderStatus.Sorting => OrderStatus.Washing,
            OrderStatus.Washing => OrderStatus.Drying,
            OrderStatus.DryCleaning => OrderStatus.Drying,
            OrderStatus.Drying => OrderStatus.Ironing,
            OrderStatus.Ironing => OrderStatus.Folding,
            OrderStatus.Folding => OrderStatus.Packaging,
            OrderStatus.Packaging => OrderStatus.ReadyForDelivery,
            // ReadyForDelivery has no next stage on the board: a delivery
            // driver must be assigned from the Intake & Processing screen.
            _ => null
        };
    }
}
