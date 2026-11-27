import 'dart:io' show Platform;
import 'package:firebase_auth/firebase_auth.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:flutter/foundation.dart';
import 'package:google_sign_in/google_sign_in.dart';

class FirebaseGoogleSignInOutcome {
  final String? firebaseIdToken;
  final bool cancelled;
  final String? errorMessage;

  const FirebaseGoogleSignInOutcome({
    this.firebaseIdToken,
    this.cancelled = false,
    this.errorMessage,
  });

  bool get isSuccess =>
      !cancelled && firebaseIdToken != null && firebaseIdToken!.isNotEmpty;
}

/// Service xử lý đăng nhập Google native bằng Google Sign-In + Firebase Auth
/// trên Android và iOS (không mở trình duyệt ngoài, hiển thị popup chọn tài khoản Google ngay trong app).
class FirebaseGoogleAuthService {
  FirebaseGoogleAuthService._();

  static final FirebaseGoogleAuthService instance =
      FirebaseGoogleAuthService._();

  /// Firebase Web OAuth Client ID (client_type = 3 trong android/app/google-services.json, project campusjob-44524).
  static const String firebaseWebClientId =
      '1031194896195-r9u25td4ng61cs0v3gboi42ttj3g6bnp.apps.googleusercontent.com';

  static bool get isSupportedPlatform =>
      !kIsWeb && (Platform.isAndroid || Platform.isIOS);

  bool _googleSignInInitialized = false;

  Future<void> _ensureInitialized() async {
    if (Firebase.apps.isEmpty) {
      await Firebase.initializeApp();
    }
    if (!_googleSignInInitialized) {
      await GoogleSignIn.instance.initialize(
        serverClientId: firebaseWebClientId,
      );
      _googleSignInInitialized = true;
    }
  }

  Future<FirebaseGoogleSignInOutcome> signInAndGetFirebaseIdToken() async {
    if (!isSupportedPlatform) {
      return const FirebaseGoogleSignInOutcome(
        errorMessage:
            'Đăng nhập Google native chỉ hỗ trợ trên thiết bị Android và iOS.',
      );
    }

    try {
      await _ensureInitialized();

      // Đăng xuất phiên Google cục bộ trước để luôn mở hộp thoại chọn tài khoản Google rõ ràng.
      try {
        await GoogleSignIn.instance.signOut();
      } catch (_) {}

      final account = await GoogleSignIn.instance.authenticate();
      final googleIdToken = account.authentication.idToken;
      if (googleIdToken == null || googleIdToken.isEmpty) {
        return const FirebaseGoogleSignInOutcome(
          errorMessage:
              'Không nhận được Google ID Token từ thiết bị. Vui lòng kiểm tra Google Play Services và cấu hình SHA-1 trên Firebase.',
        );
      }

      final credential = GoogleAuthProvider.credential(
        idToken: googleIdToken,
      );
      final userCredential =
          await FirebaseAuth.instance.signInWithCredential(credential);
      final firebaseIdToken = await userCredential.user?.getIdToken(true);
      if (firebaseIdToken == null || firebaseIdToken.isEmpty) {
        return const FirebaseGoogleSignInOutcome(
          errorMessage:
              'Không thể lấy mã xác thực từ Firebase. Vui lòng thử lại.',
        );
      }

      return FirebaseGoogleSignInOutcome(firebaseIdToken: firebaseIdToken);
    } on GoogleSignInException catch (e) {
      if (e.code == GoogleSignInExceptionCode.canceled ||
          e.code == GoogleSignInExceptionCode.interrupted) {
        return const FirebaseGoogleSignInOutcome(cancelled: true);
      }
      debugPrint(
        '[FirebaseGoogleAuthService] GoogleSignInException(${e.code}): ${e.description}',
      );
      if (e.code == GoogleSignInExceptionCode.unknownError) {
        // Fallback cho máy ảo / thiết bị có Google Play Services cũ (vd: GMS 23.18.18)
        // bị crash NullPointerException trong Android Credential Manager BeginGetGoogleIdOption.
        return _signInWithFirebaseProviderFallback();
      }
      if (e.code == GoogleSignInExceptionCode.clientConfigurationError ||
          e.code == GoogleSignInExceptionCode.providerConfigurationError) {
        return const FirebaseGoogleSignInOutcome(
          errorMessage:
              'Cấu hình đăng nhập Google trên thiết bị chưa hợp lệ (kiểm tra google-services.json, SHA-1 và Google Play Services).',
        );
      }
      return FirebaseGoogleSignInOutcome(
        errorMessage:
            'Không thể đăng nhập bằng Google (${e.code.name}). Vui lòng thử lại.',
      );
    } on FirebaseAuthException catch (e) {
      debugPrint(
        '[FirebaseGoogleAuthService] FirebaseAuthException(${e.code}): ${e.message}',
      );
      return FirebaseGoogleSignInOutcome(
        errorMessage: _mapFirebaseAuthError(e),
      );
    } catch (e) {
      debugPrint('[FirebaseGoogleAuthService] Unexpected error: $e');
      return const FirebaseGoogleSignInOutcome(
        errorMessage:
            'Không thể hoàn tất đăng nhập Google qua Firebase. Vui lòng kiểm tra kết nối mạng và thử lại.',
      );
    }
  }

