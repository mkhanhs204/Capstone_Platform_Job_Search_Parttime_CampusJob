from fastapi import APIRouter, UploadFile, File, Depends, HTTPException, status
from starlette.concurrency import run_in_threadpool
from app.models.schemas import (
    OcrResponse, FaceMatchResponse, FullVerifyResponse, 
    FullVerifyData, HealthResponse
)
from app.services.ocr_service import ocr_service
from app.services.face_service import face_service
from app.core.security import verify_internal_secret
from app.utils.image_utils import bytes_to_cv2

router = APIRouter(prefix="/ekyc", tags=["eKYC Verification"])

@router.get("/health", response_model=HealthResponse)
async def health_check():
    """Kiểm tra tình trạng hoạt động của service eKYC và phần cứng GPU."""
    gpu_available = False
    device_name = None
    try:
        gpu_available = torch.cuda.is_available()
        if gpu_available:
            device_name = torch.cuda.get_device_name(0)
    except:
        pass
        
    return HealthResponse(
        status="healthy",
        version="1.0.0",
        gpu_available=gpu_available,
        device_name=device_name
    )

@router.post("/ocr", response_model=OcrResponse, dependencies=[Depends(verify_internal_secret)])
async def ocr_cccd(card_image: UploadFile = File(..., description="Ảnh mặt trước CCCD")):
    """
    Trích xuất toàn bộ thông tin từ mặt trước thẻ CCCD:
    - Bounding Box Detection (PaddleOCR)
    - Vietnamese Text Recognition (VietOCR)
    - Regex & Phân tích logic 12 số CCCD
    """
    if not card_image.content_type.startswith("image/"):
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Tệp tải lên phải là định dạng hình ảnh (JPG, PNG)."
        )

    image_bytes = await card_image.read()
    try:
        cv2_img = bytes_to_cv2(image_bytes)
        # Chạy tác vụ CPU/GPU-bound trong threadpool để tránh nghẽn Event Loop
        ocr_data = await run_in_threadpool(ocr_service.extract_cccd_info, cv2_img)
        
        return OcrResponse(
            success=True,
            message="Trích xuất thông tin CCCD thành công.",
            data=ocr_data
        )
    except Exception as e:
        return OcrResponse(
            success=False,
            message=f"Lỗi xử lý OCR: {str(e)}",
            data=None
        )

@router.post("/face-match", response_model=FaceMatchResponse, dependencies=[Depends(verify_internal_secret)])
async def face_match(
    card_image: UploadFile = File(..., description="Ảnh mặt trước CCCD"),
    selfie_image: UploadFile = File(..., description="Ảnh Selfie (đã qua bước liveness)")
):
    """
    So khớp khuôn mặt trên thẻ CCCD với ảnh Selfie:
    - Trích xuất đặc trưng bằng ArcFace / DeepFace
    - Tính khoảng cách Cosine Distance
    """
    for file in [card_image, selfie_image]:
        if not file.content_type.startswith("image/"):
            raise HTTPException(
                status_code=status.HTTP_400_BAD_REQUEST,
                detail=f"Tệp {file.filename} không phải là hình ảnh hợp lệ."
            )

    card_bytes = await card_image.read()
    selfie_bytes = await selfie_image.read()

    try:
        match_result = await run_in_threadpool(
            face_service.match_faces, 
            card_bytes, 
            selfie_bytes
        )
        return FaceMatchResponse(
            success=True,
            message="So khớp khuôn mặt hoàn tất.",
            data=match_result
        )
    except Exception as e:
        return FaceMatchResponse(
            success=False,
            message=f"Lỗi so khớp khuôn mặt: {str(e)}",
            data=None
        )

@router.post("/verify-full", response_model=FullVerifyResponse, dependencies=[Depends(verify_internal_secret)])
async def verify_full_ekyc(
    card_image: UploadFile = File(..., description="Ảnh mặt trước CCCD"),
    selfie_image: UploadFile = File(..., description="Ảnh Selfie")
):
    """
    Thực hiện quy trình eKYC toàn diện:
    1. Bóc tách thông tin CCCD (OCR)
    2. So khớp khuôn mặt (Face Matching)
    3. Kết luận định danh (is_verified = True khi khuôn mặt khớp và CCCD hợp lệ)
    """
    card_bytes = await card_image.read()
    selfie_bytes = await selfie_image.read()

    try:
        cv2_img = bytes_to_cv2(card_bytes)
        
        # 1. OCR
        ocr_data = await run_in_threadpool(ocr_service.extract_cccd_info, cv2_img)
        
        # 2. Face Matching
        face_data = await run_in_threadpool(face_service.match_faces, card_bytes, selfie_bytes)
        
        # 3. Kết luận
        # Điều kiện pass: Face match thành công và có số CCCD
        is_verified = face_data.is_matched and (ocr_data.id_number is not None)

        return FullVerifyResponse(
            success=True,
            message="Quy trình eKYC hoàn tất.",
            data=FullVerifyData(
                ocr=ocr_data,
                face_match=face_data,
                is_verified=is_verified
            )
        )
    except Exception as e:
        return FullVerifyResponse(
            success=False,
            message=f"Lỗi xử lý xác minh eKYC: {str(e)}",
            data=None
        )
