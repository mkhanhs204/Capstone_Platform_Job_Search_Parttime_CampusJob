import os
from pydantic_settings import BaseSettings, SettingsConfigDict

class Settings(BaseSettings):
    PROJECT_NAME: str = "CampusJob eKYC AI Service"
    VERSION: str = "1.0.0"
    API_V1_STR: str = "/api/v1"
    
    # Security: Secret token shared between C# Backend and FastAPI
    INTERNAL_SECRET_KEY: str = os.getenv("EKYC_INTERNAL_SECRET_KEY", "your-ekyc-internal-secret-key")
    
    # Face Matching Settings
    FACE_MODEL_NAME: str = "ArcFace"  # Options: ArcFace, Facenet512, VGG-Face
    FACE_DETECTOR_BACKEND: str = "retinaface"  # Options: retinaface, mediapipe, opencv
    FACE_DISTANCE_METRIC: str = "cosine"
    # Cosine distance threshold: <= 0.68 typically considered a match for ArcFace
    FACE_MATCH_THRESHOLD: float = 0.68
    
    # Privacy & Upload Limits (Zero-Retention In-Memory Policy)
    MAX_IMAGE_SIZE_MB: int = 10
    
    # Device
    USE_GPU: bool = True
    
    model_config = SettingsConfigDict(
        case_sensitive=True,
        env_file=".env",
        extra="ignore"
    )

settings = Settings()
