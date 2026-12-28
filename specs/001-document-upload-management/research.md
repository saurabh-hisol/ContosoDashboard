# Research: Document Upload and Management

## Existing application context

- The authoritative project target is `net9.0` in
  `ContosoDashboard/ContosoDashboard.csproj` (the README's .NET 8 reference is
  stale).
- The application is a Blazor Server application with EF Core SQL Server,
  cookie/mock authentication, a service layer, an in-app `Notification`
  entity, and a development database initialized with `EnsureCreated()`.
- The project has no existing test project. Its data layer uses
  `ApplicationDbContext`; user, project, task, and project-membership entities
  already exist.
- Startup currently calls EF Core `EnsureCreated()` and the repository contains
  no migrations. `EnsureCreated()` does not upgrade an existing database when
  the model gains tables.
- The constitution requires training-only claims, layered services, current
  service-level authorization, offline-first behavior, and explicit reporting
  of validation gaps.

## Decisions

### Local file storage

- **Decision**: Implement an injected local filesystem storage service. Keep
  storage root configurable and outside `wwwroot`; persist a generated opaque
  key, original display name, and file metadata separately. The offline profile
  uses private quarantine staging and publishes only after screening.
- **Rationale**: This follows the repository's documented offline/local storage
  approach, avoids a cloud dependency, and prevents direct static-file access
  and path traversal through user-controlled filenames.
- **Alternatives considered**: Store bytes in SQL Server (unnecessary database
  growth and slower streaming); write into `wwwroot` (bypasses authorization);
  require Blob Storage in training mode (violates offline-first). The optional
  hosted profile uses private Blob containers because the web application and
  remote Function need shared quarantine/final content.

### Malware screening

- **Decision**: Define `ILocalMalwareScanner` and provide a local ClamAV
  command-line adapter, configured with an explicit executable path and scan
  timeout. Invoke the process without a shell. Treat only the scanner's
  documented clean result as clean; infected, unavailable, timed out, or
  unexpected outcomes reject the file. Do not silently substitute a pass-through
  scanner.
- **Rationale**: ClamAV supports local/offline scanning and a command-line
  process boundary that can be isolated behind DI. The fail-closed policy is
  required by FR-003 and the clarification. Configuration keeps installation
  location out of application logic.
- **Alternatives considered**: External scanning API (explicitly forbidden);
  skip scanning when unavailable (unsafe and contradicts clarified
  requirement); embed a scanner library/package (adds runtime/package coupling
  and signature-update responsibility). A platform-specific built-in scanner
  would make the offline training workflow dependent on a single host OS.
- **Operational note**: A local ClamAV-compatible `clamscan` executable and
  current signature database are prerequisites for successful uploads in
  offline mode. The same scanner is packaged/configured for the optional
  Function host in Azure mode. If absent, uploads fail with a clear
  user-facing error. No cloud signature service is called by the application.
- **Result mapping**: For the ClamAV `clamscan` adapter, exit code `0` means
  clean, `1` means infected, and any other exit code (including `2`) means a
  scan error. A timeout, process-start failure, or unreadable result is also a
  scan error and must fail closed.

### Supported file and size validation

- **Decision**: Allow PDF, DOC/DOCX, XLS/XLSX, PPT/PPTX, TXT, JPG/JPEG, and PNG
  extensions; cap each file at 25 MB (25,000,000 bytes). Validate extension
  against the allowlist, compare supplied content type against the expected
  type where meaningful, and inspect file signatures for formats with stable
  signatures before scan. Treat plain text as text and do not interpret it as
  executable content.
- **Rationale**: The specification sets a per-file 25 MB limit and names these
  document/image families. Interpreting MB as decimal gives a deterministic
  limit of 25,000,000 bytes and avoids exceeding the stated size by using MiB.
  Layered checks avoid trusting the browser's MIME value alone.
- **Alternatives considered**: Trust browser MIME headers only (client
  controlled); accept all extensions and defer to scanner (does not satisfy
  supported-type contract); use 25 MiB (26,214,400 bytes), which exceeds the
  stated decimal 25 MB requirement.

### Metadata and access model

- **Decision**: Persist `Document`, `DocumentScanJob`, `DocumentShare`, and
  `DocumentActivity`.
  Persist tags as normalized `DocumentTag` rows rather than delimiter-separated
  or serialized text. Keep existing `User`, `Project`, `TaskItem`, and
  `ProjectMember` as the sources of identity and current membership. A
  task-linked document must be linked to that task's project. Re-evaluate
  permissions on every operation.
- **Data compatibility**: Store the required category as its allowed text
  value, not an integer enum; size the content-type field for 255 characters.
  Keep `DocumentId` as an integer to match existing entity keys.
- **Rationale**: This satisfies the specification's entities and supports
  indexed tag search, audit, revocation, and current project/department scope
  without duplicating existing user/project data.
- **Alternatives considered**: Persist a static list of allowed users on each
  document (stale permissions after membership changes); authorize only in the
  page (bypassable by direct content requests); serialize tags in one string
  (harder to normalize and query consistently).

### Asynchronous scan orchestration

