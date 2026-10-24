import io
import pytest
from fastapi.testclient import TestClient
from PIL import Image
from app.main import app
from app.core.config import settings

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
    # Phải trả về 401 do thiếu header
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
