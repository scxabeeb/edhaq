using eDhaq.Models.Enums;

namespace eDhaq.Web.Pages.Staff;

/// <summary>Labels, colours and time helpers shared by the laundry staff pages.</summary>
public static class StaffUi
{
    public static string Label(OrderStatus status) => status switch
    {
        OrderStatus.OrderPlaced => "New booking",
        OrderStatus.PickupScheduled => "Pickup scheduled",
        OrderStatus.DriverAssigned => "Driver assigned",
        OrderStatus.DriverOnTheWay => "Driver on the way",
        OrderStatus.ClothesPickedUp => "Picked up",
        OrderStatus.LaundryReceived => "Received",
        OrderStatus.DryCleaning => "Dry cleaning",
        OrderStatus.ReadyForDelivery => "Ready",
        OrderStatus.OutForDelivery => "Out for delivery",
        OrderStatus.CustomerConfirmed => "Confirmed",
        _ => status.ToString()
    };

    /// <summary>CSS tone: new, pickup, work, ready, delivery or idle.</summary>
    public static string Tone(OrderStatus status) => status switch
    {
        OrderStatus.OrderPlaced => "new",
        OrderStatus.PickupScheduled or OrderStatus.DriverAssigned
            or OrderStatus.DriverOnTheWay or OrderStatus.ClothesPickedUp => "pickup",
        OrderStatus.ReadyForDelivery => "ready",
        OrderStatus.OutForDelivery or OrderStatus.Delivered
            or OrderStatus.Completed or OrderStatus.CustomerConfirmed => "delivery",
        OrderStatus.Cancelled => "idle",
        _ => "work"
    };

    public static string Tone(DriverJobAction status) => status switch
    {
        DriverJobAction.Pending => "pickup",
        DriverJobAction.Accepted => "delivery",
        DriverJobAction.Completed => "ready",
        DriverJobAction.Rejected => "new",
        _ => "idle"
    };

    /// <summary>Database timestamps are UTC; the browser shows them in the user's own time zone.</summary>
    public static long UnixMs(DateTime utc)
        => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();

    /// <summary>Scheduled times are entered in local time, so they are shown as stored.</summary>
    public static string Scheduled(DateTime value)
        => value.Year > 2000 ? value.ToString("d MMM, HH:mm") : "Not scheduled";
}
