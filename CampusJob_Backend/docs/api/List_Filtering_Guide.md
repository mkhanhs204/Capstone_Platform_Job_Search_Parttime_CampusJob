# Community, report and job moderation filters

## Shared query parameters

All three endpoints support these optional parameters. Conditions combine with
AND, apply before pagination, and results are ordered by descending ID.

| Parameter | Meaning |
| --- | --- |
| `limit` | 1-50 items; default 10. |
| `afterId` | Positive exclusive cursor from the preceding response's `nextAfterId`. |
| `search` | Up to 200 characters after trimming. Blank search is ignored. |
| `fromDateUtc` | Inclusive creation time lower bound, e.g. `2026-10-01T00:00:00Z`. |
| `toDateUtc` | Inclusive creation time upper bound. Must not precede `fromDateUtc`. |

Use UTC timestamps. A date without a time denotes midnight, not the end of that
day. Either date bound may be omitted. Invalid filters receive HTTP 400.
Keep the same filters while following a cursor; clear `afterId` when changing filters.

## Community posts

`GET /api/community/posts`

| Parameter | Meaning |
| --- | --- |
| `type` | `Experience` (0), `Tip` (1), or `Warning` (2). |
| `authorId` | Author's user ID, 1-50 characters after trimming. |
| `isHidden` | `true` for hidden posts, `false` for visible posts. |

Search matches post content, author's full name or username. Anonymous callers,
job seekers and recruiters only receive visible posts. Requesting `isHidden=true`
without `MANAGER` or `ADMIN` returns HTTP 403. Managers/admins can view all posts
when `isHidden` is omitted. Items include `isHidden`.

Example: `/api/community/posts?type=Tip&authorId=student-1&search=interview&isHidden=false&limit=10`

## Reports

`GET /api/reports` requires `MANAGER` or `ADMIN`.

| Parameter | Meaning |
| --- | --- |
| `status` | `Pending` (0), `InReview` (1), `Accepted` (2), `Rejected` (3), `Resolved` (4). |
| `targetType` | `User` (0), `Job` (1), `Application` (2), `Review` (3), `Post` (4), `Comment` (5). |
| `targetId` | Exact target ID, 1-50 characters after trimming. |
| `reporterId` | Reporter's user ID, 1-50 characters after trimming. |

Search matches the report reason. `GET /api/reports/mine` accepts the same filters
but always scopes records to the authenticated user; `reporterId` cannot override
that scope.

Example: `/api/reports?status=Pending&targetType=Post&search=spam&fromDateUtc=2026-10-01T00:00:00Z&limit=10`

## Job moderation queue

`GET /api/moderation/pending-jobs` requires `MANAGER` or `ADMIN`.

| Parameter | Meaning |
| --- | --- |
| `recruiterId` | Recruiter's user ID, 1-50 characters after trimming. |
| `categoryId` | Positive category ID. |
| `status` | Job lifecycle: `Draft` (0), `Open` (1), `Closed` (2), `Expired` (3). |
| `aiModerationStatus` | `Pending` (0), `Approved` (1), `Flagged` (2), `Rejected` (3). |
| `isHidden` | Optional visibility filter. |
| `urgent` | Optional urgency filter. |

Search matches job title, description or address. The queue always contains only
jobs whose manager moderation status is `Pending`; `status` filters the separate
job lifecycle status.

Example: `/api/moderation/pending-jobs?aiModerationStatus=Flagged&categoryId=3&urgent=true&search=barista&limit=10`

## Response and storage

Response shapes remain `{ "items": [...], "hasMore": true, "nextAfterId": 42 }`.
No matches return HTTP 200 with an empty items array and no next cursor.
No database migration is required.
