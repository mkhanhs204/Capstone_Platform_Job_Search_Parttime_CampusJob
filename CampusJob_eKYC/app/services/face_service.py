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

    def match_faces(self, cccd_bytes: bytes, selfie_bytes: bytes) -> FaceMatchData:
        """
        So khớp khuôn mặt giữa ảnh thẻ CCCD và ảnh chụp Selfie.
        Sử dụng DeepFace để trích xuất đặc trưng và tính khoảng cách Cosine.
        """
        try:
            from deepface import DeepFace
            
            # Chuyển đổi bytes sang numpy ndarray
            img_cccd = bytes_to_cv2(cccd_bytes)
            img_selfie = bytes_to_cv2(selfie_bytes)

            # DeepFace verify
            result = DeepFace.verify(
                img1_path=img_cccd,
                img2_path=img_selfie,
                model_name=self.model_name,
                detector_backend=self.detector_backend,
                distance_metric=self.distance_metric,
                enforce_detection=False # Tránh crash nếu ảnh mờ/khuôn mặt nhỏ trên thẻ
            )

            distance = float(result.get("distance", 1.0))
            is_matched = bool(result.get("verified", distance <= self.threshold))
            
            # Tính phần trăm tương đồng trực quan (0% - 100%)
            # Khoảng cách cosine càng gần 0 -> Độ giống càng tiệm cận 100%
            similarity = max(0.0, min(100.0, round((1.0 - (distance / 1.5)) * 100.0, 2)))

            return FaceMatchData(
                is_matched=is_matched,
                similarity_score=similarity,
                distance=round(distance, 4),
                threshold=self.threshold,
                model_used=self.model_name
            )
        except Exception as e:
            # Fallback nếu DeepFace chưa tải xong hoặc model gặp lỗi ảnh
            print(f"[FaceService Fallback/Error]: {e}")
            return FaceMatchData(
                is_matched=False,
                similarity_score=0.0,
                distance=1.0,
                threshold=self.threshold,
                model_used=self.model_name
            )

face_service = FaceService()
