using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CampusJob.API.Contracts.Community;

public sealed class UploadPostImageRequest
{
    [Required]
    public required IFormFile File { get; init; }
}
