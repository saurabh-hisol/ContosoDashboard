# Data Model: Document Upload and Management

The models extend the existing EF Core `ApplicationDbContext`. Existing
`User`, `Project`, `TaskItem`, `ProjectMember`, and `Notification` records remain
the source of identity, department, project/task membership, and in-app
notifications.

## Document

Represents one currently available uploaded file and its searchable metadata.

| Field | Type / constraints | Notes |
|---|---|---|
| `DocumentId` | Integer primary key | Database identity. |
| `Title` | Required string, bounded | User-provided display/search title. |
| `Description` | Nullable bounded string | Optional. |
| `Category` | Required string, max 50 characters | Persist the selected text value (not an integer enum): Project Documents, Team Resources, Personal Files, Reports, Presentations, or Other. |
| `Tags` | One-to-many `DocumentTag` rows | Searchable and normalized; case-insensitive matching. |
| `OriginalFileName` | Required bounded string | Display only; never used to construct a storage path. |
| `StorageKey` | Nullable unique opaque identifier until available | Set only after a clean scan promotes content to final private storage; never derived from a user-supplied filename. |
| `ContentType` | Required string, max 255 characters | Server-derived/validated media type, not blindly trusted from the client. |
| `FileExtension` | Required bounded string | Canonical allowlisted extension. |
| `FileSizeBytes` | Required integer, `1..25,000,000` | Per-file limit is 25 MB (decimal). |
| `AvailabilityStatus` | Required state | PendingScan, Available, Rejected, or Failed. Only Available documents participate in normal list/search/share/content operations. |
| `UploaderUserId` | Required FK to `User` | Owner/uploader. |
| `UploadedAtUtc` | Required UTC timestamp | Set server-side. |
| `ProjectId` | Nullable FK to `Project` | Optional direct project association. |
| `TaskId` | Nullable FK to `TaskItem` | Optional task association. If set, its project must match `ProjectId`; use the task's project as the effective project scope. |
| `UpdatedAtUtc` | Required UTC timestamp | Updated on metadata or file replacement. |

Indexes: uploader + upload timestamp, project + upload timestamp, task, and
category + upload timestamp. Search/index strategy must preserve authorized
query scope and meet the 500-document list/search target.

### Validation and lifecycle

- A pending record and scan-job/outbox record are created after
  extension/type/size validation and private staging, before scanning. Only a
  clean result sets `AvailabilityStatus` to Available and assigns the final
  `StorageKey`. Pending, rejected, and failed records are visible only to the
  uploader for status and to authorized administrators for operational review.
- Title is required; category text must exactly match one of the six allowed values.
- Optional project/task references must exist and the caller must have
  permission to associate the document. A task must belong to the selected
  project.
- Storage key is opaque, unique, server generated, and does not contain a
  client-supplied path.
- Replacement content is privately staged and scanned asynchronously. The
  existing document remains Available with its current content until the
  replacement passes; a failed replacement leaves the old content available.
- Hard deletion removes document content and associated shares; it does not
  remove immutable audit activity needed by administrators.

## DocumentTag

One normalized searchable tag on a document.

| Field | Type / constraints | Notes |
|---|---|---|
| `DocumentTagId` | Integer primary key | |
| `DocumentId` | Required FK to `Document` | Cascade delete with document. |
| `Value` | Required bounded string | Display spelling. |
| `NormalizedValue` | Required bounded string | Case-folded key for matching and duplicate detection. |

Validation: trim whitespace, reject empty values, enforce a bounded length and
maximum number of tags per document, and avoid duplicate normalized tags on the
same document. The exact upper bounds are implementation constants to be
documented in service validation; no user-visible tag-count limit is specified.

## DocumentShare

Represents one active or revoked grant made by the document owner.

| Field | Type / constraints | Notes |
|---|---|---|
| `DocumentShareId` | Integer primary key | |
| `DocumentId` | Required FK to `Document` | Cascade/remove grant when document is permanently deleted. |
| `GrantedByUserId` | Required FK to `User` | Must be the owner for sharing operations. |
| `RecipientUserId` | Nullable FK to `User` | Exactly one of user or department recipient is set. |
| `RecipientDepartment` | Nullable bounded string | Department name captured as the share target. |
| `GrantedAtUtc` | Required UTC timestamp | |
| `RevokedAtUtc` | Nullable UTC timestamp | Null means active; non-null means revoked. |

