import 'package:dio/dio.dart';
import '../../models/shift_pair_models.dart';
import '../constants/api_endpoints.dart';
import '../network/api_client.dart';

/// Ghép cặp ca. Không lời gọi nào ở đây đổi trạng thái đơn.
class ShiftPairApi {
  ShiftPairApi({Dio? dio}) : _dio = dio ?? ApiClient().dio;

  final Dio _dio;

  Future<void> create({
    required int primaryApplicationId,
    required int secondaryApplicationId,
    required int restMinutes,
    String? primaryLeaveAtLocal,
    String? secondaryLeaveAtLocal,
  }) async {
    await _dio.post<dynamic>(ApiEndpoints.shiftPairs, data: {
      'primaryApplicationId': primaryApplicationId,
      'secondaryApplicationId': secondaryApplicationId,
      'restMinutes': restMinutes,
      'primaryLeaveAtLocal': primaryLeaveAtLocal,
      'secondaryLeaveAtLocal': secondaryLeaveAtLocal,
    });
  }

  Future<OfferPairContextDto> getPairContext(int applicationId,
      {CancelToken? cancelToken}) async {
    final res = await _dio.get<dynamic>(
      ApiEndpoints.offerPairContext(applicationId),
      cancelToken: cancelToken,
    );
    return OfferPairContextDto.fromJson(
        (res.data as Map).cast<String, dynamic>());
  }

  Future<void> setReminder(int applicationId, bool enabled) async {
    await _dio.put<dynamic>(
      ApiEndpoints.offerReminder(applicationId),
      data: {'enabled': enabled},
    );
  }
}
