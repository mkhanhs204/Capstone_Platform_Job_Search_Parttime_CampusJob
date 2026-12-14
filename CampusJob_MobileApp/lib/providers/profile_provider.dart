import 'dart:io';
import 'dart:math';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/user_model.dart';

class ProfileProvider extends ChangeNotifier {
  ProfileProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _dio => _dioOverride ?? ApiClient().dio;

  JobSeekerProfileDto? _profile;
  List<ProfileSkillDto> _availableSkills = [];
  List<SeekerReviewDto> _reviews = [];
  SeekerReviewsSummaryDto _reviewsSummary = const SeekerReviewsSummaryDto();
  String _reviewStatusFilter = 'ALL';
  int _reviewsPage = 1;
  bool _hasMoreReviews = false;
  bool _isLoadingReviews = false;
  bool _isLoadingMoreReviews = false;
  Future<PublicProfilePreviewDto>? _previewRequest;
  int _profileRequest = 0;

  bool _isLoading = false;
  bool _isMutating = false;
  String? _errorMessage;
  int _sessionEpoch = 0;

  static final Random _secureRandom = Random.secure();

  /// Tạo khóa Idempotency-Key dạng UUID v4 cho các thao tác tạo Portfolio
  static String generateIdempotencyKey() {
    final bytes = List<int>.generate(16, (_) => _secureRandom.nextInt(256));
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;
    String hex(int b) => b.toRadixString(16).padLeft(2, '0');
    final h = bytes.map(hex).join();
    return '${h.substring(0, 8)}-${h.substring(8, 12)}-${h.substring(12, 16)}-${h.substring(16, 20)}-${h.substring(20)}';
  }

  JobSeekerProfileDto? get profile => _profile;
  List<ProfileSkillDto> get availableSkills => _availableSkills;
  List<SeekerReviewDto> get reviews => _reviews;
  SeekerReviewsSummaryDto get reviewsSummary => _reviewsSummary;
  String get reviewStatusFilter => _reviewStatusFilter;
  bool get hasMoreReviews => _hasMoreReviews;
  bool get isLoadingReviews => _isLoadingReviews;
  bool get isLoadingMoreReviews => _isLoadingMoreReviews;
  bool get isLoading => _isLoading;
  bool get isMutating => _isMutating;
  String? get errorMessage => _errorMessage;

  void clearState() {
    _sessionEpoch++;
    _profile = null;
    _availableSkills = [];
    _reviews = [];
    _reviewsSummary = const SeekerReviewsSummaryDto();
    _reviewStatusFilter = 'ALL';
    _reviewsPage = 1;
    _hasMoreReviews = false;
    _isLoadingReviews = false;
    _isLoadingMoreReviews = false;
    _previewRequest = null;
    _profileRequest++;
    _isLoading = false;
    _isMutating = false;
    _errorMessage = null;
    notifyListeners();
  }

