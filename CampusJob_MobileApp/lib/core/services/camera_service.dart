import 'dart:io';
import 'package:image_picker/image_picker.dart';

class CameraService {
  static final CameraService _instance = CameraService._internal();
  factory CameraService() => _instance;
  CameraService._internal();

  final ImagePicker _picker = ImagePicker();

  /// Chụp ảnh chân dung selfie trực tiếp từ Camera trước (Mobile-Only)
  Future<File?> takeSelfiePhoto() async {
    try {
      final XFile? image = await _picker.pickImage(
        source: ImageSource.camera,
        preferredCameraDevice: CameraDevice.front,
        maxWidth: 1200,
        maxHeight: 1200,
        imageQuality: 85,
      );
      if (image != null) {
        return File(image.path);
      }
      return null;
    } catch (_) {
      return null;
    }
  }

  /// Chụp ảnh thẻ sinh viên hoặc CCCD trực tiếp từ Camera sau (Mobile-Only)
  Future<File?> takeDocumentPhoto() async {
    try {
      final XFile? image = await _picker.pickImage(
        source: ImageSource.camera,
        preferredCameraDevice: CameraDevice.rear,
        maxWidth: 1600,
        maxHeight: 1200,
        imageQuality: 90,
      );
      if (image != null) {
        return File(image.path);
      }
      return null;
    } catch (_) {
      return null;
    }
  }

  /// Chọn ảnh từ thư viện thiết bị
  Future<File?> pickFromGallery() async {
    try {
      final XFile? image = await _picker.pickImage(
        source: ImageSource.gallery,
        maxWidth: 1600,
        maxHeight: 1600,
        imageQuality: 85,
      );
      if (image != null) {
        return File(image.path);
      }
      return null;
    } catch (_) {
      return null;
    }
  }
}
