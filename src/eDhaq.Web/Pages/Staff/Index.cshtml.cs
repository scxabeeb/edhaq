using eDhaq.Common.Helpers;
using System.Security.Claims;
using eDhaq.Common.Constants;
using eDhaq.Common.DTOs;
using eDhaq.Data;
using eDhaq.Models.Entities;
using eDhaq.Models.Enums;
using eDhaq.Services.Interfaces;
using eDhaq.Web.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using DriverEntity = eDhaq.Models.Entities.Driver;

namespace eDhaq.Web.Pages.Staff;

/// <summary>
/// The single laundry staff page. An order moves through six steps:
/// New, Pickup, Laundry, Ready, Delivery, Done.
/// </summary>
[Authorize(Roles = "Administrator,LaundryStaff")]
public class IndexModel : PageModel
{
    public const string New = "new";
    public const string Pickup = "pickup";
    public const string Laundry = "laundry";
    public const string Ready = "ready";
    public const string Delivery = "delivery";
    public const string Completed = "completed";

    private const int MaxRows = 200;

    private static readonly OrderStatus[] NewStatuses = [OrderStatus.OrderPlaced, OrderStatus.PickupScheduled];

    private static readonly OrderStatus[] PickupStatuses =
        [OrderStatus.DriverAssigned, OrderStatus.DriverOnTheWay, OrderStatus.ClothesPickedUp];

    public static readonly OrderStatus[] LaundryStages =
    [
        OrderStatus.LaundryReceived, OrderStatus.Sorting, OrderStatus.Washing, OrderStatus.DryCleaning,
        OrderStatus.Drying, OrderStatus.Ironing, OrderStatus.Folding, OrderStatus.Packaging
    ];

    private static readonly OrderStatus[] CompletedStatuses =
        [OrderStatus.Delivered, OrderStatus.CustomerConfirmed, OrderStatus.Completed];

    private static readonly Dictionary<OrderStatus, OrderStatus> NextStages = new()
    {
        [OrderStatus.LaundryReceived] = OrderStatus.Sorting,
        [OrderStatus.Sorting] = OrderStatus.Washing,
        [OrderStatus.Washing] = OrderStatus.Drying,
        [OrderStatus.DryCleaning] = OrderStatus.Drying,
        [OrderStatus.Drying] = OrderStatus.Ironing,
        [OrderStatus.Ironing] = OrderStatus.Folding,
        [OrderStatus.Folding] = OrderStatus.Packaging,
        [OrderStatus.Packaging] = OrderStatus.ReadyForDelivery
    };

    private readonly AppDbContext _db;
    private readonly IOrderService _orderService;
    private readonly INotificationService _notificationService;

    public IndexModel(AppDbContext db, IOrderService orderService, INotificationService notificationService)
    {
        _db = db;
        _orderService = orderService;
        _notificationService = notificationService;
    }

    [BindProperty(SupportsGet = true)]
    public string? Step { get; set; }

