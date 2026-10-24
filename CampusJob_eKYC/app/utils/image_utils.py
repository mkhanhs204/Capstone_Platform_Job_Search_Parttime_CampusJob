import cv2
import numpy as np
from PIL import Image
import io
from typing import Tuple, Optional

def bytes_to_cv2(image_bytes: bytes) -> np.ndarray:
    """Chuyển đổi mảng bytes thành ảnh OpenCV (BGR format)."""
    nparr = np.frombuffer(image_bytes, np.uint8)
    img = cv2.imdecode(nparr, cv2.IMREAD_COLOR)
    if img is None:
        raise ValueError("Không thể giải mã dữ liệu ảnh. Vui lòng kiểm tra định dạng ảnh (JPG/PNG).")
    return img

def cv2_to_bytes(img: np.ndarray, format: str = ".jpg") -> bytes:
    """Chuyển đổi ảnh OpenCV thành bytes."""
    success, encoded_img = cv2.imencode(format, img)
    if not success:
        raise ValueError("Không thể mã hóa ảnh sang bytes.")
    return encoded_img.tobytes()

def bytes_to_pil(image_bytes: bytes) -> Image.Image:
    """Chuyển đổi mảng bytes thành ảnh PIL (RGB format)."""
    return Image.open(io.BytesIO(image_bytes)).convert("RGB")

def cv2_to_pil(img: np.ndarray) -> Image.Image:
    """Chuyển đổi OpenCV (BGR) thành PIL Image (RGB)."""
    rgb = cv2.cvtColor(img, cv2.COLOR_BGR2RGB)
    return Image.fromarray(rgb)

def pil_to_cv2(pil_img: Image.Image) -> np.ndarray:
    """Chuyển đổi PIL Image (RGB) thành OpenCV (BGR)."""
    return cv2.cvtColor(np.array(pil_img), cv2.COLOR_RGB2BGR)

def auto_rotate_and_enhance(img: np.ndarray) -> np.ndarray:
    """
    Tự động chuẩn hóa ảnh thẻ CCCD:
    - Nếu ảnh chụp dọc (chiều cao > chiều rộng), tự động xoay ngang 90 độ.
    - Cân bằng sáng cơ bản bằng CLAHE để tăng độ nét chữ.
    """
    h, w = img.shape[:2]
    # Thẻ CCCD chuẩn luôn có tỉ lệ ngang (chiều rộng > chiều cao)
    if h > w:
        img = cv2.rotate(img, cv2.ROTATE_90_CLOCKWISE)
        
    return img
