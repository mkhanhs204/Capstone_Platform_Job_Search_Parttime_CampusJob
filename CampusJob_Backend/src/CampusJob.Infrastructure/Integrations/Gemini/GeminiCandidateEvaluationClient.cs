using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Infrastructure.Integrations.Gemini
{
    public sealed class GeminiCandidateEvaluationClient(
    HttpClient httpClient,
    IOptions<GeminiOptions> options) : ICandidateEvaluationClient
    {
        private readonly GeminiOptions _options = options.Value;

        public async Task<IReadOnlyList<CandidateCriterionEvaluation>> EvaluateAsync(
            CandidateEvaluationInput input,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(input);

            if (input.Criteria.Count == 0)
                return Array.Empty<CandidateCriterionEvaluation>();

            var userParts = new List<object>();

            foreach (var doc in input.Documents)
            {
                userParts.Add(new
                {
                    inlineData = new
                    {
                        mimeType = doc.MimeType,
                        data = Convert.ToBase64String(doc.Content)
                    }
                });
            }

            var promptPayload = new
            {
                jobTitle = input.JobTitle,
                jobDescription = input.JobDescription,
                criteria = input.Criteria.Select(c => new
                {
                    criterionId = c.Id,
                    criterionName = c.Name,
                    criterionValue = c.Value,
                    isRequired = c.IsRequired,
                    scoringRule = c.ScoringRule.ToString()
                }),
                requiredTeachingSchedule = input.RequiredTeachingSchedule is { } schedule
                    ? new { isoDays = schedule.IsoDays, startTime = schedule.StartTime, endTime = schedule.EndTime }
                    : null,
                textSources = input.TextSources.Select(t => new
                {
                    sourceId = t.SourceId,
                    text = t.Text
                })
            };

            userParts.Add(new
            {
                text = JsonSerializer.Serialize(promptPayload)
            });

            var (systemPrompt, evaluationSchema) = GeminiCandidateEvaluationPromptBuilder.Build(
                input.Criteria.Select(c => c.ScoringRule));

            var payload = new
            {
                systemInstruction = new
                {
                    parts = new[] { new { text = systemPrompt } }
                },
                contents = new[]
                {
                new
                {
                    role = "user",
                    parts = userParts
                }
            },
                generationConfig = new
                {
                    maxOutputTokens = 4096,
                    responseFormat = new
                    {
                        text = new
                        {
                            mimeType = "APPLICATION_JSON",
                            schema = evaluationSchema
                        }
                    }
                }
            };

            var model = Uri.EscapeDataString(_options.Model);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"models/{model}:generateContent")
            {
                Content = JsonContent.Create(payload)
            };
            request.Headers.Add("x-goog-api-key", _options.ApiKey);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseResponse(body);
        }

        private static IReadOnlyList<CandidateCriterionEvaluation> ParseResponse(string body)
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            if (!root.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
            {
                throw new InvalidDataException("Gemini returned no candidates for screening.");
            }

            var candidate = candidates[0];
            if (!candidate.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("Gemini returned no content parts for screening.");
            }

            var output = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True)
                    continue;

                if (part.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
                    output.Append(textProp.GetString());
            }

            using var evalDoc = JsonDocument.Parse(output.ToString());
            if (!evalDoc.RootElement.TryGetProperty("evaluations", out var evaluationsElement) ||
                evaluationsElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("The evaluations array is missing in Gemini response.");
            }

            var results = new List<CandidateCriterionEvaluation>();
            foreach (var item in evaluationsElement.EnumerateArray())
            {
                if (!item.TryGetProperty("criterionId", out var idProp) || !idProp.TryGetInt64(out var criterionId))
                    throw new InvalidDataException("Invalid criterionId in Gemini response.");

                var statusStr = item.TryGetProperty("matchStatus", out var statusProp)
                    ? statusProp.GetString()?.Trim().ToUpperInvariant()
                    : null;

                var matchStatus = statusStr switch
                {
                    "MATCH" => CriteriaMatchStatus.Match,
                    "NO_MATCH" => CriteriaMatchStatus.NoMatch,
                    "UNKNOWN" => CriteriaMatchStatus.Unknown,
                    _ => throw new InvalidDataException($"Unsupported matchStatus '{statusStr}'.")
                };

                var reason = item.TryGetProperty("aiReason", out var reasonProp) && reasonProp.ValueKind == JsonValueKind.String
                    ? reasonProp.GetString()?.Trim() ?? string.Empty
                    : string.Empty;

                if (string.IsNullOrWhiteSpace(reason))
                    throw new InvalidDataException("aiReason is required in Gemini response.");

                if (!item.TryGetProperty("matchPercentage", out var percentageProp) ||
                    percentageProp.ValueKind != JsonValueKind.Number ||
                    !percentageProp.TryGetDecimal(out var matchPercentage) || matchPercentage is < 0 or > 100)
                {
                    throw new InvalidDataException("matchPercentage must be a number from 0 to 100 in Gemini response.");
                }

                results.Add(new CandidateCriterionEvaluation(
                    criterionId, matchStatus, reason, matchPercentage,
                    ReadNumber(item, "candidateIeltsBand"), ReadNumber(item, "candidateMathExamScore"),
                    ReadTutoringEvidence(item)));
            }

            return results;
        }

        private static CandidateTutoringEvidence? ReadTutoringEvidence(JsonElement evaluation)
        {
            if (!evaluation.TryGetProperty("tutoringEvidence", out var evidence) ||
                evidence.ValueKind != JsonValueKind.Object)
                return null;

            return new CandidateTutoringEvidence(
                ReadBoolean(evidence, "hasLowerSecondaryTutoring"),
                ReadNumber(evidence, "lowerSecondaryTutoringMonths"),
                ReadBoolean(evidence, "hasDetailedTeachingMethod"),
                ReadTeachingDays(evidence),
                ReadNumber(evidence, "minimumCommitmentMonths"),
                ReadNumber(evidence, "maximumCommitmentMonths"));
        }

        private static IReadOnlyList<int>? ReadTeachingDays(JsonElement evidence)
        {
            if (!evidence.TryGetProperty("availableTeachingIsoDays", out var days) ||
                days.ValueKind != JsonValueKind.Array)
                return null;

            var availableDays = new List<int>();
            foreach (var day in days.EnumerateArray())
            {
                if (day.ValueKind != JsonValueKind.Number || !day.TryGetInt32(out var isoDay) || isoDay is < 1 or > 7)
                    return null;
                availableDays.Add(isoDay);
            }
            return availableDays;
        }

        private static decimal? ReadNumber(JsonElement parent, string name) =>
            parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number &&
            value.TryGetDecimal(out var number) ? number : null;

        private static bool? ReadBoolean(JsonElement parent, string name) =>
            parent.TryGetProperty(name, out var value) ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            } : null;
    }
}
