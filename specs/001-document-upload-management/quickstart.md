# Quickstart: Document Upload and Management

Runnable validation guide for the feature. Detailed service and content
contracts are in [contracts/document-management.md](contracts/document-management.md);
entity rules are in [data-model.md](data-model.md).

## Prerequisites

### Offline scanner setup

- Install a ClamAV-compatible `clamscan` executable and initialize a current
  signature database locally.
- Configure `Documents:Scanner:ExecutablePath` to the absolute executable path
  and `Documents:Scanner:TimeoutSeconds` to a bounded timeout. Leaving the
  executable unset, using a missing executable, timing out, or receiving an
  indeterminate exit code fails closed and rejects the document.
- The private local storage root defaults to `DocumentStorage` under the
  application base directory. Set `Documents:StorageRoot` to a writable
  directory outside `ContosoDashboard/wwwroot`, for example
  `C:\TrainingProjects\ContosoDashboard\var\documents`. The `quarantine` and
  `final` subdirectories are created automatically. Do not place document
  bytes in `wwwroot`.

- .NET 9 SDK.
- SQL Server LocalDB configured as the existing app's default development
  database.
- For offline mode, a local ClamAV-compatible `clamscan` executable with an
  available signature database. Configure its absolute path and scan timeout in
  local application configuration.
- A writable private quarantine/final storage directory outside
  `ContosoDashboard/wwwroot`, configured as `Documents:StorageRoot`.
- The feature's versioned idempotent schema upgrade must have run against the
  configured SQL Server database (startup applies it after existing database
  initialization).
- Seeded mock accounts from the README: Administrator, Project Manager, Team
  Lead, and Employee.

Offline mode uses the app's local background worker; no Azure services are
required. The scanner is mandatory. If it cannot run, the expected outcome is
rejection; do not disable it to make the happy path pass.

### Optional Azure Functions profile

The hosted profile is opt-in and requires a shared relational database,
private Azure Blob quarantine/final containers, Azure Queue Storage, and a
.NET 9 isolated-worker Azure Function with a compatible local scanner and
signatures. Configure managed identities with least-privilege access to the
queues and blobs. For local integration checks, run Azurite and Azure Functions
Core Tools; these are not prerequisites for the offline training profile.

The web app writes a durable scan job/outbox record, dispatches a message to
the scan queue, and processes results from a separate queue. The Function's
Queue Storage trigger scans the quarantined blob and returns a compact result.
Azure Queue trigger retries are bounded (default five attempts including the
first); failed messages reach a poison queue and must remain inaccessible.

## Run

From the repository root:

```powershell
dotnet build .\ContosoDashboard\ContosoDashboard.csproj
dotnet run --project .\ContosoDashboard\ContosoDashboard.csproj
```

Use the local URL printed by ASP.NET Core, sign in with a seeded training
account, and open the Documents page.

### Recovering from an unresponsive Documents page

An unhandled server-side component exception disconnects the Blazor circuit,
so buttons and client-side navigation can stop responding. After updating and
restarting the application, reload the browser to establish a new circuit.
Document list failures now show a safe error with a Refresh retry rather than
terminating the circuit. Check server logs for the underlying database error;
verify LocalDB is available and the document schema upgrade ran at startup.
Scan job operation/status values are stored as text to match the SQL schema.

## Validation scenarios

1. **Queued and accepted upload**: As an employee, upload an allowed small
   document with title/category and optional project metadata. Expected: per-file
   transfer progress and durable queued status within 30 seconds; the document
   remains inaccessible while pending, then becomes searchable and retrievable
   by authorized project members only after a clean scan.
2. **Validation failures**: Try an unsupported extension and a file larger than
   25 MB (25,000,000 bytes). Expected: each file receives its own clear rejection; no available
   document or downloadable content is created.
3. **Size boundary**: Upload a valid, clean file of exactly 25,000,000 bytes,
   then one of 25,000,001 bytes. Expected: the boundary-size file is accepted
   and the larger file is rejected.
4. **Scanner failures**: Temporarily configure an invalid scanner path, then
   configure a command that times out or produces an indeterminate result.
   Expected: upload is rejected with an actionable error and no file is
   published; terminal status is visible to the uploader. Restore the real
   local scanner after the check.
5. **Malware detection**: Use a standard antivirus test sample recognized by
   the configured local scanner, following the scanner's safe test procedure.
   Expected: scanner reports infected and the upload is rejected; do not
   execute the sample.
6. **Authorization**: Upload/share a document, then sign in as an unrelated
   employee. Search, list, preview, download, and guessed document identifiers
   must not disclose the document or its metadata. Verify access changes after
   share revocation or project membership change.
7. **Sharing and notifications**: Share to a user and department; expected:
   in-app notifications and “Shared with Me” entries appear for recipients.
   Revoke access and confirm all subsequent retrieval attempts fail.
8. **Replacement and deletion**: Attempt an invalid or failed replacement;
   expected: the old file remains. Confirm permanent deletion; expected:
   content is no longer retrievable from any route or association, while an
   administrator can see the deletion activity.
9. **Task/dashboard integration**: Associate a document with a task and
   project; verify task details, project views, project notifications, the
   user's five most recent uploads, and own-upload count.
10. **Performance checks**: With up to 500 accessible records, measure list and
   search response under 2 seconds; preview within 3 seconds and transfer,
   private staging, and durable queue acknowledgment for a 25 MB upload within
   30 seconds on a typical local network. Measure scan completion latency
   separately.
11. **Queue resilience (Azure profile)**: Stop the Function after a job is
   durably queued, then restart it; expected: the job is processed without
   losing the pending document. Replay a message/result; expected: idempotent
   handling without duplicate notifications or stale replacement. Force
   repeated transient failure; expected: poison-queue handling marks the job
   Failed and never publishes its content.

## Automated checks

Run the focused test project once added:

```powershell
dotnet test .\ContosoDashboard.Tests\ContosoDashboard.Tests.csproj
```

Required automated coverage includes service authorization by role/scope,
search isolation, validation boundaries, clean/infected/unavailable scanner
results, outbox/queue retries, duplicate and stale messages, poison handling,
replacement rollback, share revocation, and content routes. This repository
currently contains no test project, so the test command becomes available only
after implementation adds it. Keep local-mode tests independent of Azure; run
Queue/Function integration tests only when the optional profile is configured.
