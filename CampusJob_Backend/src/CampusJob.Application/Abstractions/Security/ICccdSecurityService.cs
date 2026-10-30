namespace CampusJob.Application.Abstractions.Security;

/// <summary>
/// Cryptographic protection for Vietnamese Citizen ID (CCCD) per Decree 13/2023/ND-CP:
/// - Layer 1: HMAC-SHA256 deterministic keyed hash for uniqueness & anti-ban-evasion.
/// - Layer 2: Masked display string (e.g., 001*****2345) for UI & admin views.
/// - Layer 3: AES-256-GCM authenticated encryption for legal compliance / audit trail.
/// </summary>
public interface ICccdSecurityService
{
    string ComputeHash(string rawCccd);
    string Mask(string rawCccd);
    string Encrypt(string rawCccd);
    string Decrypt(string encryptedBase64);
}