    /// <summary>Status chip inside a step, for example "waiting" or "Washing".</summary>
    [BindProperty(SupportsGet = true)]
    public string? Show { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    public record StepInfo(string Key, string Name, int Count, string Note);
    public record Chip(string? Key, string Label, int Count);

    public List<StepInfo> Steps { get; private set; } = [];
    public List<Chip> Chips { get; private set; } = [];
    public List<Order> Orders { get; private set; } = [];
    public List<SelectListItem> DriverOptions { get; private set; } = [];
    public List<SelectListItem> ServiceOptions { get; private set; } = [];
    public bool IsSearch => !string.IsNullOrWhiteSpace(Search);

    // ── Page ────────────────────────────────────────────────────────────────

    public async Task OnGetAsync()
    {
        if (Step is not (Pickup or Laundry or Ready or Delivery or Completed))
        {
            Step = New;
        }

        await LoadStepsAsync();
        await LoadOrdersAsync();
        await LoadOptionsAsync();
    }

    private async Task LoadStepsAsync()
    {
        var counts = await _db.Orders
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);
        int Sum(IEnumerable<OrderStatus> statuses) => statuses.Sum(s => counts.GetValueOrDefault(s));

        // An order can be "Ready" with a driver already assigned (from the admin app): that is step 5.
        var readyWithDriver = await _db.Orders.CountAsync(x => x.Status == OrderStatus.ReadyForDelivery
            && x.DriverAssignments.Any(a => !a.IsPickup
                && (a.Status == DriverJobAction.Pending || a.Status == DriverJobAction.Accepted)));

        // "Today" follows the laundry's local day (Somalia, UTC+3); timestamps are stored in UTC.
        var today = SomaliaTime.TodayStartUtc;
        var deliveredToday = await _db.DriverAssignments
            .CountAsync(x => !x.IsPickup && x.Status == DriverJobAction.Completed && x.CompletedAt >= today);
        var collectedToday = await _db.Payments
            .Where(x => x.Status == PaymentStatus.Paid && x.PaidAt >= today)
            .SumAsync(x => x.Amount);

        Steps =
        [
            new(New, "New", Sum(NewStatuses), "Assign pickup driver"),
            new(Pickup, "Pickup", Sum(PickupStatuses), "Driver collects clothes"),
            new(Laundry, "Laundry", Sum(LaundryStages), "Wash, iron and pack"),
            new(Ready, "Ready", counts.GetValueOrDefault(OrderStatus.ReadyForDelivery) - readyWithDriver, "Assign delivery driver"),
            new(Delivery, "Delivery", counts.GetValueOrDefault(OrderStatus.OutForDelivery) + readyWithDriver, "Driver delivers, collects money"),
            new(Completed, "Done", Sum(CompletedStatuses), $"Today: {deliveredToday} delivered, ${collectedToday:0.00}")
        ];
    }

    private async Task LoadOrdersAsync()
    {
        var query = _db.Orders
            .Include(x => x.Customer).ThenInclude(x => x.User)
            .Include(x => x.Items).ThenInclude(i => i.Service)
            .Include(x => x.DriverAssignments).ThenInclude(a => a.Driver).ThenInclude(d => d.User)
            .Include(x => x.PickupAddress)
            .Include(x => x.DeliveryAddress)
            .AsQueryable();

        if (IsSearch)
        {
            var search = Search!.Trim();
            query = query.Where(x => x.OrderNumber.Contains(search)
                                     || x.Customer.User.FirstName.Contains(search)
                                     || x.Customer.User.LastName.Contains(search)
                                     || x.Customer.User.PhoneNumber!.Contains(search)
                                     || x.Customer.User.Email!.Contains(search));
        }
        else
        {
            query = Step switch
            {
                Pickup => query.Where(x => PickupStatuses.Contains(x.Status)),
                Laundry => query.Where(x => LaundryStages.Contains(x.Status)),
                Ready or Delivery => query.Where(x => x.Status == OrderStatus.ReadyForDelivery || x.Status == OrderStatus.OutForDelivery),
                Completed => query.Where(x => CompletedStatuses.Contains(x.Status)),
                _ => query.Where(x => NewStatuses.Contains(x.Status))
            };
        }

        Orders = await query.OrderByDescending(x => x.CreatedAt).Take(MaxRows).ToListAsync();

        if (IsSearch)
        {
            return;
        }

        Orders = Orders.Where(x => StepOf(x) == Step).ToList();

        List<(string Key, string Label)> choices = Step switch
        {
            Pickup => [("waiting", "Waiting for driver"), ("accepted", "Driver accepted"), ("collected", "Collected")],
            Delivery => [("waiting", "Waiting for driver"), ("accepted", "Driver accepted")],
            Laundry => LaundryStages.Select(s => (s.ToString(), StaffUi.Label(s))).ToList(),
            _ => []
        };

        if (choices.Count > 0)
        {
            Chips = choices.Select(c => new Chip(c.Key, c.Label, Orders.Count(o => ShowKey(o) == c.Key))).ToList();
            Chips.Insert(0, new Chip(null, "All", Orders.Count));
            Show = choices.Any(c => c.Key == Show) ? Show : null;
            if (Show is not null)
            {
                Orders = Orders.Where(x => ShowKey(x) == Show).ToList();
            }
        }
    }

    // ── Helpers used by the view ────────────────────────────────────────────

