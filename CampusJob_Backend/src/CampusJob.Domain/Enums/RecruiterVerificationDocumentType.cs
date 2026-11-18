using System.Runtime.Serialization;

namespace CampusJob.Domain.Enums;

public enum RecruiterVerificationDocumentType
{
    [EnumMember(Value = "BUSINESS_LICENSE")]
    BusinessLicense = 0,

    [EnumMember(Value = "STOREFRONT_PHOTO")]
    StorefrontPhoto = 1,

    [EnumMember(Value = "AUTHORIZATION_LETTER")]
    AuthorizationLetter = 2,

    [EnumMember(Value = "REPRESENTATIVE_ID_CARD")]
    RepresentativeIdCard = 3,

    [EnumMember(Value = "OTHER_PROOF")]
    OtherProof = 4
}
