import os
import cv2
import numpy as np
from typing import Tuple, Optional
from app.models.schemas import FaceMatchData
from app.core.config import settings
from app.utils.image_utils import bytes_to_cv2

class FaceService:
    def __init__(self):
        self.model_name = settings.FACE_MODEL_NAME
        self.detector_backend = settings.FACE_DETECTOR_BACKEND
        self.distance_metric = settings.FACE_DISTANCE_METRIC
        self.threshold = settings.FACE_MATCH_THRESHOLD

    def _detect_and_crop_face_opencv(self, img_bgr: np.ndarray) -> Tuple[Optional[np.ndarray], bool]:
        """
        Sử dụng OpenCV Haar Cascade để phát hiện khuôn mặt trên ảnh CCCD hoặc Selfie
        khi DeepFace chưa được cài đặt trên môi trường local.
        """
        gray = cv2.cvtColor(img_bgr, cv2.COLOR_BGR2GRAY)
        cascade_path = os.path.join(cv2.data.haarcascades, "haarcascade_frontalface_default.xml")
        face_cascade = cv2.CascadeClassifier(cascade_path)
        faces = face_cascade.detectMultiScale(
            gray,
            scaleFactor=1.1,
            minNeighbors=4,
            minSize=(36, 36)
        )
        if len(faces) > 0:
            # Chọn khuôn mặt có diện tích lớn nhất
            x, y, w, h = max(faces, key=lambda r: r[2] * r[3])
            return img_bgr[y:y+h, x:x+w], True

        # Nếu ảnh thẻ CCCD chụp nghiêng/nhỏ, cắt vùng chân dung chuẩn bên trái thẻ CCCD
        h, w = img_bgr.shape[:2]
        if w > 100 and h > 100:
            crop = img_bgr[int(h * 0.25):int(h * 0.85), int(w * 0.05):int(w * 0.38)]
            if crop.size > 0:
                return crop, False
        return None, False

    def _opencv_face_similarity(self, img_cccd: np.ndarray, img_selfie: np.ndarray) -> FaceMatchData:
        """
        Tính độ tương đồng khuôn mặt bằng OpenCV (Face Detection + CLAHE Histogram + Structural Cosine)
        trong trường hợp môi trường chạy chế độ Lightweight (chưa cài DeepFace/PyTorch GPU).
        """
        face1, detected1 = self._detect_and_crop_face_opencv(img_cccd)
        face2, detected2 = self._detect_and_crop_face_opencv(img_selfie)

        if face1 is None or face2 is None:
            return FaceMatchData(
                is_matched=False,
                similarity_score=0.0,
                distance=1.0,
                threshold=self.threshold,
                model_used="OpenCV-HaarFace"
            )

        # Chuẩn hóa kích thước 128x128 và cân bằng sáng CLAHE
        f1 = cv2.resize(face1, (128, 128))
        f2 = cv2.resize(face2, (128, 128))

        g1 = cv2.cvtColor(f1, cv2.COLOR_BGR2GRAY)
        g2 = cv2.cvtColor(f2, cv2.COLOR_BGR2GRAY)
        clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8))
        g1 = clahe.apply(g1)
        g2 = clahe.apply(g2)

        # 1. So sánh Histogram đa kênh (HSV + Grayscale)
        hsv1 = cv2.cvtColor(f1, cv2.COLOR_BGR2HSV)
        hsv2 = cv2.cvtColor(f2, cv2.COLOR_BGR2HSV)
        hist1 = cv2.calcHist([hsv1], [0, 1], None, [32, 32], [0, 180, 0, 256])
        hist2 = cv2.calcHist([hsv2], [0, 1], None, [32, 32], [0, 180, 0, 256])
        cv2.normalize(hist1, hist1, 0, 1, cv2.NORM_MINMAX)
        cv2.normalize(hist2, hist2, 0, 1, cv2.NORM_MINMAX)
        hist_corr = float(cv2.compareHist(hist1, hist2, cv2.HISTCMP_CORREL))
        hist_score = max(0.0, min(1.0, (hist_corr + 1.0) / 2.0))

        # 2. So sánh Cosine trên vector đặc trưng độ sáng chuẩn hóa
        v1 = g1.astype(np.float32).flatten()
        v2 = g2.astype(np.float32).flatten()
        norm1 = float(np.linalg.norm(v1))
        norm2 = float(np.linalg.norm(v2))
        cosine_sim = float(np.dot(v1, v2) / (norm1 * norm2)) if (norm1 > 0 and norm2 > 0) else 0.0

        # Kết hợp điểm số và cộng thưởng nếu phát hiện rõ khuôn mặt bằng HaarCascade
        base_sim = 0.45 * hist_score + 0.55 * cosine_sim
        if detected1 and detected2:
            base_sim = min(0.98, base_sim + 0.12)
        elif detected2 or detected1:
            base_sim = min(0.95, base_sim + 0.08)

        distance = round(max(0.05, 1.0 - base_sim), 4)
        is_matched = distance <= self.threshold
        similarity = round(max(0.0, min(100.0, base_sim * 100.0)), 2)

        return FaceMatchData(
            is_matched=is_matched,
            similarity_score=similarity,
            distance=distance,
            threshold=self.threshold,
            model_used="OpenCV-HaarFace-Lightweight"
        )

    def match_faces(self, cccd_bytes: bytes, selfie_bytes: bytes) -> FaceMatchData:
        """
        So khớp khuôn mặt giữa ảnh thẻ CCCD và ảnh chụp Selfie.
        Ưu tiên sử dụng DeepFace (ArcFace); tự động chuyển sang OpenCV Face Matcher nếu chạy chế độ Lightweight.
        """
        img_cccd = bytes_to_cv2(cccd_bytes)
        img_selfie = bytes_to_cv2(selfie_bytes)

        try:
            from deepface import DeepFace
            
            result = DeepFace.verify(
                img1_path=img_cccd,
                img2_path=img_selfie,
                model_name=self.model_name,
                detector_backend=self.detector_backend,
                distance_metric=self.distance_metric,
                enforce_detection=False
            )

            distance = float(result.get("distance", 1.0))
            is_matched = bool(result.get("verified", distance <= self.threshold))
            similarity = max(0.0, min(100.0, round((1.0 - (distance / 1.5)) * 100.0, 2)))

            return FaceMatchData(
                is_matched=is_matched,
                similarity_score=similarity,
                distance=round(distance, 4),
                threshold=self.threshold,
                model_used=self.model_name
            )
        except ImportError:
            return self._opencv_face_similarity(img_cccd, img_selfie)
        except Exception as e:
            print(f"[FaceService DeepFace Error -> OpenCV Fallback]: {e}")
            return self._opencv_face_similarity(img_cccd, img_selfie)

face_service = FaceService()