Validation: user recipient or department recipient, but not both or neither;
avoid duplicate active grants for the same target/document. Current recipient
access is checked on each request. Revocation prevents subsequent listing,
preview, and download.

## DocumentActivity

Administrative audit event for a document operation.

| Field | Type / constraints | Notes |
|---|---|---|
| `DocumentActivityId` | Integer primary key | |
| `DocumentId` | Nullable FK to `Document` | Set null on hard document deletion; retain immutable identifier snapshot below. |
| `DocumentIdentifier` | Required opaque string | Captured at event time for audit correlation after deletion. |
| `ActorUserId` | Required FK to `User` | User who performed the operation. |
| `Action` | Required enum | Upload, Download, Preview, Delete, Share, RevokeShare, MetadataChange, Replace. |
| `OccurredAtUtc` | Required UTC timestamp | Set server-side. |
| `Details` | Optional bounded safe summary | No file bytes or sensitive document contents. |

Indexes: document identifier + timestamp, actor + timestamp, and action +
timestamp. Administrator-only reports aggregate type, active uploaders, and
access patterns; ordinary document access never exposes audit details.

## DocumentScanJob

Durable work item and outbox record for one initial upload or replacement
scan. Queue messages contain a job identifier and opaque quarantine key, not
file bytes or user-controlled paths.

| Field | Type / constraints | Notes |
|---|---|---|
| `DocumentScanJobId` | GUID primary key | Stable idempotency and correlation identifier. |
| `DocumentId` | Required integer FK to `Document` | Target document. |
| `Operation` | Required text value | Upload or Replace. |
| `Generation` | Required integer | Prevents stale duplicate results from superseding a newer replacement. |
| `QuarantineKey` | Required opaque string | Resolves only within the configured private quarantine store. |
| `Sha256` | Required fixed-length digest | Confirms the scanned bytes are the bytes being promoted. |
| `Status` | Required state | Pending, Processing, Clean, Rejected, or Failed. |
| `RequestedAtUtc` | Required UTC timestamp | Created in the same transaction as the pending document and outbox entry. |
| `EnqueuedAtUtc` | Nullable UTC timestamp | Set after hosted queue publication; local worker consumes pending jobs directly. |
| `AttemptCount` | Required integer | Incremented per processing attempt. |
| `CompletedAtUtc` | Nullable UTC timestamp | Set on a terminal result. |
| `FailureCode` | Nullable bounded safe code | No scanner output, command line, or filesystem path. |

The job row doubles as the transactional outbox. A dispatcher sends pending job
IDs after commit; a crash after sending but before recording `EnqueuedAtUtc`
may produce a duplicate message, which generation-checked idempotent handling
must safely ignore. Transient hosted-function errors are retried by Queue
Storage; poison-queue handling marks the job Failed without making the file
available.

## Relationships and authorization

```text
User 1 ── * Document (Uploader)
Project 1 ── * Document (optional)
TaskItem 1 ── * Document (optional)
Document 1 ── * DocumentShare
Document 1 ── * DocumentActivity (optional FK after permanent deletion)
Document 1 ── * DocumentTag
Document 1 ── * DocumentScanJob
User 1 ── * DocumentShare (grantor/recipient)
User 1 ── * DocumentActivity (actor)
```

Access is derived at request time from owner, active explicit share, current
department membership for team-lead scope, current project membership/manager
scope, or administrator role. Pending, rejected, and failed documents are not
accessible through normal document routes. A project or department change immediately
affects the next access check. Search/list queries apply this scope before
matching terms, sorting, filtering, or returning counts.

## Upload state transitions

```text
Selected → Validating → Quarantined → PendingScan → Scanning
  ├─ validation failure / infected / inconclusive → Rejected
  ├─ transient scanner/queue failure → Retry → Scanning
  ├─ retry exhaustion / poison message → Failed (never accessible)
  └─ clean → Promoting → Available
Replacement: Available + PendingScan → Available (old content remains)
  ├─ clean → Available (new content replaces old)
  └─ rejection/failure → Available (old content retained)
Deletion: Available → Removing → Permanently deleted
```

Pending/rejected/failed staged files are never accessible through application
routes and are cleaned up on failure, terminal rejection, or startup recovery.
The uploader can see scan status. No user-visible recoverable soft-deleted
state is introduced.