  Future<FirebaseGoogleSignInOutcome> _signInWithFirebaseProviderFallback() async {
    try {
      final provider = GoogleAuthProvider()
        ..setCustomParameters({'prompt': 'select_account'});
      final userCredential =
          await FirebaseAuth.instance.signInWithProvider(provider);
      final firebaseIdToken = await userCredential.user?.getIdToken(true);
      if (firebaseIdToken == null || firebaseIdToken.isEmpty) {
        return const FirebaseGoogleSignInOutcome(
          errorMessage:
              'Không thể lấy mã xác thực từ Firebase. Vui lòng thử lại.',
        );
      }
      return FirebaseGoogleSignInOutcome(firebaseIdToken: firebaseIdToken);
    } on FirebaseAuthException catch (e) {
      if (e.code == 'web-context-canceled' || e.code == 'canceled') {
        return const FirebaseGoogleSignInOutcome(cancelled: true);
      }
      debugPrint(
        '[FirebaseGoogleAuthService] Provider fallback FirebaseAuthException(${e.code}): ${e.message}',
      );
      return FirebaseGoogleSignInOutcome(
        errorMessage: _mapFirebaseAuthError(e),
      );
    } catch (e) {
      debugPrint('[FirebaseGoogleAuthService] Provider fallback error: $e');
      return const FirebaseGoogleSignInOutcome(
        errorMessage:
            'Không thể hoàn tất đăng nhập Google qua Firebase. Vui lòng thử lại.',
      );
    }
  }

  Future<void> signOut() async {
    if (!isSupportedPlatform) return;
    try {
      if (Firebase.apps.isNotEmpty) {
        await FirebaseAuth.instance.signOut();
      }
    } catch (_) {}
    try {
      if (_googleSignInInitialized) {
        await GoogleSignIn.instance.signOut();
      }
    } catch (_) {}
  }

  String _mapFirebaseAuthError(FirebaseAuthException e) {
    switch (e.code) {
      case 'network-request-failed':
        return 'Không thể kết nối máy chủ Google/Firebase. Vui lòng kiểm tra Wi-Fi hoặc 4G.';
      case 'invalid-credential':
        return 'Thông tin xác thực Google không hợp lệ hoặc đã hết hạn. Vui lòng thử lại.';
      case 'user-disabled':
        return 'Tài khoản này đã bị vô hiệu hóa trên hệ thống xác thực.';
      case 'operation-not-allowed':
        return 'Đăng nhập bằng Google chưa được bật trên Firebase Console.';
      default:
        return 'Xác thực Firebase thất bại (${e.code}). Vui lòng thử lại.';
    }
  }
}
