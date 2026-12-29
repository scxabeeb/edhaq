import 'package:edhaq_mobile/core/data/models/order_models.dart';
import 'package:edhaq_mobile/core/data/models/order_progress.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('progress never moves back through the order lifecycle', () {
    const lifecycle = [
      OrderStatus.orderPlaced,
      OrderStatus.pickupScheduled,
      OrderStatus.driverAssigned,
      OrderStatus.driverOnTheWay,
      OrderStatus.clothesPickedUp,
      OrderStatus.laundryReceived,
      OrderStatus.sorting,
      OrderStatus.washing,
      OrderStatus.dryCleaning,
      OrderStatus.drying,
      OrderStatus.ironing,
      OrderStatus.folding,
      OrderStatus.packaging,
      OrderStatus.readyForDelivery,
      OrderStatus.outForDelivery,
      OrderStatus.delivered,
      OrderStatus.customerConfirmed,
      OrderStatus.completed,
    ];

    var previous = -1;
    for (final status in lifecycle) {
      final index = OrderProgress.indexOf(status);
      expect(index, greaterThanOrEqualTo(previous), reason: '$status');
      previous = index;
    }
    expect(previous, OrderProgress.steps.length - 1);
  });

  test('laundry received comes after clothes picked up', () {
    expect(
      OrderProgress.indexOf(OrderStatus.laundryReceived),
      OrderProgress.indexOf(OrderStatus.clothesPickedUp) + 1,
    );
  });

  test('cancelled orders have no current step', () {
    expect(OrderProgress.indexOf(OrderStatus.cancelled), -1);
  });
}
