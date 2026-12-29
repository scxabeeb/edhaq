using eDhaq.Models.Entities;
using eDhaq.Models.Enums;
using eDhaq.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace eDhaq.Web.Pages.Staff;

[Authorize(Roles = "Administrator,LaundryStaff")]
public class IndexModel : PageModel
{
    private static readonly OrderStatus[] ProcessingStages =
    [
        OrderStatus.LaundryReceived,
        OrderStatus.Sorting,
        OrderStatus.Washing,
        OrderStatus.DryCleaning,
        OrderStatus.Drying,
        OrderStatus.Ironing,
        OrderStatus.Folding,
        OrderStatus.Packaging
    ];

    private readonly IOrderRepository _orderRepository;
    private readonly Data.AppDbContext _db;

    public IndexModel(IOrderRepository orderRepository, Data.AppDbContext db)
    {
        _orderRepository = orderRepository;
        _db = db;
    }

    public int IncomingOrders { get; private set; }
    public int AwaitingIntake { get; private set; }
    public int InProcessing { get; private set; }
    public int ReadyForDelivery { get; private set; }
    public int NewBookings { get; private set; }
    public int PickupsPending { get; private set; }
    public int DeliveriesPending { get; private set; }
    public int DeliveriesCompletedToday { get; private set; }
    public decimal CollectedToday { get; private set; }
    public List<Order> NewOrders { get; private set; } = [];
    public Dictionary<OrderStatus, int> WorkflowStages { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var todayOrders = await _orderRepository.GetTodaysOrdersAsync();
        IncomingOrders = todayOrders.Count();

        var statuses = ProcessingStages
            .Concat([OrderStatus.ReadyForDelivery])
            .ToArray();

        var counts = await _db.Orders
            .Where(x => statuses.Contains(x.Status)
                || x.Status == OrderStatus.ClothesPickedUp
                || x.Status == OrderStatus.OrderPlaced)
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        AwaitingIntake = counts.GetValueOrDefault(OrderStatus.ClothesPickedUp);
        InProcessing = ProcessingStages.Sum(s => counts.GetValueOrDefault(s));
        ReadyForDelivery = counts.GetValueOrDefault(OrderStatus.ReadyForDelivery);

        NewBookings = counts.GetValueOrDefault(OrderStatus.OrderPlaced);

        var active = await _db.DriverAssignments
            .Where(x => (x.Status == DriverJobAction.Pending || x.Status == DriverJobAction.Accepted)
                        && x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.IsPickup)
            .Select(g => new { IsPickup = g.Key, Count = g.Count() })
            .ToListAsync();
        PickupsPending = active.FirstOrDefault(x => x.IsPickup)?.Count ?? 0;
        DeliveriesPending = active.FirstOrDefault(x => !x.IsPickup)?.Count ?? 0;

        // "Today" follows the laundry's local day (Somalia, UTC+3); timestamps are stored in UTC.
        var today = DateTime.UtcNow.AddHours(3).Date.AddHours(-3);
        DeliveriesCompletedToday = await _db.DriverAssignments
            .CountAsync(x => !x.IsPickup && x.Status == DriverJobAction.Completed && x.CompletedAt >= today);
        CollectedToday = await _db.Payments
            .Where(x => x.Status == PaymentStatus.Paid && x.PaidAt >= today)
            .SumAsync(x => x.Amount);

        NewOrders = await _db.Orders
            .Where(x => x.Status == OrderStatus.OrderPlaced)
            .Include(x => x.Customer).ThenInclude(x => x.User)
            .Include(x => x.Items)
            .OrderByDescending(x => x.CreatedAt)
            .Take(30)
            .ToListAsync();

        WorkflowStages = statuses.ToDictionary(s => s, s => counts.GetValueOrDefault(s));
    }
}
