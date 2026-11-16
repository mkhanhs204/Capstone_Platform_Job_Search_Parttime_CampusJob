import 'dart:io';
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

  bool _isLoading = false;
  bool _isUploadingEkyc = false;
  String? _errorMessage;

  JobSeekerProfileDto? get profile => _profile;
  List<ProfileSkillDto> get availableSkills => _availableSkills;
  bool get isLoading => _isLoading;
  bool get isUploadingEkyc => _isUploadingEkyc;
  String? get errorMessage => _errorMessage;

  void clearState() {
    _profile = null;
    _availableSkills = [];
    _errorMessage = null;
    notifyListeners();
  }

  /// Lấy hồ sơ sinh viên (/api/job-seekers/me/profile)
  Future<void> fetchProfile() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.get(ApiEndpoints.profileWorkspace);
      if (response.statusCode == 200 && response.data != null) {
        _profile = JobSeekerProfileDto.fromJson(
          response.data as Map<String, dynamic>,
        );
      }
      await fetchSkillOptions();
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Lấy danh sách kỹ năng hệ thống
  Future<void> fetchSkillOptions() async {
    try {
      final response = await _dio.get(ApiEndpoints.profileSkillOptions);
      if (response.statusCode == 200 && response.data is List<dynamic>) {
        _availableSkills = (response.data as List<dynamic>)
            .map((e) => ProfileSkillDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (_) {}
  }

  /// Cập nhật hồ sơ sinh viên theo đúng API thật của Backend:
  /// - /account/profile (Họ tên, SĐT)
  /// - /job-seekers/me/address (Địa chỉ)
  /// - /job-seekers/me/profile/self-introduction (Giới thiệu)
  /// - /job-seekers/me/profile/skills (Kỹ năng nếu có)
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
        await _dio.put(
          ApiEndpoints.accountProfile,
          data: {
            'fullName': displayName.trim(),
            'phoneNumber': null,
            'dateOfBirth': null,
            'gender': null,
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
                .map((id) => {'skillId': id, 'proficiencyLevel': 'INTERMEDIATE'})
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

  /// Bật / tắt chế độ hiển thị công khai hồ sơ sinh viên
  Future<bool> toggleProfileVisibility(bool isPublic) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.put(
        ApiEndpoints.profileVisibility,
        data: {'profileVisibility': isPublic ? 'PUBLIC' : 'HIDDEN'},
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

  /// Tải ảnh đại diện lên /api/account/avatar (trường multipart "File")
  Future<bool> uploadAvatar(File imageFile) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final fileName = imageFile.path.split(Platform.pathSeparator).last;
      final formData = FormData.fromMap({
        'File': await MultipartFile.fromFile(
          imageFile.path,
          filename: fileName,
        ),
      });

      final response = await _dio.post(
        ApiEndpoints.uploadAvatar,
        data: formData,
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

  /// eKYC (chuyển sang RecruiterProvider hoặc dùng /recruiters/me/ekyc nếu là NTD)
  Future<bool> uploadEkyc({
    required File documentFront,
    File? documentBack,
    required File selfiePhoto,
  }) async {
    _isUploadingEkyc = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final frontFileName =
          documentFront.path.split(Platform.pathSeparator).last;
      final selfieFileName =
          selfiePhoto.path.split(Platform.pathSeparator).last;

      final formData = FormData.fromMap({
        'CardImage': await MultipartFile.fromFile(
          documentFront.path,
          filename: frontFileName,
        ),
        'SelfieImage': await MultipartFile.fromFile(
          selfiePhoto.path,
          filename: selfieFileName,
        ),
        'AgreePrivacyPolicy': true,
      });

      final response = await _dio.post(
        ApiEndpoints.recruiterEkyc,
        data: formData,
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        _isUploadingEkyc = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isUploadingEkyc = false;
    notifyListeners();
    return false;
  }
}