    public static DriverAssignment? PickupJob(Order order) => LatestJob(order, true);
    public static DriverAssignment? DeliveryJob(Order order) => LatestJob(order, false);

    private static DriverAssignment? LatestJob(Order order, bool isPickup)
        => order.DriverAssignments.Where(x => x.IsPickup == isPickup).OrderByDescending(x => x.AssignedAt).FirstOrDefault();

    private static bool IsActive(DriverAssignment? job)
        => job?.Status is DriverJobAction.Pending or DriverJobAction.Accepted;

    public static string? StepOf(Order order)
    {
        if (NewStatuses.Contains(order.Status)) return New;
        if (PickupStatuses.Contains(order.Status)) return Pickup;
        if (LaundryStages.Contains(order.Status)) return Laundry;
        if (order.Status == OrderStatus.OutForDelivery) return Delivery;
        if (order.Status == OrderStatus.ReadyForDelivery) return IsActive(DeliveryJob(order)) ? Delivery : Ready;
        return CompletedStatuses.Contains(order.Status) ? Completed : null; // null = cancelled
    }

    private static string ShowKey(Order order)
    {
        if (LaundryStages.Contains(order.Status)) return order.Status.ToString();
        if (order.Status == OrderStatus.ClothesPickedUp) return "collected";
        var job = StepOf(order) == Pickup ? PickupJob(order) : DeliveryJob(order);
        return job?.Status == DriverJobAction.Accepted ? "accepted" : "waiting";
    }

    /// <summary>Plain-language status and its colour.</summary>
    public static (string Text, string Tone) StatusOf(Order order)
    {
        switch (StepOf(order))
        {
            case New:
                var days = (int)(DateTime.UtcNow - order.CreatedAt).TotalDays;
                return days < 1 ? ("New booking", "new") : ($"Waiting {days} {(days == 1 ? "day" : "days")}", "pickup");
            case Pickup:
            case Delivery:
                if (order.Status == OrderStatus.ClothesPickedUp) return ("Collected", "ready");
                return (StepOf(order) == Pickup ? PickupJob(order) : DeliveryJob(order))?.Status switch
                {
                    DriverJobAction.Accepted => order.Status == OrderStatus.DriverOnTheWay
                        ? ("Driver on the way", "delivery") : ("Driver accepted", "delivery"),
                    DriverJobAction.Rejected => ("Driver rejected", "new"),
                    DriverJobAction.Completed => ("Driver finished", "ready"),
                    _ => ("Waiting for driver", "pickup")
                };
            case Laundry:
                return (StaffUi.Label(order.Status), "work");
            case Ready:
                return ("Ready", "ready");
            case Completed:
                return (order.Status == OrderStatus.Delivered ? "Delivered" : "Completed", "ready");
            default:
                return (StaffUi.Label(order.Status), "idle");
        }
    }

    public static OrderStatus? NextStage(OrderStatus status)
        => NextStages.TryGetValue(status, out var next) ? next : null;

    // ── Actions ─────────────────────────────────────────────────────────────

    /// <summary>Step 1 and 4 (and "change driver" in 2 and 5). The order's step decides pickup or delivery.</summary>
    public async Task<IActionResult> OnPostAssignDriverAsync(int orderId, int driverId)
    {
        var order = await FindAsync(orderId);
        if (order is null) return Fail("Order was not found.");

        var step = StepOf(order);
        if (step is not (New or Pickup or Ready or Delivery) || order.Status == OrderStatus.ClothesPickedUp)
        {
            return Fail($"{order.OrderNumber} does not need a driver at this step.");
        }

        var driver = await _db.Drivers.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == driverId);
        if (driver is null) return Fail("Choose a driver first.");

        var isPickup = step is New or Pickup;
        var now = DateTime.UtcNow;
        var job = order.DriverAssignments.FirstOrDefault(x => x.IsPickup == isPickup && x.Status != DriverJobAction.Completed);
        if (job is null)
        {
            job = new DriverAssignment { OrderId = order.Id, IsPickup = isPickup };
            _db.DriverAssignments.Add(job);
        }

