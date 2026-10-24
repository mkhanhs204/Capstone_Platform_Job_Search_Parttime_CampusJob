using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CampusJob.API.Contracts.Account;

public sealed class UploadAvatarRequest
{
    [Required]
    public required IFormFile File { get; init; }
}
