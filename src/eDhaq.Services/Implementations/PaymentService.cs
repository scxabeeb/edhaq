using eDhaq.Common.Helpers;
using eDhaq.Data;
using eDhaq.Models.Entities;
using eDhaq.Models.Enums;
using eDhaq.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace eDhaq.Services.Implementations;

public class PaymentService : IPaymentService
{
    private readonly AppDbContext _db;
    private readonly INotificationService _notificationService;

    public PaymentService(AppDbContext db, INotificationService notificationService)
    {
        _db = db;
        _notificationService = notificationService;
    }

    public async Task<List<Payment>> GetPaymentsAsync(PaymentStatus? status = null, DateTime? from = null, DateTime? to = null)
    {
        var query = _db.Payments
            .Include(x => x.Order)
                .ThenInclude(x => x.Customer)
                .ThenInclude(x => x.User)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (from.HasValue)
        {
            var start = SomaliaTime.DayStartUtc(from.Value);
            query = query.Where(x => x.CreatedAt >= start);
        }

        if (to.HasValue)
        {
            var end = SomaliaTime.DayEndUtc(to.Value);
            query = query.Where(x => x.CreatedAt < end);
        }

        return await query.OrderByDescending(x => x.CreatedAt).ToListAsync();
    }

    public async Task<Payment?> GetByOrderIdAsync(int orderId)
        => await _db.Payments
            .Include(x => x.Order)
                .ThenInclude(x => x.Customer)
                .ThenInclude(x => x.User)
            .FirstOrDefaultAsync(x => x.OrderId == orderId);

    public async Task<Payment> EnsurePaymentForOrderAsync(int orderId)
    {
        var existing = await GetByOrderIdAsync(orderId);
        if (existing is not null)
        {
            return existing;
        }

        var order = await _db.Orders.FirstOrDefaultAsync(x => x.Id == orderId)
            ?? throw new InvalidOperationException("Order not found.");

        var payment = new Payment
        {
            OrderId = orderId,
            Amount = order.TotalAmount,
            Method = order.PaymentMethod,
            Status = order.PaymentStatus,
            TransactionReference = $"TXN-{SomaliaTime.Now:yyyyMMddHHmmss}-{orderId}",
            Currency = "USD",
            CreatedAt = DateTime.UtcNow
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();
        return payment;
    }

    public async Task<bool> UpdatePaymentStatusAsync(int paymentId, PaymentStatus status, string? actorUserId = null, string? note = null)
    {
        var payment = await _db.Payments
            .Include(x => x.Order)
                .ThenInclude(x => x.Customer)
            .FirstOrDefaultAsync(x => x.Id == paymentId);

        if (payment is null)
        {
            return false;
        }

        payment.Status = status;
        payment.Order.PaymentStatus = status;
        if (status == PaymentStatus.Paid)
        {
            payment.PaidAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();

        var customer = await _db.Customers.FirstOrDefaultAsync(x => x.Id == payment.Order.CustomerId);
        if (customer is not null)
        {
            await _notificationService.CreateAsync(
                customer.UserId,
                "Payment Update",
                $"Payment for order {payment.Order.OrderNumber} is now {status}.",
                NotificationType.PaymentConfirmed,
                $"/Customer/Payments/Index?orderId={payment.OrderId}",
                payment.OrderId);
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "UpdatePaymentStatus",
            EntityName = nameof(Payment),
            EntityId = paymentId.ToString(),
            NewValues = $"Status={status}; Note={note}",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> UpdatePaymentMethodAsync(int paymentId, PaymentMethod method)
    {
        var payment = await _db.Payments.Include(x => x.Order).FirstOrDefaultAsync(x => x.Id == paymentId);
        if (payment is null)
        {
            return false;
        }

        payment.Method = method;
        payment.Order.PaymentMethod = method;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<Payment> RecordDriverCollectionAsync(int orderId, PaymentMethod method, string? transactionReference, string? driverUserId)
    {
        var order = await _db.Orders
            .Include(x => x.Customer)
            .FirstOrDefaultAsync(x => x.Id == orderId)
            ?? throw new InvalidOperationException("Order not found.");

        if (order.PaymentStatus == PaymentStatus.Paid)
        {
            throw new InvalidOperationException("Payment has already been collected for this order.");
        }

        var payment = await _db.Payments.FirstOrDefaultAsync(x => x.OrderId == orderId);
        if (payment is null)
        {
            payment = new Payment { OrderId = orderId, CreatedAt = DateTime.UtcNow };
            _db.Payments.Add(payment);
        }

        var reference = string.IsNullOrWhiteSpace(transactionReference)
            ? $"DRV-{order.OrderNumber}-{SomaliaTime.Now:yyyyMMddHHmmss}"
            : transactionReference.Trim();

        payment.TransactionReference = reference.Length > 50 ? reference[..50] : reference;
        payment.Method = method;
        payment.Status = PaymentStatus.Paid;
        payment.Amount = order.TotalAmount;
        payment.GatewayResponse = $"Collected by driver ({method})";
        payment.PaidAt = DateTime.UtcNow;

        order.PaymentMethod = method;
        order.PaymentStatus = PaymentStatus.Paid;
        order.UpdatedAt = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = driverUserId,
            Action = "DriverCollectedPayment",
            EntityName = nameof(Payment),
            EntityId = orderId.ToString(),
            NewValues = $"Method={method}; Amount={order.TotalAmount:0.00}; Reference={payment.TransactionReference}",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        await _notificationService.CreateAsync(
            order.Customer.UserId,
            "Payment received",
            $"Your driver collected ${order.TotalAmount:0.##} ({method}) for order {order.OrderNumber}. Thank you!",
            NotificationType.PaymentConfirmed,
            "/Customer/Payments/Index",
            order.Id);

        return payment;
    }
}
