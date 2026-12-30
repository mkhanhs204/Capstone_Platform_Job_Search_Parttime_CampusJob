import 'dart:async';
import 'package:flutter/material.dart';
import '../../models/journey_models.dart';
import '../../providers/job_map_discovery_provider.dart';

/// Gõ tên trường rồi chọn một gợi ý. Đang gõ dở thì chưa đổi gì: chỉ lúc chọn
/// mới có điểm đi.
class SchoolSearchField extends StatefulWidget {
  const SchoolSearchField({
    super.key,
    required this.provider,
    required this.selectedLabel,
    required this.onSelected,
    this.fieldKey = const Key('journey-origin-school'),
  });

  final JobMapDiscoveryProvider provider;

  /// Tên trường đang dùng; null khi chưa chọn.
  final String? selectedLabel;
  final ValueChanged<JourneyOriginDraft> onSelected;
  final Key fieldKey;

  @override
  State<SchoolSearchField> createState() => _SchoolSearchFieldState();
}

class _SchoolSearchFieldState extends State<SchoolSearchField> {
  late final TextEditingController _text =
      TextEditingController(text: widget.selectedLabel ?? '');
  final FocusNode _focus = FocusNode();
  Timer? _debounce;
  StreamSubscription<List<SchoolSuggestion>>? _search;
  List<SchoolSuggestion> _items = const [];
  bool _open = false;
  bool _loading = false;

  @override
  void initState() {
    super.initState();
    _focus.addListener(_onFocus);
  }

  @override
  void didUpdateWidget(covariant SchoolSearchField oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.selectedLabel != widget.selectedLabel) {
      _text.text = widget.selectedLabel ?? '';
    }
  }

  @override
  void dispose() {
    _cancel();
    _focus.dispose();
    _text.dispose();
    super.dispose();
  }

  void _cancel() {
    _debounce?.cancel();
    // Bỏ lượt cũ để phản hồi về muộn không ghi đè chữ mới.
    _search?.cancel();
    _search = null;
  }

  // Rời ô mà chưa chọn thì trả lại trường đang dùng.
  void _onFocus() {
    if (_focus.hasFocus || !mounted) return;
    _cancel();
    setState(() {
      _open = false;
      _loading = false;
      _text.text = widget.selectedLabel ?? '';
    });
  }

  void _onChanged(String value) {
    _cancel();
    final query = value.trim();
    setState(() {
      _items = const [];
      _open = query.length >= 2;
      _loading = _open;
    });
    if (query.length < 2) return;
    _debounce = Timer(const Duration(milliseconds: 250), () {
      _search = widget.provider.searchSchools(query).listen(
        (items) {
          if (mounted) setState(() => _items = items);
        },
        onDone: () {
          if (mounted) setState(() => _loading = false);
        },
      );
    });
  }

  void _choose(SchoolSuggestion item) {
    _cancel();
    _text.text = item.school.label;
    setState(() {
      _open = false;
      _loading = false;
    });
    _focus.unfocus();
    widget.onSelected(item.school);
  }

  @override
  Widget build(BuildContext context) {
    const note = TextStyle(fontSize: 12, color: Color(0xFF64748B));
    const border = OutlineInputBorder(
      borderRadius: BorderRadius.all(Radius.circular(12)),
      borderSide: BorderSide(color: Color(0xFFE2E8F0)),
    );
    return TextFieldTapRegion(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextField(
            key: widget.fieldKey,
            controller: _text,
            focusNode: _focus,
            onChanged: _onChanged,
            onTap: () => _text.selection = TextSelection(
                baseOffset: 0, extentOffset: _text.text.length),
            textInputAction: TextInputAction.search,
            style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
            decoration: const InputDecoration(
              isDense: true,
              filled: true,
              fillColor: Color(0xFFF8FAFC),
              hintText: 'Gõ tên trường…',
              prefixIcon: Icon(Icons.search_rounded, size: 18),
              border: border,
              enabledBorder: border,
            ),
          ),
          if (_open) ...[
            for (var i = 0; i < _items.length; i++)
              ListTile(
                key: Key('school-option-$i'),
                dense: true,
                visualDensity: VisualDensity.compact,
                title: Text(_items[i].school.label,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(
                        fontSize: 13, fontWeight: FontWeight.w700)),
                subtitle: Text(_items[i].detail,
                    maxLines: 1, overflow: TextOverflow.ellipsis, style: note),
                onTap: () => _choose(_items[i]),
              ),
            if (_loading)
              const Padding(
                padding: EdgeInsets.all(8),
                child: Text('Đang tìm…', style: note),
              )
            else if (_items.isEmpty)
              const Padding(
                padding: EdgeInsets.all(8),
                child: Text('Không thấy trường? Chấm trên bản đồ.', style: note),
              ),
          ],
        ],
      ),
    );
  }
}
