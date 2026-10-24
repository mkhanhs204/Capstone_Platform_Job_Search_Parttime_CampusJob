from fastapi import Security, HTTPException, status
from fastapi.security import APIKeyHeader
from app.core.config import settings

api_key_header = APIKeyHeader(name="X-Internal-Secret", auto_error=False)

def verify_internal_secret(api_key: str = Security(api_key_header)) -> bool:
    """
    Verifies that the incoming request contains the correct X-Internal-Secret header.
    Only internal services (like CampusJob C# Backend) can invoke these APIs.
    """
    if not api_key or api_key != settings.INTERNAL_SECRET_KEY:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Unauthorized: Invalid or missing X-Internal-Secret header."
        )
    return True
