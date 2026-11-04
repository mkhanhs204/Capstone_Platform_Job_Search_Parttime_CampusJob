# Sử dụng base image Python 3.11 slim
FROM python:3.11-slim

# Thiết lập biến môi trường Python
ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PYTHONPATH=/app \
    PORT=8001

# Cài đặt các gói hệ thống cần thiết cho OpenCV, kiểm tra sức khỏe và xử lý hình ảnh
RUN apt-get update && apt-get install -y --no-install-recommends \
    curl \
    libgl1 \
    libglib2.0-0 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app

# Copy requirements và cài đặt dependencies
COPY requirements.txt .
RUN pip install --no-cache-dir --upgrade pip && \
    pip install --no-cache-dir -r requirements.txt

# Copy mã nguồn ứng dụng
COPY app ./app
COPY weights ./weights
COPY .env .env

# Expose cổng 8001
EXPOSE 8001

# Healthcheck kiểm tra endpoint sức khỏe
HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 \
    CMD curl -f http://localhost:8001/api/v1/ekyc/health || exit 1

# Khởi chạy ứng dụng FastAPI với Uvicorn
CMD ["python", "-m", "uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8001"]
