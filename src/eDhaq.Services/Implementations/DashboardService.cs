using eDhaq.Common.Helpers;
using System.Globalization;
using eDhaq.Common.ViewModels;
using eDhaq.Data;
using eDhaq.Models.Enums;
using eDhaq.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace eDhaq.Services.Implementations;

public class DashboardService : IDashboardService
{
    /// <summary>Days and months follow local time in Somalia (UTC+3); timestamps are stored in UTC.</summary>
    private static readonly TimeSpan LocalOffset = SomaliaTime.Offset;

    private readonly AppDbContext _db;

    public DashboardService(AppDbContext db)
    {
        _db = db;
    }

    private static string MethodName(PaymentMethod method) => method switch
    {
        PaymentMethod.EVCPlus => "EVC Plus",
        PaymentMethod.EDahab => "eDahab",
        PaymentMethod.MasterCard => "Mastercard",
        _ => method.ToString()
    };

    public async Task<AdminDashboardViewModel> GetAdminDashboardAsync()
    {
        var today = SomaliaTime.Today;
        var firstDay = today.AddDays(-29);
        var firstMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-5);
        var since = (firstDay < firstMonth ? firstDay : firstMonth) - LocalOffset;
        var last30Days = firstDay - LocalOffset;

        // Revenue is counted on the day the money was collected.
        var payments = (await _db.Payments
                .Where(x => x.Status == PaymentStatus.Paid && x.PaidAt != null && x.PaidAt >= since)
                .Select(x => new { PaidAt = x.PaidAt!.Value, x.Amount, x.Method })
                .ToListAsync())
            .Select(x => new { Day = (x.PaidAt + LocalOffset).Date, x.Amount, x.Method })
            .ToList();

        var orderDays = (await _db.Orders
                .Where(x => x.CreatedAt >= since && x.Status != OrderStatus.Cancelled)
                .Select(x => x.CreatedAt)
                .ToListAsync())
            .Select(x => (x + LocalOffset).Date)
            .ToList();

        var statuses = await _db.Orders
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);
        int Count(OrderStatus from, OrderStatus to)
            => statuses.Where(x => x.Key >= from && x.Key <= to).Sum(x => x.Value);

        var steps = new List<DashboardBar>
        {
            new("New", Count(OrderStatus.OrderPlaced, OrderStatus.PickupScheduled)),
            new("Pickup", Count(OrderStatus.DriverAssigned, OrderStatus.ClothesPickedUp)),
            new("Laundry", Count(OrderStatus.LaundryReceived, OrderStatus.Packaging)),
            new("Ready", Count(OrderStatus.ReadyForDelivery, OrderStatus.ReadyForDelivery)),
            new("Delivery", Count(OrderStatus.OutForDelivery, OrderStatus.OutForDelivery)),
            new("Done", Count(OrderStatus.Delivered, OrderStatus.Completed) + statuses.GetValueOrDefault(OrderStatus.CustomerConfirmed)),
            new("Cancelled", statuses.GetValueOrDefault(OrderStatus.Cancelled))
        };

        var topServices = await _db.OrderItems
            .Where(x => x.Order.CreatedAt >= last30Days && x.Order.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.Service.Name)
            .Select(g => new { Name = g.Key, Pieces = g.Sum(x => x.Quantity) })
            .OrderByDescending(x => x.Pieces)
            .Take(5)
            .ToListAsync();

        var recent = await _db.Orders
            .OrderByDescending(x => x.CreatedAt)
            .Take(6)
            .Select(x => new
            {
                x.OrderNumber,
                x.Customer.User.FirstName,
                x.Customer.User.LastName,
                x.TotalAmount,
                x.PaymentStatus,
                x.Status,
                x.CreatedAt
            })
            .ToListAsync();

        var culture = CultureInfo.InvariantCulture;

        return new AdminDashboardViewModel
        {
            RevenueToday = payments.Where(x => x.Day == today).Sum(x => x.Amount),
            RevenueYesterday = payments.Where(x => x.Day == today.AddDays(-1)).Sum(x => x.Amount),
            OrdersToday = orderDays.Count(x => x == today),
            OrdersYesterday = orderDays.Count(x => x == today.AddDays(-1)),
            OpenOrders = (int)steps.Take(5).Sum(x => x.Value),
            TotalCustomers = await _db.Customers.CountAsync(),
            NewCustomers = await _db.Customers.CountAsync(x => x.CreatedAt >= last30Days),
            TotalDrivers = await _db.Drivers.CountAsync(),
            TotalStaff = await _db.Employees.CountAsync(),
            Daily = Enumerable.Range(0, 30)
                .Select(i => firstDay.AddDays(i))
                .Select(day => new DashboardPeriod(
                    day.ToString("d MMM", culture),
                    payments.Where(x => x.Day == day).Sum(x => x.Amount),
                    orderDays.Count(x => x == day)))
                .ToList(),
            Monthly = Enumerable.Range(0, 6)
                .Select(i => firstMonth.AddMonths(i))
                .Select(month => new DashboardPeriod(
                    month.ToString("MMM yyyy", culture),
                    payments.Where(x => x.Day >= month && x.Day < month.AddMonths(1)).Sum(x => x.Amount),
                    orderDays.Count(x => x >= month && x < month.AddMonths(1))))
                .ToList(),
            Steps = steps,
            // The usual methods always show, even at zero; cards only once they are used.
            PaymentMethods = Enum.GetValues<PaymentMethod>()
                .Select(m => new { Method = m, Total = payments.Where(x => x.Day >= firstDay && x.Method == m).Sum(x => x.Amount) })
                .Where(x => x.Total > 0 || x.Method <= PaymentMethod.Sahal)
                .OrderByDescending(x => x.Total)
                .Select(x => new DashboardBar(MethodName(x.Method), x.Total))
                .ToList(),
            TopServices = topServices.Select(x => new DashboardBar(x.Name, x.Pieces)).ToList(),
            RecentOrders = recent
                .Select(x => new DashboardOrder(
                    x.OrderNumber,
                    $"{x.FirstName} {x.LastName}".Trim(),
                    x.TotalAmount,
                    x.PaymentStatus == PaymentStatus.Paid,
                    x.Status,
                    x.CreatedAt))
                .ToList()
        };
    }
}
