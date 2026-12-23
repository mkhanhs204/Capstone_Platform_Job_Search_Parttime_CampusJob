/// Shared by foreground FCM, SignalR and polling for exactly one login.
class NotificationSession {
  NotificationSession(this.owner);
  final String owner;
  final _shown = <String>{};
  final _pending = <String>{};
  bool _active = true;

  bool accepts(Object? recipient) =>
      _active && (recipient == null || recipient.toString() == owner);

  void close() {
    _active = false;
    _shown.clear();
    _pending.clear();
  }

  static String? identity(Object? id, Object? eventId) {
    final number = int.tryParse(id?.toString() ?? '');
    if (number != null && number > 0) return 'notif:$number';
    final event = eventId?.toString().trim() ?? '';
    if (event.isEmpty) return null;
    final match = RegExp(r'^notification:([1-9][0-9]*)$').firstMatch(event);
    return match == null ? 'event:$event' : 'notif:${match[1]}';
  }

  Future<void> display({
    required Object? id,
    Object? eventId,
    Object? recipient,
    required Future<void> Function() show,
  }) async {
    if (!accepts(recipient)) return;
    final key = identity(id, eventId);
    if (key == null || _shown.contains(key) || !_pending.add(key)) return;
    try {
      await show();
      if (!_active) return;
      _shown.add(key);
      if (_shown.length > 500) _shown.remove(_shown.first);
    } finally {
      // A failed platform call must not permanently consume the identity.
      _pending.remove(key);
    }
  }
}