  /// Lấy hồ sơ sinh viên (/api/job-seekers/me/profile)
  Future<void> fetchProfile() async {
    final request = ++_profileRequest;
    _previewRequest = null;
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.get(ApiEndpoints.profileWorkspace);
      if (request != _profileRequest) return;
      if (response.statusCode == 200 && response.data != null) {
        _profile = JobSeekerProfileDto.fromJson(
          response.data as Map<String, dynamic>,
        );
      }
      await fetchSkillOptions();
    } catch (e) {
      if (request != _profileRequest) return;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (request == _profileRequest) {
        _isLoading = false;
        notifyListeners();
      }
    }
  }

  /// Lấy danh sách kỹ năng hệ thống
  Future<void> fetchSkillOptions() async {
    final epoch = _sessionEpoch;
    try {
      final response = await _dio.get(ApiEndpoints.profileSkillOptions);
      if (epoch != _sessionEpoch) return;
      if (response.statusCode == 200 && response.data is List<dynamic>) {
        _availableSkills = (response.data as List<dynamic>)
            .map((e) => ProfileSkillDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (_) {}
  }

  /// Cập nhật Giới thiệu bản thân
  Future<bool> updateSelfIntroduction(String selfIntroduction) async {
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      await _dio.put(
        ApiEndpoints.profileSelfIntroduction,
        data: {'selfIntroduction': selfIntroduction.trim()},
      );
      await fetchProfile();
      return true;
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  // The API accepts numeric enums; the workspace exposes their display keys.
  static int? _proficiencyCode(String? value) => switch (value) {
    null => null,
    'BEGINNER' => 0,
    'INTERMEDIATE' => 1,
    'ADVANCED' => 2,
    _ => throw ArgumentError.value(value, 'proficiencyLevel'),
  };

  static int _employmentCode(String value) => switch (value) {
    'FULL_TIME' => 0,
    'PART_TIME' => 1,
    'INTERNSHIP' => 2,
    'VOLUNTEER' => 3,
    'OTHER' => 4,
    _ => throw ArgumentError.value(value, 'employmentType'),
  };

  /// Cập nhật danh sách kỹ năng kèm trình độ (BEGINNER / INTERMEDIATE / ADVANCED)
  Future<bool> updateSkills(List<Map<String, dynamic>> skillsPayload) async {
    if (_isMutating) return false;
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      await _dio.put(
        ApiEndpoints.profileSkills,
        data: {
          'skills': [
            for (final skill in skillsPayload)
              {
                'skillId': skill['skillId'],
                'proficiencyLevel': _proficiencyCode(skill['proficiencyLevel']),
              },
          ],
        },
      );
      await fetchProfile();
      return true;
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Geocode địa chỉ text thành tọa độ qua TrackAsia (/api/locations/geocode)
  Future<({double latitude, double longitude, String formattedAddress})?>
  geocodeAddress(String address) async {
    try {
      final response = await _dio.post(
        ApiEndpoints.geocodeAddress,
        data: {'address': address.trim()},
      );
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        final lat = (data['latitude'] as num?)?.toDouble();
        final lng = (data['longitude'] as num?)?.toDouble();
        if (lat != null && lng != null) {
          return (
            latitude: lat,
            longitude: lng,
            formattedAddress: (data['formattedAddress'] ?? address.trim())
                .toString(),
          );
        }
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      notifyListeners();
    }
    return null;
  }

  /// Tra cứu địa chỉ ngược từ tọa độ (lat, lng) qua Backend Reverse Geocode API
  Future<String?> reverseGeocode(double latitude, double longitude) async {
    try {
      final response = await _dio.post(
        ApiEndpoints.reverseGeocode,
        data: {
          'latitude': latitude,
          'longitude': longitude,
        },
      );
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        final formatted = (data['formattedAddress'] as String?)?.trim();
        if (formatted != null && formatted.isNotEmpty) {
          return formatted;
        }
      }
    } catch (_) {}
    return null;
  }

  /// Cập nhật địa chỉ nơi ở + tọa độ GPS (/api/job-seekers/me/address)
  Future<bool> updateAddress({
    required String address,
    required double latitude,
    required double longitude,
  }) async {
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      await _dio.put(
        ApiEndpoints.profileAddress,
        data: {
          'address': address.trim(),
          'latitude': latitude,
          'longitude': longitude,
        },
      );
      await fetchProfile();
      return true;
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Cập nhật tổng hợp (giữ tương thích cho luồng đơn giản)
  Future<bool> updateProfile({
    String? displayName,
    String? address,
    String? selfIntroduction,
    double? latitude,
    double? longitude,
    List<int>? skillIds,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      if (displayName != null && displayName.trim().isNotEmpty) {
        String? existingPhone;
        String? existingDob;
        int? existingGenderInt;
        try {
          final currentRes = await _dio.get(ApiEndpoints.accountProfile);
          if (currentRes.statusCode == 200 &&
              currentRes.data is Map<String, dynamic>) {
            final current = UserAuthDto.fromJson(
              currentRes.data as Map<String, dynamic>,
            );
            existingPhone = current.phoneNumber;
            existingDob = current.dateOfBirth;
            existingGenderInt = genderToBackendInt(current.gender);
          }
        } catch (_) {}

        await _dio.put(
          ApiEndpoints.accountProfile,
          data: {
            'fullName': displayName.trim(),
            'phoneNumber': existingPhone,
            'dateOfBirth': existingDob,
            'gender': existingGenderInt,
          },
        );
      }

      if (address != null && address.trim().isNotEmpty) {
        await _dio.put(
          ApiEndpoints.profileAddress,
          data: {
            'address': address.trim(),
            'latitude': latitude ?? _profile?.latitude,
            'longitude': longitude ?? _profile?.longitude,
          },
        );
      }

      if (selfIntroduction != null) {
        await _dio.put(
          ApiEndpoints.profileSelfIntroduction,
          data: {'selfIntroduction': selfIntroduction.trim()},
        );
      }

      if (skillIds != null) {
        await _dio.put(
          ApiEndpoints.profileSkills,
          data: {
            'skills': skillIds
                .map(
                  (id) => {
                    'skillId': id,
                    'proficiencyLevel': _proficiencyCode(_profile?.skills
                        .where((s) => s.skillId == id)
                        .firstOrNull?.proficiencyLevel),
                  },
                )
                .toList(),
          },
        );
      }

      await fetchProfile();
      return true;
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
    return false;
  }

  static DioMediaType? _imageMediaTypeFor(String fileName) {
    final ext = fileName.contains('.')
        ? fileName.split('.').last.toLowerCase()
        : '';
    switch (ext) {
      case 'jpg':
      case 'jpeg':
        return DioMediaType('image', 'jpeg');
      case 'png':
        return DioMediaType('image', 'png');
      case 'webp':
        return DioMediaType('image', 'webp');
      default:
        return null;
    }
  }

  /// Tải ảnh đại diện lên /api/account/avatar (trường multipart "File")
  Future<bool> uploadAvatar(File imageFile) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final fileName = imageFile.path.split(Platform.pathSeparator).last;
      final mediaType = _imageMediaTypeFor(fileName);
      if (mediaType == null) {
        _errorMessage = 'Chỉ hỗ trợ ảnh JPG, PNG hoặc WEBP.';
        return false;
      }
      if (imageFile.existsSync() && imageFile.lengthSync() > 2 * 1024 * 1024) {
        _errorMessage = 'Ảnh đại diện vượt quá giới hạn 2 MB.';
        return false;
      }

      final formData = FormData.fromMap({
        'File': await MultipartFile.fromFile(
          imageFile.path,
          filename: fileName,
          contentType: mediaType,
        ),
      });

      final response = await _dio.post(
        ApiEndpoints.uploadAvatar,
        data: formData,
        options: Options(
          sendTimeout: const Duration(seconds: 30),
          receiveTimeout: const Duration(seconds: 30),
        ),
      );

      if (response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
    return false;
  }

  /// Upload CV PDF (tối đa 5MB) lên PUT /api/job-seekers/me/profile/cv
  Future<bool> uploadCv(String fileName, Uint8List bytes) async {
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final formData = FormData.fromMap({
        'File': MultipartFile.fromBytes(
          bytes,
          filename: fileName,
          contentType: DioMediaType('application', 'pdf'),
        ),
      });
      final response = await _dio.put(ApiEndpoints.profileCv, data: formData);
      if (response.statusCode == 200 || response.statusCode == 201) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Lấy signed URL xem/tải CV hiện tại
  Future<String?> getCvAccessUrl({bool download = false}) async {
    try {
      final response = await _dio.get(
        ApiEndpoints.profileCvAccess,
        queryParameters: {'download': download},
      );
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        return (data['accessUrl'] ?? data['url'])?.toString();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      notifyListeners();
    }
    return null;
  }

  /// Xóa CV PDF hiện tại
  Future<bool> deleteCv() async {
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final response = await _dio.delete(ApiEndpoints.profileCv);
      if (response.statusCode == 204 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Thêm kinh nghiệm làm việc
  Future<bool> createWorkExperience({
    required String role,
    required String organization,
    required String employmentType,
    required String startDate,
    String? endDate,
    required bool isCurrent,
    String? recurringShift,
    String? description,
  }) async {
    if (_isMutating) return false;
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final response = await _dio.post(
        ApiEndpoints.workExperiences,
        data: {
          'role': role.trim(),
          'organization': organization.trim(),
          'employmentType': _employmentCode(employmentType),
          'startDate': startDate,
          'endDate': isCurrent
              ? null
              : (endDate?.isEmpty == true ? null : endDate),
          'isCurrent': isCurrent,
          'recurringShift': recurringShift?.trim().isEmpty == true
              ? null
              : recurringShift?.trim(),
          'description': description?.trim().isEmpty == true
              ? null
              : description?.trim(),
        },
      );
      if (response.statusCode == 201 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Cập nhật kinh nghiệm làm việc (optimistic concurrency với version)
  Future<bool> updateWorkExperience({
    required int id,
    required String version,
    required String role,
    required String organization,
    required String employmentType,
    required String startDate,
    String? endDate,
    required bool isCurrent,
    String? recurringShift,
    String? description,
  }) async {
    if (_isMutating) return false;
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final response = await _dio.put(
        ApiEndpoints.workExperienceDetail(id),
        data: {
          'version': version,
          'role': role.trim(),
          'organization': organization.trim(),
          'employmentType': _employmentCode(employmentType),
          'startDate': startDate,
          'endDate': isCurrent
              ? null
              : (endDate?.isEmpty == true ? null : endDate),
          'isCurrent': isCurrent,
          'recurringShift': recurringShift?.trim().isEmpty == true
              ? null
              : recurringShift?.trim(),
          'description': description?.trim().isEmpty == true
              ? null
              : description?.trim(),
        },
      );
      if (response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Xóa kinh nghiệm làm việc
  Future<bool> deleteWorkExperience({
    required int id,
    required String version,
  }) async {
    if (_isMutating) return false;
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final response = await _dio.delete(
        ApiEndpoints.workExperienceDetail(id),
        queryParameters: {'version': version},
      );
      if (response.statusCode == 204 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Upload minh chứng cho kinh nghiệm làm việc
  Future<bool> uploadWorkExperienceEvidence({
    required int experienceId,
    required String version,
    required File file,
  }) async {
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final fileName = file.path.split(Platform.pathSeparator).last;
      final formData = FormData.fromMap({
        'Version': version,
        'File': await MultipartFile.fromFile(file.path, filename: fileName),
      });
      final response = await _dio.post(
        ApiEndpoints.workExperienceEvidence(experienceId),
        data: formData,
      );
      if (response.statusCode == 201 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  /// Lấy URL xem minh chứng kinh nghiệm
  Future<String?> getWorkExperienceEvidenceAccessUrl({
    required int experienceId,
    required int evidenceId,
  }) async {
    try {
      final response = await _dio.get(
        ApiEndpoints.workExperienceEvidenceAccess(experienceId, evidenceId),
      );
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        return (data['accessUrl'] ?? data['url'])?.toString();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      notifyListeners();
    }
    return null;
  }

  /// Thêm liên kết Portfolio ngoài
  Future<bool> addPortfolioLink({
    required String url,
    String? caption,
    String? idempotencyKey,
  }) async {
    final epoch = _sessionEpoch;
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final key = (idempotencyKey != null && idempotencyKey.trim().isNotEmpty)
          ? idempotencyKey.trim()
          : generateIdempotencyKey();
      final response = await _dio.post(
        ApiEndpoints.portfolioMediaLinks,
        data: {
          'url': url.trim(),
          'caption': caption?.trim().isEmpty == true ? null : caption?.trim(),
        },
        options: Options(headers: {'Idempotency-Key': key}),
      );
      if (epoch != _sessionEpoch) return false;
      if (response.statusCode == 201 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (epoch == _sessionEpoch) {
        _isMutating = false;
        notifyListeners();
      }
    }
    return false;
  }

  /// Upload ảnh/video Portfolio
  Future<bool> uploadPortfolioFile({
    required File file,
    required String mediaType, // IMAGE | VIDEO
    String? caption,
    String? idempotencyKey,
  }) async {
    final epoch = _sessionEpoch;
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final key = (idempotencyKey != null && idempotencyKey.trim().isNotEmpty)
          ? idempotencyKey.trim()
          : generateIdempotencyKey();
      final fileName = file.path.split(Platform.pathSeparator).last;
      final formData = FormData.fromMap({
        'MediaType': mediaType,
        'Caption': caption?.trim().isEmpty == true ? null : caption?.trim(),
        'File': await MultipartFile.fromFile(file.path, filename: fileName),
      });
      final response = await _dio.post(
        ApiEndpoints.portfolioMediaFiles,
        data: formData,
        options: Options(headers: {'Idempotency-Key': key}),
      );
      if (epoch != _sessionEpoch) return false;
      if (response.statusCode == 201 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (epoch == _sessionEpoch) {
        _isMutating = false;
        notifyListeners();
      }
    }
    return false;
  }

  /// Xóa mục Portfolio
  Future<bool> deletePortfolioMedia(int mediaId) async {
    _isMutating = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final response = await _dio.delete(
        ApiEndpoints.deletePortfolioMedia(mediaId),
      );
      if (response.statusCode == 204 || response.statusCode == 200) {
        await fetchProfile();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isMutating = false;
      notifyListeners();
    }
    return false;
  }

  // Reuse one request per workspace revision. A late response only completes
  // its own Future and cannot overwrite a newer preview or a different session.
  void invalidatePreview() {
    _previewRequest = null;
    notifyListeners();
  }

  Future<PublicProfilePreviewDto> fetchPublicPreview() {
    return _previewRequest ??= _loadPreview();
  }

  Future<PublicProfilePreviewDto> _loadPreview() async {
    final response = await _dio.get<Map<String, dynamic>>(
      ApiEndpoints.profilePreview,
    );
    if (response.statusCode != 200 || response.data == null) {
      throw const FormatException('Không tải được bản xem trước.');
    }
    return PublicProfilePreviewDto.fromJson(response.data!);
  }

  /// Tải các đánh giá từ Nhà tuyển dụng & chỉ số uy tín dành cho sinh viên hiện tại
  Future<void> fetchMyReviews([
    String? jobSeekerId,
    String? statusFilter,
    bool append = false,
  ]) async {
    final epoch = _sessionEpoch;
    final targetFilter = (statusFilter ?? _reviewStatusFilter).toUpperCase();
    final nextPage = append ? _reviewsPage + 1 : 1;

    if (append) {
      if (_isLoadingMoreReviews || !_hasMoreReviews) return;
      _isLoadingMoreReviews = true;
    } else {
      _reviewStatusFilter = targetFilter;
      _isLoadingReviews = true;
    }
    notifyListeners();

    try {
      final response = await _dio.get(
        ApiEndpoints.myReviews,
        queryParameters: {
          'pageNumber': nextPage,
          'pageSize': 20,
          'statusFilter': targetFilter,
        },
      );
      if (epoch != _sessionEpoch) return;
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        if (data['summary'] is Map<String, dynamic>) {
          _reviewsSummary = SeekerReviewsSummaryDto.fromJson(
            data['summary'] as Map<String, dynamic>,
          );
        }
        final items =
            (data['items'] ?? data['reviews'] ?? []) as List<dynamic>;
        final parsed = items
            .map((e) => SeekerReviewDto.fromJson(e as Map<String, dynamic>))
            .toList();
        if (append) {
          final seen = _reviews.map((r) => r.id).toSet();
          _reviews = [
            ..._reviews,
            ...parsed.where((r) => !seen.contains(r.id)),
          ];
        } else {
          _reviews = parsed;
        }
        _reviewsPage = nextPage;
        _hasMoreReviews = data['hasMore'] as bool? ?? false;
      }
    } catch (_) {
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoadingReviews = false;
        _isLoadingMoreReviews = false;
        notifyListeners();
      }
    }
  }
}
