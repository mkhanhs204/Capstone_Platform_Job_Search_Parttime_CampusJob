using CampusJob.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.DTOs
{
    public sealed class PostCommentDto
    {
        public long Id { get; set; }
        public long PostId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? UserRole { get; set; }
        public string Content { get; set; } = string.Empty;
        private DateTime _createdAtUtc = DateTime.UtcNow;
        public DateTime CreatedAtUtc
        {
            get => _createdAtUtc;
            set => _createdAtUtc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }
    }
}
