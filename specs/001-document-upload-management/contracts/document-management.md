# Document Management Contracts

These are application-internal service/UI and browser content contracts. The
feature does not introduce a public REST API. Every operation uses the existing
authenticated user context; user identifiers and permission scopes are not
trusted when supplied by a client.

## Service operations

| Operation | Input | Result | Required rules |
|---|---|---|---|
| `UploadAsync` | One or more file streams plus required title/category and optional description, tags, project/task | Independent per-file outcome: `QueuedForScan` receipt or safe rejection reason | Enforce per-file 25 MB (25,000,000 bytes), allowlist and permissions; privately stage content; atomically persist pending document plus durable scan job/outbox. Return the receipt after durable enqueue, not after acceptance. |
| `GetScanStatusAsync` | Current authenticated uploader and scan-job/document identifier | Pending, Processing, Available, Rejected, or Failed status | Uploader may see own status; other users cannot discover pending/rejected/failed document metadata. |
| `ListAccessibleAsync` | Filter, sort, date range, project, page/search query | Only currently accessible document summaries | Authorize before search/filter/sort/count; clamp pagination; permitted sort fields are title, upload time, category, size. |
| `GetSharedWithMeAsync` | Current authenticated user | Documents with an active user or department grant | Re-check grant and current permissions; exclude revoked/deleted documents. |
| `UpdateMetadataAsync` | Document identifier and mutable metadata | Updated summary | Owner or explicitly scoped manager only; validate title/category/tags/project/task; record activity. |
| `ReplaceContentAsync` | Document identifier, replacement stream and filename | Queued scan receipt or safe error | Same validation/scanning pipeline as upload; preserve old available content until the replacement scans clean; stale results cannot supersede a newer replacement. |
| `ShareAsync` / `RevokeShareAsync` | Document identifier and user or department recipient | Share status | Owner only; valid single target; notify recipients on successful grant; revocation immediately removes access. |
| `DeleteAsync` | Document identifier and confirmation | Success or safe failure | Current scoped manager/owner only; permanent removal; retain administrator audit event but not content. |
| `GetRecentAndCountAsync` | Current user | Five most recent Available uploads and total own-upload count | User-scoped; pending items are shown only in the uploader's scan-status view; empty collection and zero count are valid. |
| `GetAdminReportAsync` | Date/filter criteria | Aggregates for types, active uploaders, access patterns | Administrator only; do not return file contents. |

Expected result errors are safe, user-presentable categories such as
`UnsupportedType`, `FileTooLarge`, `ScanUnavailable`, `ScanInconclusive`,
`MalwareDetected`, `AssociationNotAllowed`, and `OperationFailed`. Never return
scanner command output or server filesystem paths to a user.

## Asynchronous scan job contract

The upload request completes when each valid file is privately staged and its
pending document plus `DocumentScanJob`/outbox record are committed. The
30-second upload target covers transfer, staging, and durable enqueue. Scanning
continues in the background; the UI shows Pending/Processing and later the
terminal result. No listing, share, preview, download, or project notification
is allowed before a clean result is committed.

- **Offline profile**: A local background worker claims durable pending jobs,
  scans private filesystem quarantine content, and records the result. This
  profile has no Queue Storage, Functions, or cloud prerequisite.
- **Optional hosted profile**: An outbox dispatcher sends a compact
  `document-scan` Queue Storage message. A .NET 9 isolated-worker Azure Function
  with a Queue Storage trigger reads the staged object from a private Blob
  container, scans it, and posts a compact result to `document-scan-results`.
  The web app consumes results, checks the job generation and content hash,
  promotes clean content to the private final container, updates state, and
  sends notifications. Azure Queue/Functions/Blob resources are opt-in and do
  not replace the offline profile.
- Request messages carry only `scanJobId`, `generation`, and an opaque
  quarantine key. Result messages carry `scanJobId`, `generation`, a terminal
  outcome (`Clean`, `Infected`, or `ScanError`), and the scanned content hash.
  Neither message contains document bytes, user-supplied paths, raw scanner
  output, or credentials.
- Queue delivery is at-least-once. Scan and result handlers must be idempotent;
  duplicate or stale generations are ignored. Retry transient errors. Configure
  a bounded dequeue limit (Azure Queue trigger default: five attempts,
  including the first); poison-queue handling marks the job Failed, leaves the
  document inaccessible, and alerts operations. Infected results reject and
  clean up quarantine content; only a verified clean result can make the
  document Available.

## Browser content routes

| Method and route | Purpose | Successful response |
|---|---|---|
| `GET /documents/{documentId:int}/download` | Download authorized file | Stream response with server-validated content type, safe attachment filename, and `X-Content-Type-Options: nosniff`. |
| `GET /documents/{documentId:int}/preview` | Inline preview for authorized PDF or JPEG/PNG | Stream response with inline disposition only for PDF/JPEG/PNG; same-origin response and `nosniff`. |

Both routes require authentication and call the same current authorization
service as list/search. Return `404` for both absent and unauthorized document
identifiers to avoid existence disclosure; return `401` when unauthenticated.
Unsupported preview formats return `415`. Never map a storage key to a
user-controlled path or send the private storage root to the client. Record
successful downloads/previews; failed authorization attempts must not disclose
metadata.

## User-visible upload behavior

- A multi-file submission is processed independently per file. A result for
  one file must not hide the outcome of another. The request reports durable
  queue acceptance or upload rejection for each file.
- Transfer progress and per-file scan status are shown. Scan completion latency
  is recorded separately from upload acknowledgment.
- A document is not listed, associated, shared, or downloadable until scanning
  completes cleanly and metadata/content publication succeeds. Replacement
  scans leave the previous available content in place until clean completion.
- A clean scan is the only acceptance result. Infected, unavailable, timed-out,
  and inconclusive scanner outcomes reject the file.
- File/category filters and search may narrow only the caller's accessible
  set. Counts, no-result states, and errors must not reveal inaccessible
  metadata.

## Authorization contract

Authorization derives from the authenticated user and current persisted state:

- Owner: manage own document, subject to current authorization rules.
- Team Lead: manage documents uploaded by users in the same current department.
- Project Manager: manage documents associated with projects they manage.
- Project member: view/download project documents for current memberships.
- Active user/department share: view/download until revoked.
- Administrator: document access for audit/compliance, restricted to
  administrative workflows where appropriate.

Mutations must use these same server-side scope rules. Direct URL access,
forged identifiers, stale project membership, or hidden UI controls do not
grant authority.
