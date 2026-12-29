import 'order_models.dart';

/// The steps a customer sees on the order progress line, in order.
///
/// Kept in sync with the website's Track Order page
/// (`src/eDhaq.Web/Pages/Customer/Orders/Track.cshtml.cs`).
class OrderProgress {
  const OrderProgress._();

  static const steps = <OrderStatus>[
    OrderStatus.orderPlaced,
    OrderStatus.pickupScheduled,
    OrderStatus.driverAssigned,
    OrderStatus.driverOnTheWay,
    OrderStatus.clothesPickedUp,
    OrderStatus.laundryReceived,
    OrderStatus.washing,
    OrderStatus.drying,
    OrderStatus.ironing,
    OrderStatus.packaging,
    OrderStatus.readyForDelivery,
    OrderStatus.outForDelivery,
    OrderStatus.delivered,
    OrderStatus.completed,
  ];

  /// Index of the current step, or -1 when the order was cancelled.
  static int indexOf(OrderStatus status) {
    if (status == OrderStatus.cancelled) return -1;
    final step = switch (status) {
      OrderStatus.sorting => OrderStatus.laundryReceived,
      OrderStatus.dryCleaning => OrderStatus.washing,
      OrderStatus.folding => OrderStatus.ironing,
      OrderStatus.customerConfirmed => OrderStatus.completed,
      _ => status,
    };
    final index = steps.indexOf(step);
    return index < 0 ? 0 : index;
  }
}
