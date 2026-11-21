import 'dart:convert';
import 'package:flutter/services.dart';

class DistrictOption {
  final String code;
  final String name;
  final String provinceCode;

  const DistrictOption({
    required this.code,
    required this.name,
    required this.provinceCode,
  });

  factory DistrictOption.fromJson(Map<String, dynamic> json) {
    return DistrictOption(
      code: (json['code'] ?? '').toString(),
      name: (json['name'] ?? '').toString(),
      provinceCode: (json['provinceCode'] ?? '').toString(),
    );
  }
}

class ProvinceOption {
  final String code;
  final String name;
  final bool isMajor;
  final List<DistrictOption> districts;

  const ProvinceOption({
    required this.code,
    required this.name,
    required this.isMajor,
    required this.districts,
  });

  factory ProvinceOption.fromJson(Map<String, dynamic> json) {
    final rawDistricts = json['districts'] as List<dynamic>? ?? const [];
    return ProvinceOption(
      code: (json['code'] ?? '').toString(),
      name: (json['name'] ?? '').toString(),
      isMajor: json['isMajor'] == true,
      districts: rawDistricts
          .map((e) => DistrictOption.fromJson(e as Map<String, dynamic>))
          .toList(),
    );
  }
}

class AdministrativeService {
  AdministrativeService._();
  static final AdministrativeService instance = AdministrativeService._();

  List<ProvinceOption>? _cached;
  Future<List<ProvinceOption>>? _loading;

  List<ProvinceOption> get cachedProvinces => _cached ?? const [];

  Future<List<ProvinceOption>> loadProvinces() async {
    if (_cached != null) return _cached!;
    if (_loading != null) return _loading!;
    _loading = _doLoad();
    try {
      _cached = await _loading!;
      return _cached!;
    } catch (_) {
      return const [];
    } finally {
      _loading = null;
    }
  }

  Future<List<ProvinceOption>> _doLoad() async {
    final raw = await rootBundle.loadString('assets/data/administrative.json');
    final list = jsonDecode(raw) as List<dynamic>;
    return list
        .map((e) => ProvinceOption.fromJson(e as Map<String, dynamic>))
        .toList();
  }

  ProvinceOption? getProvinceByCode(String? code) {
    if (code == null || code.isEmpty || code == 'all') return null;
    for (final p in cachedProvinces) {
      if (p.code == code) return p;
    }
    return null;
  }

  DistrictOption? getDistrictByCode(String? provinceCode, String? districtCode) {
    if (districtCode == null || districtCode.isEmpty) return null;
    final prov = getProvinceByCode(provinceCode);
    if (prov != null) {
      for (final d in prov.districts) {
        if (d.code == districtCode) return d;
      }
    }
    for (final p in cachedProvinces) {
      for (final d in p.districts) {
        if (d.code == districtCode) return d;
      }
    }
    return null;
  }

  static String cleanProvinceName(String? name) {
    if (name == null || name.trim().isEmpty) return '';
    return name
        .replaceFirst(RegExp(r'^(Thành phố|Tỉnh)\s+', caseSensitive: false), '')
        .trim();
  }

  static String cleanDistrictName(String? name) {
    if (name == null || name.trim().isEmpty) return '';
    return name
        .replaceFirst(
          RegExp(
            r'^(Quận|Huyện|Thị xã|Thành phố|Phường|Xã|Thị trấn|Đặc khu)\s+',
            caseSensitive: false,
          ),
          '',
        )
        .trim();
  }

  static String foldVi(String input) {
    if (input.isEmpty) return '';
    const vietnamese =
        'àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ'
        'ÀÁẠẢÃÂẦẤẬẨẪĂẰẮẶẲẴÈÉẸẺẼÊỀẾỆỂỄÌÍỊỈĨÒÓỌỎÕÔỒỐỘỔỖƠỜỚỢỞỠÙÚỤỦŨƯỪỨỰỬỮỲÝỴỶỸĐ';
    const ascii =
        'aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd'
        'AAAAAAAAAAAAAAAAAEEEEEEEEEEEIIIIIOOOOOOOOOOOOOOOOOUUUUUUUUUUUYYYYYD';
    final buf = StringBuffer();
    for (int i = 0; i < input.length; i++) {
      final ch = input[i];
      final idx = vietnamese.indexOf(ch);
      buf.write(idx >= 0 ? ascii[idx] : ch);
    }
    return buf.toString().toLowerCase().replaceAll(RegExp(r'\s+'), ' ').trim();
  }

  static bool matchesLocationFilter({
    required String? address,
    String? provinceName,
    String? districtName,
  }) {
    final cleanProv = cleanProvinceName(provinceName);
    final cleanDist = cleanDistrictName(districtName);
    if (cleanProv.isEmpty && cleanDist.isEmpty) return true;

    final addr = foldVi(address ?? '');
    if (addr.isEmpty) return false;

    if (cleanProv.isNotEmpty) {
      final prov = foldVi(cleanProv);
      final matchedProv = addr.contains(prov) ||
          (prov == 'ho chi minh' &&
              (addr.contains('tp hcm') ||
                  addr.contains('tp.hcm') ||
                  addr.contains('tphcm') ||
                  addr.contains('sai gon')));
      if (!matchedProv) return false;
    }

    if (cleanDist.isNotEmpty) {
      final dist = foldVi(cleanDist);
      final matchedDist = addr.contains(dist) ||
          ((dist.contains('-') || dist.contains('/')) &&
              dist
                  .split(RegExp(r'[-/]'))
                  .map((p) => p.trim())
                  .any((p) => p.length >= 3 && addr.contains(p)));
      if (!matchedDist) return false;
    }

    return true;
  }
}
