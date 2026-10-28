# View all Ratings and Reviews (Manager)

## Endpoint

`GET /api/reviews`

Requires a bearer JWT with role `MANAGER`. An unauthenticated request receives
HTTP 401; other roles receive HTTP 403.

The default result includes both visible and hidden reviews, including ratings
without a written comment. Results are ordered by descending review ID (newest
submissions first). This endpoint only reads data.

## Query parameters

| Parameter | Type | Description |
| --- | --- | --- |
| `limit` | integer | Page size, 1–50; defaults to 10. |
| `afterId` | positive integer | Exclusive cursor from `nextAfterId` of the preceding page. |
| `rating` | integer | Optional exact star rating, 1–5. |
| `isHidden` | boolean | Omit for all reviews; `true` for hidden, `false` for visible. |
| `recruiterId` | string | Optional author ID, 1–50 characters after trimming. |
| `jobSeekerId` | string | Optional reviewed candidate ID, 1–50 characters after trimming. |
| `jobId` | positive integer | Optional associated job ID. |

All supplied filters apply together. Keep the same filters when requesting
subsequent pages. Invalid values receive HTTP 400.

Example: `GET /api/reviews?limit=10&rating=1&isHidden=false`

## Response

```json
{
  "items": [
    {
      "id": 42,
      "applicationId": 120,
      "jobId": 15,
      "jobTitle": "Part-time barista",
      "recruiterId": "recruiter-1",
      "recruiterName": "Recruiter One",
      "companyName": "Campus Coffee",
      "jobSeekerId": "student-1",
      "jobSeekerName": "Student One",
      "rating": 1,
      "comment": "Did not attend the scheduled shift.",
      "isHidden": false,
      "createdAtUtc": "2026-10-20T03:00:00Z"
    }
  ],
  "hasMore": true,
  "nextAfterId": 42
}
```

Request the next page with `GET /api/reviews?limit=10&rating=1&isHidden=false&afterId=42`.
`nextAfterId` is `null` when `hasMore` is `false`. No matches return HTTP 200
with `items: []`, `hasMore: false`, and `nextAfterId: null`.

Names fall back to usernames when full names are null. Names/company names may
be null when the associated account/profile is unavailable. `comment` may be null.

## Application error codes

| Code | Meaning |
| --- | --- |
| 1001 | Authenticated user identity is missing. |
| 7201 | Caller is not a manager. |
| 7202 | Invalid limit or cursor. |
| 7203 | Rating outside 1–5. |
| 7204 | Invalid job ID or user ID filter. |

The authorization middleware rejects disallowed roles before executing the
handler. Application error codes apply when the handler detects these errors.

## Database

Uses the existing `review`, `applications`, `jobs`, `users`, and `recruiter`
tables. No database migration is required.