        job.DriverId = driver.Id;
        job.AssignedAt = now;
        job.AcceptedAt = null;
        job.Status = DriverJobAction.Pending;
        job.Notes = "Assigned by laundry staff";

        if (isPickup)
        {
            order.Status = OrderStatus.DriverAssigned;
        }
        else
        {
            ClosePickup(order, now);
            order.Status = OrderStatus.OutForDelivery;
        }

        order.UpdatedAt = now;
        await _db.SaveChangesAsync();

        var task = isPickup ? "pickup" : "delivery";
        await _notificationService.CreateAsync(
            driver.UserId,
            $"New {task} task",
            $"A new {task} task for order {order.OrderNumber} (${order.TotalAmount:0.##}) has been assigned to you. Open the app to accept it.",
            NotificationType.DriverAssigned,
            actionUrl: "/Driver/Assignments",
            orderId: order.Id);

        if (!isPickup)
        {
            await _orderService.NotifyCustomerPaymentRequiredAsync(order);
        }

        var name = $"{driver.User.FirstName} {driver.User.LastName}".Trim();
        return Done(isPickup
            ? $"{order.OrderNumber}: {name} will collect the clothes. The order is now in step 2, Pickup."
            : $"{order.OrderNumber}: {name} will deliver the order. It is now in step 5, Delivery.");
    }

    /// <summary>Step 2: the clothes have arrived at the laundry.</summary>
    public async Task<IActionResult> OnPostReceiveAsync(int orderId)
    {
        var order = await FindAsync(orderId);
        if (order is null) return Fail("Order was not found.");
        if (StepOf(order) != Pickup) return Fail($"{order.OrderNumber} is not in the pickup step any more.");

        if (!await SetStatusAsync(order.Id, OrderStatus.LaundryReceived, "Clothes received at the laundry."))
        {
            return Fail($"Could not receive {order.OrderNumber}. Refresh and try again.");
        }

        ClosePickup(order, DateTime.UtcNow);
        await _db.SaveChangesAsync();
        return Done($"{order.OrderNumber} received. It is now in step 3, Laundry.");
    }

    /// <summary>Step 3: move one order to the chosen laundry stage, or to Ready.</summary>
    public async Task<IActionResult> OnPostSetStageAsync(int orderId, OrderStatus stage)
    {
        var order = await FindAsync(orderId);
        if (order is null) return Fail("Order was not found.");
        if (StepOf(order) != Laundry || !(LaundryStages.Contains(stage) || stage == OrderStatus.ReadyForDelivery))
        {
            return Fail($"{order.OrderNumber} cannot be moved to that stage.");
        }

        if (!await SetStatusAsync(order.Id, stage, $"Moved to {StaffUi.Label(stage)} by laundry staff"))
        {
            return Fail($"Could not move {order.OrderNumber}. Refresh and try again.");
        }

        return Done(stage == OrderStatus.ReadyForDelivery
            ? $"{order.OrderNumber} is ready. It is now in step 4, Ready."
            : $"{order.OrderNumber} moved to {StaffUi.Label(stage)}.");
    }

    /// <summary>Step 3: move every selected order to its own next stage.</summary>
    public async Task<IActionResult> OnPostAdvanceSelectedAsync(List<int> selectedOrderIds)
    {
        if (selectedOrderIds.Count == 0) return Fail("Select at least one order.");

        var orders = await _db.Orders.Where(x => selectedOrderIds.Contains(x.Id)).ToListAsync();
        var moved = 0;
        foreach (var order in orders)
        {
            if (NextStage(order.Status) is { } next && await SetStatusAsync(order.Id, next, "Moved by laundry staff"))
            {
                moved++;
            }
        }

        return Done($"Moved {moved} of {selectedOrderIds.Count} selected orders to the next stage.");
    }

    public async Task<IActionResult> OnPostSchedulePickupAsync(int orderId, DateTime? pickupScheduledAt)
    {
        var order = await FindAsync(orderId);
        if (order is null) return Fail("Order was not found.");
        if (pickupScheduledAt is null) return Fail("Choose a pickup time.");

        order.PickupScheduledAt = pickupScheduledAt.Value;
        if (order.Status == OrderStatus.OrderPlaced) order.Status = OrderStatus.PickupScheduled;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Done($"{order.OrderNumber}: pickup time saved.");
    }

    public async Task<IActionResult> OnPostAssignServiceAsync(int orderId, int serviceId)
    {
        var order = await FindAsync(orderId);
        if (order is null) return Fail("Order was not found.");
        if (order.PaymentStatus == PaymentStatus.Paid) return Fail($"{order.OrderNumber} is already paid, so its price cannot change.");

        var service = await _db.LaundryServices.FirstOrDefaultAsync(x => x.Id == serviceId && x.IsActive);
        if (service is null) return Fail("Service was not found.");

        var item = order.Items.FirstOrDefault();
        if (item is null)
        {
            item = new OrderItem { OrderId = order.Id, Quantity = 1 };
            order.Items.Add(item);
        }

        item.ServiceId = service.Id;
        item.UnitPrice = service.PricePerPiece;
        item.TotalPrice = item.UnitPrice * item.Quantity;
        order.SubTotal = order.Items.Sum(x => x.TotalPrice);
        order.DeliveryFee = 0; // delivery fee removed
        order.TotalAmount = order.SubTotal - order.Discount;
        order.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Done($"{order.OrderNumber}: service changed to {service.Name}.");
    }

    // ── Private ─────────────────────────────────────────────────────────────

    private Task<Order?> FindAsync(int orderId)
        => _db.Orders.Include(x => x.DriverAssignments).Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == orderId);

    private Task<bool> SetStatusAsync(int orderId, OrderStatus status, string note)
        => _orderService.UpdateStatusAsync(
            new UpdateOrderStatusDto { OrderId = orderId, Status = status, Note = note },
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            User.Identity?.Name);

    /// <summary>
    /// Finishes the pickup when staff move the order on themselves. Without this the
    /// delivery driver is later blocked with "Pickup must be completed before delivery".
    /// </summary>
    private static void ClosePickup(Order order, DateTime now)
    {
        order.PickupActualAt ??= now;
        foreach (var job in order.DriverAssignments.Where(x => x.IsPickup && IsActive(x)))
        {
            job.Status = DriverJobAction.Completed;
            job.CompletedAt = now;
        }
    }

    private IActionResult Done(string message) => Back("SuccessMessage", message);
    private IActionResult Fail(string message) => Back("ErrorMessage", message);

    private IActionResult Back(string key, string message)
    {
        TempData[key] = message;
        return RedirectToPage(new { Step, Show, Search });
    }

    private async Task LoadOptionsAsync()
    {
        await EnsureDriverProfilesAsync();

        var drivers = await _db.Drivers.Include(x => x.User).ToListAsync();
        DriverOptions = drivers
            .OrderByDescending(x => x.IsAvailable)
            .ThenBy(x => x.User.FirstName)
            .Select(x => new SelectListItem(
                $"{x.User.FirstName} {x.User.LastName}".Trim() + (x.IsAvailable ? " (available)" : string.Empty),
                x.Id.ToString()))
            .ToList();

        ServiceOptions = await _db.GetServiceOptionsAsync();
    }

    /// <summary>Users given a driver role in the admin panel need a driver record before they can be assigned.</summary>
    private async Task EnsureDriverProfilesAsync()
    {
        var driverRoles = new[] { AppRoles.PickupDriver, AppRoles.DeliveryDriver };
        var existing = await _db.Drivers.Select(d => d.UserId).ToListAsync();

        var missing = await _db.Users
            .Join(_db.UserRoles, u => u.Id, ur => ur.UserId, (u, ur) => new { u, ur })
            .Join(_db.Roles, x => x.ur.RoleId, r => r.Id, (x, r) => new { x.u, RoleName = r.Name })
            .Where(x => driverRoles.Contains(x.RoleName!) && !existing.Contains(x.u.Id))
            .Select(x => x.u.Id)
            .Distinct()
            .ToListAsync();

        if (missing.Count == 0) return;

        foreach (var userId in missing)
        {
            _db.Drivers.Add(new DriverEntity { UserId = userId, Status = DriverStatus.Offline, CreatedAt = DateTime.UtcNow });
        }

        await _db.SaveChangesAsync();
    }
}
