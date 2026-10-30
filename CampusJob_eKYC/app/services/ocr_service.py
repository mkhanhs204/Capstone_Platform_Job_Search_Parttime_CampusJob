import re
import cv2
import numpy as np
from typing import List, Dict, Any, Optional
from app.models.schemas import CccdOcrData
from app.utils.cccd_validator import (
    validate_cccd_number,
    mask_cccd_number,
    get_province_name,
    is_cccd_expired,
)
from app.utils.image_utils import auto_rotate_and_enhance, cv2_to_pil

class OcrService:
    def __init__(self):
        self._paddle_ocr = None
        self._viet_ocr = None
        self._is_initialized = False

    def _lazy_init(self):
        """Khởi tạo models khi có request đầu tiên để tối ưu thời gian khởi động app."""
        if not self._is_initialized:
            try:
                from paddleocr import PaddleOCR
                # PP-OCRv4 detection model
                self._paddle_ocr = PaddleOCR(use_angle_cls=True, lang="en", show_log=False)
            except Exception as e:
                print(f"[Warning] Không thể khởi tạo PaddleOCR: {e}")

            try:
                from vietocr.tool.predictor import Predictor
                from vietocr.tool.config import Cfg
                
                # Cấu hình VietOCR với vgg_seq2seq hoặc vgg_transformer
                config = Cfg.load_config_from_name('vgg_seq2seq')
                config['device'] = 'cuda:0' if self._check_cuda() else 'cpu'
                config['predictor']['beamsearch'] = False
                self._viet_ocr = Predictor(config)
            except Exception as e:
                print(f"[Warning] Không thể khởi tạo VietOCR: {e}")

            self._is_initialized = True

    def _check_cuda(self) -> bool:
        try:
            import torch
            return torch.cuda.is_available()
        except:
            return False

    def extract_cccd_info(self, image_bgr: np.ndarray) -> CccdOcrData:
        """
        Quy trình xử lý OCR thẻ CCCD:
        1. Chuẩn hóa góc quay ảnh.
        2. Dùng PaddleOCR phát hiện vị trí các dòng chữ (Text Detection).
        3. Dùng VietOCR nhận diện tiếng Việt (Text Recognition) trên từng dòng đã cắt.
        4. Dùng Regex & NLP Rules trích xuất ra các trường dữ liệu định dạng JSON.
        """
        self._lazy_init()
        processed_img = auto_rotate_and_enhance(image_bgr)
        h, w = processed_img.shape[:2]

        extracted_lines: List[str] = []

        if self._paddle_ocr:
            try:
                # PaddleOCR detection
                results = self._paddle_ocr.ocr(processed_img, rec=False)
                if results and results[0]:
                    # Sắp xếp các bounding box theo thứ tự từ trên xuống dưới
                    boxes = sorted(results[0], key=lambda box: min([pt[1] for pt in box]))
                    
                    for box in boxes:
                        # Cắt vùng ảnh chứa chữ
                        pts = np.array(box, dtype=np.int32)
                        rect = cv2.boundingRect(pts)
                        x, y, bw, bh = rect
                        # Đảm bảo box hợp lệ trong khung hình
                        x = max(0, x)
                        y = max(0, y)
                        bw = min(w - x, bw)
                        bh = min(h - y, bh)

                        if bw > 15 and bh > 8:
                            crop = processed_img[y:y+bh, x:x+bw]
                            if self._viet_ocr:
                                pil_crop = cv2_to_pil(crop)
                                text = self._viet_ocr.predict(pil_crop)
                            else:
                                text = ""
                                
                            if text and len(text.strip()) > 1:
                                extracted_lines.append(text.strip())
            except Exception as e:
                print(f"[OcrService Error]: {e}")

        # Sử dụng Regex để parse chuỗi văn bản nhận diện được
        return self._parse_fields_from_texts(extracted_lines)

    def _parse_fields_from_texts(self, lines: List[str]) -> CccdOcrData:
        # Không trả về raw_texts, place_of_origin, place_of_residence để tuân thủ Data Minimization (NĐ 13/2023/NĐ-CP)
        data = CccdOcrData(raw_texts=[], place_of_origin=None, place_of_residence=None)
        full_text = "\n".join(lines)

        # 1. Tìm số CCCD (12 chữ số liên tiếp)
        id_match = re.search(r"\b(\d{12})\b", full_text)
        if not id_match:
            # Thử tìm các chuỗi số có khoảng trắng ở giữa do OCR nhận nhầm
            id_match = re.search(r"\b(\d{3}\s?\d{3}\s?\d{6})\b", full_text)
            if id_match:
                data.id_number = id_match.group(1).replace(" ", "")
        else:
            data.id_number = id_match.group(1)

        # 2. Tìm ngày sinh (dd/mm/yyyy)
        dob_match = re.search(r"(\d{2}[/-]\d{2}[/-]\d{4})", full_text)
        if dob_match:
            data.date_of_birth = dob_match.group(1).replace("-", "/")

        # 3. Tìm giới tính (Nam / Nữ)
        if re.search(r"\b(Nam|Nữ)\b", full_text, re.IGNORECASE):
            gender_match = re.search(r"\b(Nam|Nữ)\b", full_text, re.IGNORECASE)
            if gender_match:
                data.gender = gender_match.group(1).capitalize()

        # 4. Tìm ngày hết hạn
        expiry_matches = re.findall(r"(\d{2}[/-]\d{2}[/-]\d{4})", full_text)
        if len(expiry_matches) >= 2:
            data.expiry_date = expiry_matches[-1].replace("-", "/")
        elif "không thời hạn" in full_text.lower():
            data.expiry_date = "Không thời hạn"

        # 5. Tìm Họ và tên (Dòng chữ in hoa sau 'Họ và tên / Full name')
        for i, line in enumerate(lines):
            line_clean = line.strip()
            # Tên người Việt thường in hoa toàn bộ: NGUYỄN VĂN A
            if line_clean.isupper() and len(line_clean.split()) >= 2 and not any(char.isdigit() for char in line_clean):
                if "VIỆT NAM" not in line_clean and "CỘNG HÒA" not in line_clean and "CĂN CƯỚC" not in line_clean:
                    data.full_name = line_clean
                    break

        # 6. Validate số CCCD logic, che số CCCD và kiểm tra hạn thẻ
        if data.id_number:
            is_valid, _ = validate_cccd_number(data.id_number, data.date_of_birth, data.gender)
            data.is_valid_id = is_valid
            data.id_number_masked = mask_cccd_number(data.id_number)
            data.province_name = get_province_name(data.id_number)

        data.is_expired = is_cccd_expired(data.expiry_date)

        return data

ocr_service = OcrService()
