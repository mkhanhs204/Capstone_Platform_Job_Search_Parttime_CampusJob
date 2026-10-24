"""
Vietnamese Citizen Identification (CCCD) Validation Logic.
Cấu trúc 12 số CCCD chuẩn theo quy định Bộ Công An:
- 3 số đầu: Mã tỉnh/thành phố (001 - 096)
- 1 số tiếp theo: Giới tính & Thế kỷ sinh (0-9)
- 2 số tiếp theo: 2 số cuối của năm sinh
- 6 số cuối: Dãy số ngẫu nhiên
"""
import re
from typing import Optional, Tuple

PROVINCE_CODES = {
    "001": "Hà Nội", "002": "Hà Giang", "004": "Cao Bằng", "006": "Bắc Kạn", "008": "Tuyên Quang",
    "010": "Lào Cai", "011": "Điện Biên", "012": "Lai Châu", "014": "Sơn La", "015": "Yên Bái",
    "017": "Hòa Bình", "019": "Thái Nguyên", "020": "Lạng Sơn", "022": "Quảng Ninh", "024": "Bắc Giang",
    "025": "Phú Thọ", "026": "Vĩnh Phúc", "027": "Bắc Ninh", "030": "Hải Dương", "031": "Hải Phòng",
    "033": "Hưng Yên", "034": "Thái Bình", "035": "Hà Nam", "036": "Nam Định", "037": "Ninh Bình",
    "038": "Thanh Hóa", "040": "Nghệ An", "042": "Hà Tĩnh", "044": "Quảng Bình", "045": "Quảng Trị",
    "046": "Thừa Thiên Huế", "048": "Đà Nẵng", "049": "Quảng Nam", "051": "Quảng Ngãi", "052": "Bình Định",
    "054": "Phú Yên", "056": "Khánh Hòa", "058": "Ninh Thuận", "060": "Bình Thuận", "062": "Kon Tum",
    "064": "Gia Lai", "066": "Đắk Lắk", "067": "Đắk Nông", "068": "Lâm Đồng", "070": "Bình Phước",
    "072": "Tây Ninh", "074": "Bình Dương", "075": "Đồng Nai", "077": "Bà Rịa - Vũng Tàu", "079": "TP. Hồ Chí Minh",
    "080": "Long An", "082": "Tiền Giang", "083": "Bến Tre", "084": "Trà Vinh", "086": "Vĩnh Long",
    "087": "Đồng Tháp", "089": "An Giang", "091": "Kiên Giang", "092": "Cần Thơ", "093": "Hậu Giang",
    "094": "Sóc Trăng", "095": "Bạc Liêu", "096": "Cà Mau"
}

def validate_cccd_number(cccd: str, dob: Optional[str] = None, gender: Optional[str] = None) -> Tuple[bool, str]:
    """
    Validate cấu trúc số CCCD 12 số và đối chiếu với ngày sinh/giới tính nếu có.
    """
    if not cccd or not isinstance(cccd, str):
        return False, "Số CCCD trống."
        
    cccd = cccd.strip()
    if not re.match(r"^\d{12}$", cccd):
        return False, f"Số CCCD phải gồm đúng 12 chữ số, nhận được: {cccd}"
        
    province_code = cccd[0:3]
    if province_code not in PROVINCE_CODES:
        return False, f"Mã tỉnh {province_code} không hợp lệ trong danh mục Bộ Công An."
        
    century_gender_digit = int(cccd[3])
    year_digits = int(cccd[4:6])
    
    # Xác định thế kỷ và năm sinh từ số thứ 4
    if century_gender_digit in [0, 1]:
        birth_year = 1900 + year_digits
        expected_gender = "Nam" if century_gender_digit == 0 else "Nữ"
    elif century_gender_digit in [2, 3]:
        birth_year = 2000 + year_digits
        expected_gender = "Nam" if century_gender_digit == 2 else "Nữ"
    else:
        birth_year = 1900 + (century_gender_digit // 2) * 100 + year_digits
        expected_gender = "Nam" if century_gender_digit % 2 == 0 else "Nữ"
        
    # Đối chiếu ngày sinh nếu có (định dạng dd/mm/yyyy)
    if dob:
        dob_parts = re.findall(r"\b\d{4}\b", dob)
        if dob_parts:
            dob_year = int(dob_parts[-1])
            if dob_year != birth_year:
                return False, f"Năm sinh trên CCCD ({dob_year}) không khớp với số định danh ({birth_year})."
                
    # Đối chiếu giới tính nếu có
    if gender:
        gender_clean = gender.strip().lower()
        if expected_gender.lower() not in gender_clean and gender_clean not in expected_gender.lower():
            return False, f"Giới tính ({gender}) không khớp với số định danh ({expected_gender})."
            
    return True, f"Số CCCD hợp lệ (Nơi cấp: {PROVINCE_CODES[province_code]}, Năm sinh: {birth_year}, Giới tính: {expected_gender})"