- **Decision**: Return a queued-for-scan receipt after the file is validated,
  privately staged, and the pending document plus durable scan-job/outbox row
  commit in one database transaction. The 30-second upload target covers
  transfer, staging, and durable enqueue; scan-to-availability latency is
  measured separately. The uploader can see Pending/Processing/Available,
  Rejected, or Failed status. No user can retrieve or share pending content.
- **Offline profile**: A local hosted background worker claims pending jobs
  from the SQL database, scans the local quarantine file, and updates job and
  document state using the same fail-closed rules. It requires no Azure SDK,
  Queue Storage, or internet connection.
- **Optional Azure profile**: The outbox dispatcher publishes a compact message
  to an Azure Storage Queue. A .NET 9 isolated-worker Azure Function with a
  Queue Storage trigger reads the private quarantine object from Blob Storage,
  invokes ClamAV, then writes a compact result to a separate results queue. A
  web-app result worker validates the job/generation and content hash, promotes
  clean content to the private final container, updates SQL state, and sends
  existing in-app notifications. Infected results reject and clean up the
  quarantine object. Hosted mode also requires a shared relational database
  and private Blob containers; these resources are never configured as
  prerequisites for offline training.
- **Reliability and security**: The job/outbox row is committed with the pending
  document so a process restart cannot lose work. Queue messages contain only
  job identifiers, generation/correlation data, and an opaque quarantine key;
  never include file bytes, user-supplied paths, or credentials. Use managed
  identity with least-privilege access to Queue and Blob resources. Queue
  delivery is at-least-once, so Function processing and result application are
  idempotent and reject stale generations. Retry transient failures; configure
  the Queue trigger's dequeue limit (default five attempts including the first)
  and handle its poison queue by marking the job Failed and alerting operations.
  Poisoned, timed-out, or inconclusive jobs remain inaccessible and are never
  treated as clean.
- **Rationale**: Async processing keeps malware scanning out of the upload
  request while retaining a durable, fail-closed acceptance boundary. A local
  worker preserves the explicit offline training requirement; Azure Queue
  Storage and Functions provide a scalable hosted option without making that
  option mandatory.
- **Alternatives considered**: Put file bytes in queue messages (queue payload
  size is unsuitable for 25 MB files); publish directly after writing the
  document without an outbox (database/queue failure can strand pending work);
  mark files available before scan completion (violates access/security
  requirements); require Azure services for all modes (violates offline-first).

### Platform references

- [Azure Queue Storage trigger for Azure Functions](https://learn.microsoft.com/en-us/azure/azure-functions/functions-bindings-storage-queue-trigger):
  configure bounded retries; the documented default is five attempts including
  the first, after which the runtime places the message on the queue's poison
  queue. The plan adds explicit poison handling and idempotency because message
  processing can be retried.
- [C# isolated worker guide](https://learn.microsoft.com/en-us/azure/azure-functions/dotnet-isolated-process-guide):
  use the isolated-worker model for the optional .NET 9 Function project.

### Feature schema upgrade

- **Decision**: Add a versioned idempotent SQL Server upgrade for the
  feature-specific tables and indexes, including scan-job/outbox state, run
  after the existing `EnsureCreated()` initialization. Do not rely on
  `EnsureCreated()` to modify an already-created database.
- **Rationale**: There is no migration history or baseline in the repository;
  an EF migration-only switch would require resolving the existing
  `EnsureCreated()` database compatibility problem. The scoped, idempotent
  upgrade supports both fresh and existing local training databases while
  avoiding an unrelated full migration-system conversion.
- **Alternatives considered**: Leave schema creation implicit (existing
  databases would miss the new tables); switch directly to `Migrate()` without
  a baseline/upgrade path (existing databases would not have migration
  history); convert all existing schema to a migration baseline (broader than
  this feature).

### Authorized content delivery and internal interfaces

- **Decision**: Keep the app's feature UI in Blazor Server and expose narrowly
  scoped authenticated preview/download routes for browser content requests.
  Each route calls the document service, hides unauthorized-vs-missing
  existence with a not-found response, sets safe content-disposition and
  content-type headers, and records access activity. Document search and
  management use service interfaces rather than introducing a public REST API.
- **Rationale**: Browser-native PDF/image preview and file downloads require
  content responses, while other operations fit existing Blazor/service
  patterns.
- **Alternatives considered**: Static file links (no service authorization);
  a broad new REST API (unnecessary external surface); embedding all file bytes
  in Blazor component state (poor for streaming and large files).

### Deletion and replacement lifecycle

- **Decision**: Replacement is privately staged and scanned asynchronously
  before it supersedes current content; the old content remains available while
  scanning and a failed replacement leaves it unchanged. Deletion
  removes the content and document/share metadata permanently after
  confirmation, while a restricted activity record remains for audit. Use a
  reversible private-storage move/cleanup sequence to handle database failures
  without silently losing the old file.
- **Rationale**: Meets the specification's failure edge cases and permanent
  deletion boundary while preserving the required administrative activity
  history.
- **Alternatives considered**: Overwrite before scan (unsafe); retain user
  recoverable soft-deleted content (out of scope); delete only the database row
  (orphaned content and privacy risk).

## No remaining specification clarifications

The clarified spec determines fail-closed local screening and department-based
team scope. The local scanner's executable path and signature database are
installation configuration, not an application design ambiguity. The current
Git branch is `main`; the requested feature directory is explicitly selected
as `001-document-upload-management`.
