using eDhaq.Models.Enums;

namespace eDhaq.Common.ViewModels;

public class AdminDashboardViewModel
{
    public decimal RevenueToday { get; set; }
    public decimal RevenueYesterday { get; set; }
    public int OrdersToday { get; set; }
    public int OrdersYesterday { get; set; }
    public int OpenOrders { get; set; }
    public int TotalCustomers { get; set; }
    public int NewCustomers { get; set; }
    public int TotalDrivers { get; set; }
    public int TotalStaff { get; set; }

    /// <summary>The last 30 days, oldest first, including days with no activity.</summary>
    public List<DashboardPeriod> Daily { get; set; } = [];

    /// <summary>The last 6 months, oldest first, including empty months.</summary>
    public List<DashboardPeriod> Monthly { get; set; } = [];

    /// <summary>Where every order is now, in workflow order.</summary>
    public List<DashboardBar> Steps { get; set; } = [];
    public List<DashboardBar> PaymentMethods { get; set; } = [];
    public List<DashboardBar> TopServices { get; set; } = [];
    public List<DashboardOrder> RecentOrders { get; set; } = [];
}

public record DashboardPeriod(string Label, decimal Revenue, int Orders);

public record DashboardBar(string Label, decimal Value);

public record DashboardOrder(string OrderNumber, string Customer, decimal Total, bool IsPaid, OrderStatus Status, DateTime CreatedAt);
