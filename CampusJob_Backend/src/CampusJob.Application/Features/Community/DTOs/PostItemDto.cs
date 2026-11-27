using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.DTOs
{
    public sealed class PostItemDto
    {
        public long Id { get; set; }
        public string Content { get; set; } = string.Empty;
        public PostType Type { get; set; }
        public bool IsHidden { get; set; }
        public string ModerationStatus { get; set; } = "NOT_ANALYZED";
        public decimal? AiConfidenceScore { get; set; }
        public string? AiModerationResultJson { get; set; }

        private string? _moderationReason;
        public string? ModerationReason
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_moderationReason)) return _moderationReason;
                if (!string.IsNullOrWhiteSpace(AiModerationResultJson))
                {
                    try
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(AiModerationResultJson);
                        if (doc.RootElement.TryGetProperty("Summary", out var s) && s.ValueKind == System.Text.Json.JsonValueKind.String)
                        {
                            return s.GetString();
                        }
                        if (doc.RootElement.TryGetProperty("summary", out var s2) && s2.ValueKind == System.Text.Json.JsonValueKind.String)
                        {
                            return s2.GetString();
                        }
                    }
                    catch { }
                }
                return null;
            }
            set => _moderationReason = value;
        }

        private string? _violationEvidence;
        public string? ViolationEvidence
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(_violationEvidence)) return _violationEvidence;
                if (!string.IsNullOrWhiteSpace(AiModerationResultJson))
                {
                    try
                    {
                        using var doc = System.Text.Json.JsonDocument.Parse(AiModerationResultJson);
                        if (doc.RootElement.TryGetProperty("Findings", out var f) && f.ValueKind == System.Text.Json.JsonValueKind.Array)
                        {
                            var items = new List<string>();
                            foreach (var item in f.EnumerateArray())
                            {
                                if (item.TryGetProperty("Evidence", out var ev) && ev.ValueKind == System.Text.Json.JsonValueKind.String)
                                {
                                    var text = ev.GetString();
                                    if (!string.IsNullOrWhiteSpace(text)) items.Add(text);
                                }
                            }
                            if (items.Count > 0) return string.Join("; ", items);
                        }
                    }
                    catch { }
                }
                return null;
            }
            set => _violationEvidence = value;
        }

        private DateTime _createdAtUtc = DateTime.UtcNow;
        public DateTime CreatedAtUtc
        {
            get => _createdAtUtc;
            set => _createdAtUtc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }
        public string AuthorId { get; set; } = string.Empty;
        public string AuthorName { get; set; } = string.Empty;
        public string? AuthorRole { get; set; }
        public int LikeCount { get; set; }
        public int CommentCount {  get; set; }
        public IReadOnlyList<string> ImageUrls => CommunityPostImageExtractor.ExtractImageUrls(Content);
        public string? ImageUrl => ImageUrls.Count > 0 ? ImageUrls[0] : null;
    }
}
