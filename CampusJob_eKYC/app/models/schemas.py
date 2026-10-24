from typing import Optional
from pydantic import BaseModel, Field

class CccdOcrData(BaseModel):
    id_number: Optional[str] = Field(None, description="Số CCCD 12 số")
    full_name: Optional[str] = Field(None, description="Họ và tên")
    date_of_birth: Optional[str] = Field(None, description="Ngày sinh (dd/mm/yyyy)")
    gender: Optional[str] = Field(None, description="Giới tính (Nam / Nữ)")
    nationality: Optional[str] = Field("Việt Nam", description="Quốc tịch")
    place_of_origin: Optional[str] = Field(None, description="Quê quán")
    place_of_residence: Optional[str] = Field(None, description="Nơi thường trú")
    expiry_date: Optional[str] = Field(None, description="Có giá trị đến")
    is_valid_id: bool = Field(False, description="Số CCCD có đúng quy tắc logic quốc gia hay không")
    raw_texts: list[str] = Field(default_factory=list, description="Toàn bộ các dòng chữ quét được")

class OcrResponse(BaseModel):
    success: bool
    message: str
    data: Optional[CccdOcrData] = None

class FaceMatchData(BaseModel):
    is_matched: bool = Field(..., description="Có cùng là 1 người hay không")
    similarity_score: float = Field(..., description="Độ tương đồng (thang điểm 0% - 100%)")
    distance: float = Field(..., description="Khoảng cách cosine (càng nhỏ càng giống)")
    threshold: float = Field(..., description="Ngưỡng so sánh")
    model_used: str = Field(..., description="Tên model (vd: ArcFace)")

class FaceMatchResponse(BaseModel):
    success: bool
    message: str
    data: Optional[FaceMatchData] = None

class FullVerifyData(BaseModel):
    ocr: Optional[CccdOcrData] = None
    face_match: Optional[FaceMatchData] = None
    is_verified: bool = Field(..., description="Kết luận eKYC: True nếu cả OCR và Face Matching đều đạt chuẩn")

class FullVerifyResponse(BaseModel):
    success: bool
    message: str
    data: Optional[FullVerifyData] = None

class HealthResponse(BaseModel):
    status: str
    version: str
    gpu_available: bool
    device_name: Optional[str] = None
