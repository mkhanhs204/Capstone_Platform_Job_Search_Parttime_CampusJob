import io
from datetime import date
import pytest
from fastapi.testclient import TestClient
from PIL import Image
from app.main import app
from app.core.config import settings
from app.services.ocr_service import ocr_service
from app.utils.cccd_validator import (
    validate_cccd_number,
    mask_cccd_number,
    get_province_name,
    is_cccd_expired,
)

client = TestClient(app)

def create_dummy_image_bytes():
    """Tạo một file ảnh hợp lệ kích thước 100x100 trong bộ nhớ."""
    img = Image.new("RGB", (100, 100), color=(73, 109, 137))
    buf = io.BytesIO()
    img.save(buf, format="JPEG")
    return buf.getvalue()

def test_root():
    response = client.get("/")
    assert response.status_code == 200
    assert response.json()["status"] == "online"

def test_health_check():
    response = client.get("/api/v1/ekyc/health")
    assert response.status_code == 200
    data = response.json()
    assert data["status"] == "healthy"
    assert "version" in data

def test_unauthorized_access():
    """Kiểm tra chặn truy cập khi thiếu hoặc sai X-Internal-Secret."""
    dummy_img = create_dummy_image_bytes()
    response = client.post(
        "/api/v1/ekyc/ocr",
        files={"card_image": ("card.jpg", dummy_img, "image/jpeg")}
    )
    assert response.status_code == 401

def test_authorized_ocr_endpoint():
    """Kiểm tra gọi OCR hợp lệ với X-Internal-Secret header."""
    dummy_img = create_dummy_image_bytes()
    headers = {"X-Internal-Secret": settings.INTERNAL_SECRET_KEY}
    response = client.post(
        "/api/v1/ekyc/ocr",
        headers=headers,
        files={"card_image": ("card.jpg", dummy_img, "image/jpeg")}
    )
    assert response.status_code == 200
    res_data = response.json()
    assert res_data["success"] is True
    assert "data" in res_data
    # Đảm bảo không trả về dữ liệu nhạy cảm thừa (NĐ 13/2023/NĐ-CP)
    assert res_data["data"]["place_of_origin"] is None
    assert res_data["data"]["place_of_residence"] is None
    assert res_data["data"]["raw_texts"] == []

def test_cccd_mask_and_privacy_minimization():
    """Kiểm tra logic che số CCCD, mã tỉnh, hạn thẻ và lược bỏ dữ liệu nhạy cảm."""
    sample_lines = [
        "CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM",
        "CĂN CƯỚC CÔNG DÂN",
        "Số / No: 001202012345",
        "Họ và tên / Full name:",
        "BÙI DUY KHÁNH",
        "Ngày sinh / Date of birth: 15/08/2002",
        "Giới tính / Sex: Nam",
        "Quê quán: Cầu Giấy, Hà Nội",
        "Nơi thường trú: Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội",
        "Có giá trị đến: 15/08/2042"
    ]
    parsed = ocr_service._parse_fields_from_texts(sample_lines)
    assert parsed.id_number == "001202012345"
    assert parsed.id_number_masked == "001*****2345"
    assert parsed.full_name == "BÙI DUY KHÁNH"
    assert parsed.date_of_birth == "15/08/2002"
    assert parsed.gender == "Nam"
    assert parsed.province_name == "Hà Nội"
    assert parsed.is_valid_id is True
    assert parsed.is_expired is False
    # Đảm bảo địa chỉ chi tiết và raw_texts bị loại bỏ hoàn toàn
    assert parsed.place_of_origin is None
    assert parsed.place_of_residence is None
    assert parsed.raw_texts == []

def test_cccd_expiry_detection():
    assert is_cccd_expired("15/08/2020", reference_date=date(2026, 10, 25)) is True
    assert is_cccd_expired("15/08/2035", reference_date=date(2026, 10, 25)) is False
    assert is_cccd_expired("Không thời hạn", reference_date=date(2026, 10, 25)) is False
