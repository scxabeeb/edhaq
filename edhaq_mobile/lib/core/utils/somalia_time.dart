/// Converts a server timestamp to East Africa Time (UTC+3), whatever the phone's zone.
///
/// Timestamps arrive in UTC. Scheduled times have no zone because they are
/// already Somalia time, so they are returned unchanged.
DateTime toSomaliaTime(DateTime date) =>
    date.isUtc ? date.add(const Duration(hours: 3)) : date;
