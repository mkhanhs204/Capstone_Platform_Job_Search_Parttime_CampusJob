import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/user_model.dart';

class ProfileProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();

  JobSeekerProfileDto? _profile;
  final List<ProfileSkillDto> _availableSkills = [];

  bool _isLoading = false;
  bool _isUploadingEkyc = false;
  String? _errorMessage;

  JobSeekerProfileDto? get profile => _profile;
  List<ProfileSkillDto> get availableSkills => _availableSkills;
  bool get isLoading => _isLoading;
  bool get isUploadingEkyc => _isUploadingEkyc;
  String? get errorMessage => _errorMessage;

  // Lấy hồ sơ sinh viên
  Future<void> fetchProfile() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(ApiEndpoints.profileWorkspace);
      if (response.statusCode == 200 && response.data != null) {
        _profile = JobSeekerProfileDto.fromJson(response.data);
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  // Cập nhật thông tin hồ sơ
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
      final response = await _apiClient.dio.put(
        ApiEndpoints.profileWorkspace,
        data: {
          'displayName': displayName,
          'address': address,
          'selfIntroduction': selfIntroduction,
          'location': {
            'latitude': latitude ?? _profile?.latitude ?? 0.0,
            'longitude': longitude ?? _profile?.longitude ?? 0.0,
          },
          'skillIds': skillIds,
        },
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

  // Tải lên ảnh đại diện
  Future<bool> uploadAvatar(File imageFile) async {
    _isLoading = true;
    notifyListeners();

    try {
      final fileName = imageFile.path.split(Platform.pathSeparator).last;
      final formData = FormData.fromMap({
        'avatar': await MultipartFile.fromFile(
          imageFile.path,
          filename: fileName,
        ),
      });

      final response = await _apiClient.dio.post(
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

  // [Mobile-Only] Gửi hồ sơ eKYC chụp trực tiếp từ Camera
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

      final Map<String, dynamic> formMap = {
        'documentFront': await MultipartFile.fromFile(
          documentFront.path,
          filename: frontFileName,
        ),
        'selfie': await MultipartFile.fromFile(
          selfiePhoto.path,
          filename: selfieFileName,
        ),
      };

      if (documentBack != null) {
        final backFileName =
            documentBack.path.split(Platform.pathSeparator).last;
        formMap['documentBack'] = await MultipartFile.fromFile(
          documentBack.path,
          filename: backFileName,
        );
      }

      final formData = FormData.fromMap(formMap);
      final response = await _apiClient.dio.post(
        ApiEndpoints.ekycUpload,
        data: formData,
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        await fetchProfile();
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
