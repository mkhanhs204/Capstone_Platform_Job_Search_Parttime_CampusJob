# Job moderation

All routes require a token with the `MANAGER` or `ADMIN` role. The API reads the
moderator ID and permissions from the token.

The pending queue supports search, dates, recruiter, category, job status,
AI moderation status, visibility and urgency filters. See the
[list filtering guide](List_Filtering_Guide.md#job-moderation-queue).

1. Call `GET /api/moderation/pending-jobs?limit=10`. Each item includes the job
   content and its `version`. To fetch the next page, pass `nextAfterId` as
   `afterId` while `hasMore` is true.
2. Approve with `POST /api/moderation/jobs/{id}`:

   ```json
   {
     "action": 0,
     "expectedVersion": "<version returned in the pending item>"
   }
   ```

3. Reject with the same endpoint:

   ```json
   {
     "action": 1,
     "expectedVersion": "<version returned in the pending item>",
     "reason": "Explain why this content was rejected."
   }
   ```

The `action` field is required: `0` for approve or `1` for reject.

Successful moderation changes `ManagerModerationStatus` and adds a moderation
history record in one save. `Job.Status` is managed separately; moderation does
not automatically open recruitment.

A missing version or blank rejection reason returns HTTP 400. A missing job
returns HTTP 404. If the content changed or another moderator reviewed it first,
the API returns HTTP 409 with error code `7103`. Reload the queue before making a
new decision.

`Job.Version` is an EF concurrency token. `EfUnitOfWork` assigns a new version
whenever a tracked job is modified, including through report moderation and
`CommitTransactionAsync`. Job writes must use this UnitOfWork; direct SQL or
external writers must also update the version.

The `AddJobVersion` migration adds the column and initializes existing jobs with
UUIDs. New jobs receive a GUID when constructed.
