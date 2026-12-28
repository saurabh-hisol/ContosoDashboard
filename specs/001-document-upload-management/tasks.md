# Tasks: Document Upload and Management

**Input**: Design documents from `specs/001-document-upload-management/`
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/document-management.md`, `quickstart.md`

**Organization**: Tasks are grouped by user story so each story can be implemented and tested independently. Offline scanning is part of the MVP foundation/user story, while Azure Functions, Queue Storage, and Blob Storage remain an explicit optional hosted profile.

## Phase 1: Setup (Shared Infrastructure)

- [X] T001 Create `ContosoDashboard.Tests/ContosoDashboard.Tests.csproj` targeting .NET 9 with a project reference to `ContosoDashboard/ContosoDashboard.csproj`.
- [X] T002 [P] Add private document-storage and local-scanner settings to `ContosoDashboard/appsettings.json` and `ContosoDashboard/appsettings.Development.json`.
- [X] T003 [P] Verify/update `.gitignore` to exclude the configured private local upload directory and document runtime directory creation in `specs/001-document-upload-management/quickstart.md`.
- [X] T004 [P] Add the offline ClamAV-compatible executable prerequisites and fail-closed configuration notes to `specs/001-document-upload-management/quickstart.md`.
- [X] T005 [P] Add non-secret optional hosted-profile settings for Blob, Queue, and Azure Functions to `ContosoDashboard/appsettings.json`; keep Azure mode disabled by default and load credentials through managed identity or secure configuration.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Create the shared schema, domain models, authorization boundary, storage abstraction, and offline scan worker required before any story behavior can be implemented.

**CRITICAL**: No user story work can begin until this phase is complete.

- [X] T006 Define document availability, scan job, and activity state/action enums in `ContosoDashboard/Models/DocumentEnums.cs`, preserving `Document.Category` as a bounded text value per `data-model.md`.
- [X] T007 [P] Implement `ContosoDashboard/Models/Document.cs` for `Document.DocumentId`, `Document.Title`, `Document.Description`, text `Document.Category`, `Document.Tags`, `Document.OriginalFileName`, `Document.StorageKey`, `Document.ContentType`, `Document.FileExtension`, `Document.FileSizeBytes`, `Document.AvailabilityStatus`, `Document.UploaderUserId`, `Document.UploadedAtUtc`, `Document.ProjectId`, `Document.TaskId`, and `Document.UpdatedAtUtc` with the constraints defined in `data-model.md`.
- [X] T008 [P] Implement `ContosoDashboard/Models/DocumentTag.cs` for `DocumentTag.DocumentTagId`, `DocumentTag.DocumentId`, `DocumentTag.Value`, and `DocumentTag.NormalizedValue` with the bounded normalized-tag rules in `data-model.md`.
- [X] T009 [P] Implement `ContosoDashboard/Models/DocumentShare.cs` for `DocumentShare.DocumentShareId`, `DocumentShare.DocumentId`, `DocumentShare.GrantedByUserId`, `DocumentShare.RecipientUserId`, `DocumentShare.RecipientDepartment`, `DocumentShare.GrantedAtUtc`, and `DocumentShare.RevokedAtUtc` with the exactly-one-recipient and active-grant rules in `data-model.md`.
- [X] T010 [P] Implement `ContosoDashboard/Models/DocumentActivity.cs` for `DocumentActivity.DocumentActivityId`, `DocumentActivity.DocumentId`, `DocumentActivity.DocumentIdentifier`, `DocumentActivity.ActorUserId`, `DocumentActivity.Action`, `DocumentActivity.OccurredAtUtc`, and `DocumentActivity.Details` with the immutable audit rules in `data-model.md`.
- [X] T011 [P] Implement `ContosoDashboard/Models/DocumentScanJob.cs` for `DocumentScanJob.DocumentScanJobId`, `DocumentScanJob.DocumentId`, `DocumentScanJob.Operation`, `DocumentScanJob.Generation`, `DocumentScanJob.QuarantineKey`, `DocumentScanJob.Sha256`, `DocumentScanJob.Status`, `DocumentScanJob.RequestedAtUtc`, `DocumentScanJob.EnqueuedAtUtc`, `DocumentScanJob.AttemptCount`, `DocumentScanJob.CompletedAtUtc`, and `DocumentScanJob.FailureCode` with the outbox/idempotency rules in `data-model.md`.
- [X] T012 Add DbSets, relationships, delete behavior, and query indexes to `ContosoDashboard/Data/ApplicationDbContext.cs` for `Document`, `DocumentTag`, `DocumentShare`, `DocumentActivity`, and `DocumentScanJob`.
- [X] T013 Add the scoped idempotent SQL Server feature upgrade at `ContosoDashboard/Data/Schema/001-document-management.sql`, applied after existing `EnsureCreated()` initialization in `ContosoDashboard/Program.cs`.
- [X] T014 [P] Define `IDocumentStorageService` and `ILocalMalwareScanner` contracts in `ContosoDashboard/Services/IDocumentStorageService.cs` and `ContosoDashboard/Services/ILocalMalwareScanner.cs`.
- [X] T015 [P] Implement private local quarantine/final storage in `ContosoDashboard/Services/LocalDocumentStorageService.cs` using opaque generated keys and no `wwwroot` or user-derived paths.
- [X] T016 [P] Implement the ClamAV-compatible process adapter in `ContosoDashboard/Services/ClamAvMalwareScanner.cs` with shell-free execution, timeout, exit-code mapping, and fail-closed clean/infected/error outcomes.
- [X] T017 [P] Define the optional hosted dispatcher contract in `ContosoDashboard/Services/IDocumentScanJobDispatcher.cs` and implement `LocalDocumentScanWorker` to claim durable pending jobs directly in offline mode without a cloud queue.
- [X] T018 Add the offline hosted background worker, schema startup hook, storage, scanner, document, and notification service registrations to `ContosoDashboard/Program.cs` and `ContosoDashboard/appsettings.json`.
- [X] T019 [P] Implement shared document type, size, category, tag, task/project association, and safe rejection validation in `ContosoDashboard/Services/DocumentService.cs` and `ContosoDashboard/Services/IDocumentService.cs`.
- [X] T020 Add service-level current authorization helpers for owner, team lead, project manager, project member, active share, department share, and administrator scope in `ContosoDashboard/Services/DocumentService.cs`.

**Checkpoint**: Foundation ready; all user story work is blocked until schema, storage, scanner, and authorization boundaries are complete.

---

## Phase 3: User Story 1 - Upload a document safely (Priority: P1) 🎯 MVP

**Goal**: Accept independent multi-file uploads, privately stage them, create durable scan state, and expose final results only after clean screening.

**Independent Test**: Upload an allowed file with required metadata, observe per-file progress and queued status, confirm it remains inaccessible until clean, and verify invalid, infected, unavailable, or inconclusive scans are rejected safely.

### Tests for User Story 1

- [X] T021 [P] [US1] Add upload validation, boundary, and independent multi-file contract tests in `ContosoDashboard.Tests/Services/DocumentUploadTests.cs`.
- [X] T022 [P] [US1] Add clean, infected, unavailable, timed-out, and inconclusive scanner tests in `ContosoDashboard.Tests/Services/DocumentScanTests.cs`.
- [X] T023 [P] [US1] Add transactional pending-document/outbox and stale-generation tests in `ContosoDashboard.Tests/Services/DocumentScanLifecycleTests.cs`.

### Implementation for User Story 1

- [X] T024 [US1] Implement `UploadAsync` in `ContosoDashboard/Services/DocumentService.cs`, enforcing allowlists, 25,000,000-byte limits, required title/category, associations, private staging, and independent per-file results.
- [X] T025 [US1] Implement atomic pending `Document` plus `DocumentScanJob` creation in `ContosoDashboard/Services/DocumentService.cs`, using the scan-job row itself as the durable outbox record.
- [X] T026 [US1] Implement the local worker claim/scan/promotion/rejection state machine in `ContosoDashboard/Services/LocalDocumentScanWorker.cs`, using the canonical `DocumentScanJob.Operation`, `Generation`, `QuarantineKey`, and `Sha256` fields from `data-model.md`.
- [X] T027 [US1] Implement replacement staging and clean promotion while preserving the current available file during pending/failure states in `ContosoDashboard/Services/DocumentService.cs`.
- [X] T028 [US1] Implement `GetScanStatusAsync` with uploader-only status visibility and safe terminal outcomes in `ContosoDashboard/Services/DocumentService.cs`.
- [X] T029 [US1] Create the upload and status UI in `ContosoDashboard/Pages/Documents.razor` with transfer progress and independent per-file queued/rejected results.
- [X] T030 [US1] Protect the Documents page and add its navigation link in `ContosoDashboard/Pages/Documents.razor` and `ContosoDashboard/Shared/NavMenu.razor`.

**Checkpoint**: User Story 1 is complete and independently testable for safe upload, pending state, local scanning, and terminal rejection or availability.

---

## Phase 4: User Story 2 - Find and access permitted documents (Priority: P1)

**Goal**: List, filter, sort, search, preview, and download only currently available documents within the caller's current authorization scope.

**Independent Test**: Create varied available documents and verify authorized users can find, preview, and download them while unrelated users receive no list/search/discovery or content disclosure.

### Tests for User Story 2

- [ ] T031 [P] [US2] Add authorization and search-isolation tests in `ContosoDashboard.Tests/Services/DocumentAuthorizationTests.cs`.
- [ ] T032 [P] [US2] Add preview/download route authorization tests in `ContosoDashboard.Tests/Contracts/DocumentContentRouteTests.cs`.
- [ ] T033 [P] [US2] Add list/filter/sort/pagination and 500-record performance tests in `ContosoDashboard.Tests/Integration/DocumentListTests.cs`.

### Implementation for User Story 2

- [ ] T034 [US2] Implement `ListAccessibleAsync`, `GetSharedWithMeAsync`, and scoped search/filter/sort/pagination in `ContosoDashboard/Services/DocumentService.cs`.
- [ ] T035 [US2] Implement Documents browse/search/filter/sort UI in `ContosoDashboard/Pages/Documents.razor`, using only summaries returned by the authorized service.
- [ ] T036 [US2] Add authenticated `/documents/{documentId:int}/download` and `/documents/{documentId:int}/preview` routes in `ContosoDashboard/Program.cs`.
- [ ] T037 [US2] Implement authorized content retrieval and access activity in `ContosoDashboard/Services/DocumentService.cs`; map results to safe streaming, content-disposition, `nosniff`, preview formats, and `404`/`401`/`415` responses in `ContosoDashboard/Program.cs`.

**Checkpoint**: User Story 2 is complete and independently testable for isolated discovery and authorized content delivery.

---

## Phase 5: User Story 3 - Keep documents current and share them (Priority: P2)

**Goal**: Allow authorized owners and role holders to update, replace, share, revoke, and permanently delete documents with notifications and audit activity.

**Independent Test**: Exercise metadata edits, replacement, confirmed deletion, sharing, and revocation for authorized and unauthorized users, including notifications and loss of subsequent access.

### Tests for User Story 3

- [ ] T038 [P] [US3] Add owner/team-lead/project-manager/administrator mutation authorization tests in `ContosoDashboard.Tests/Services/DocumentMutationAuthorizationTests.cs`.
- [ ] T039 [P] [US3] Add sharing, revocation, replacement rollback, and permanent deletion tests in `ContosoDashboard.Tests/Services/DocumentLifecycleTests.cs`.

### Implementation for User Story 3

- [ ] T040 [US3] Implement `UpdateMetadataAsync`, `ReplaceContentAsync`, `DeleteAsync`, `ShareAsync`, and `RevokeShareAsync` in `ContosoDashboard/Services/DocumentService.cs`.
- [ ] T041 [US3] Implement share grant/revoke validation and active-recipient checks using `DocumentShare.RecipientUserId` and `DocumentShare.RecipientDepartment` in `ContosoDashboard/Services/DocumentService.cs` and enforce database constraints in `ContosoDashboard/Data/ApplicationDbContext.cs`.
- [ ] T042 [US3] Implement upload/download/preview/delete/share/revoke/metadata/replacement activity recording through `DocumentActivity.DocumentIdentifier`, `DocumentActivity.Action`, `DocumentActivity.ActorUserId`, and `DocumentActivity.Details` in `ContosoDashboard/Services/DocumentService.cs`.
- [ ] T043 [US3] Add metadata edit, replacement, delete-confirmation, share, and revoke UI behavior to `ContosoDashboard/Pages/Documents.razor`.
- [ ] T044 [US3] Send the required in-app notification after a successful share through `ContosoDashboard/Services/NotificationService.cs`; ensure revoked grants immediately stop access without requiring a notification.

**Checkpoint**: User Story 3 is complete and independently testable for controlled maintenance and revocable sharing.

---

## Phase 6: User Story 4 - Use documents with projects, tasks, and oversight (Priority: P2)

**Goal**: Integrate documents with project/task views and dashboards and provide administrator-only activity reporting.

**Independent Test**: Upload from a task, verify task-project association and project access, check dashboard summary/count, and review/delete/share activity as an administrator.

### Tests for User Story 4

- [ ] T045 [P] [US4] Add task/project association and project notification tests in `ContosoDashboard.Tests/Services/DocumentProjectTaskTests.cs`.
- [ ] T046 [P] [US4] Add dashboard recent/count and administrator-report tests in `ContosoDashboard.Tests/Services/DocumentDashboardReportTests.cs`.

### Implementation for User Story 4

- [ ] T047 [US4] Validate task-project consistency and enforce the associated project boundary in `ContosoDashboard/Services/DocumentService.cs`, using existing `Project`, `TaskItem`, and `ProjectMember` data.
- [ ] T048 [US4] Add document attach/upload access to `ContosoDashboard/Pages/TaskDetails.razor` and ensure navigation from `ContosoDashboard/Pages/Tasks.razor` remains project-consistent.
- [ ] T049 [US4] Implement `GetRecentAndCountAsync` and update `ContosoDashboard/Services/DashboardService.cs` and `ContosoDashboard/Pages/Index.razor` for five recent documents and own-upload count.
- [ ] T050 [US4] Implement administrator-only `GetAdminReportAsync` aggregation in `ContosoDashboard/Services/DocumentService.cs` for document types, active uploaders, and access patterns.
- [ ] T051 [US4] Add an administrator-authorized activity/report page in `ContosoDashboard/Pages/AdminDocumentReports.razor` and its navigation entry in `ContosoDashboard/Shared/NavMenu.razor`.
- [ ] T052 [US4] Send existing in-app notifications to project members when new project documents are added in `ContosoDashboard/Services/NotificationService.cs`.

**Checkpoint**: User Story 4 is complete and independently testable across task/project views, dashboard summaries, notifications, and administrator reports.

---

## Phase 7: Optional Hosted Azure Profile

**Purpose**: Add Azure Queue Storage/Blob Storage/Functions processing without making Azure prerequisites of offline mode.

- [ ] T053 [P] Add Azure queue/Function duplicate, stale-generation, restart, retry, and poison tests in `ContosoDashboard.Tests/Integration/AzureScanQueueTests.cs`, kept separate from offline tests and written before hosted implementations.
- [ ] T054 [P] Implement `AzureBlobDocumentStorageService` in `ContosoDashboard/Services/AzureBlobDocumentStorageService.cs` for private quarantine/final containers and opaque keys.
- [ ] T055 [P] Implement `AzureQueueScanJobDispatcher` in `ContosoDashboard/Services/AzureQueueScanJobDispatcher.cs` to publish compact `document-scan` request messages after committed outbox rows.
- [ ] T056 [P] Create the isolated-worker Azure Functions project `ContosoDocumentScanFunction/ContosoDocumentScanFunction.csproj` and startup wiring in `ContosoDocumentScanFunction/Program.cs`.
- [ ] T057 Implement the Queue Storage trigger in `ContosoDocumentScanFunction/Functions/ScanDocumentFunction.cs` with Blob quarantine read, local scanner execution, compact result publication, and idempotent handling.
- [ ] T058 Configure queue retry/dequeue and poison behavior in `ContosoDocumentScanFunction/host.json`.
- [ ] T059 Implement `AzureScanResultQueueProcessor` in `ContosoDashboard/Services/AzureScanResultQueueProcessor.cs` to consume `document-scan-results`, validate job/generation/hash, promote clean content, apply terminal state, and record scan-completion latency separately from upload acknowledgment.
- [ ] T060 Add hosted outbox dispatch, result-consumption, Blob/Queue registrations, and profile selection to `ContosoDashboard/Program.cs` so the hosted implementations are used only when explicitly enabled.
- [ ] T061 Document managed identity, private containers/queues, Azurite, Functions Core Tools, and opt-in execution in `specs/001-document-upload-management/quickstart.md`.

**Checkpoint**: Optional hosted profile is complete but remains disabled for offline training and cannot substitute for the local worker.

---

## Phase 8: Polish and Cross-Cutting Concerns

- [ ] T062 [P] Add end-to-end quickstart validation coverage for all scenarios in `specs/001-document-upload-management/quickstart.md` and `ContosoDashboard.Tests/Integration/`.
- [ ] T063 Verify cleanup of quarantine/final content and stale/rejected/failed staged files in `ContosoDashboard/Services/DocumentService.cs` and `ContosoDashboard/Services/LocalDocumentScanWorker.cs`.
- [ ] T064 Add performance indexes and bounded pagination/search implementation in `ContosoDashboard/Data/ApplicationDbContext.cs` and `ContosoDashboard/Services/DocumentService.cs`.
- [ ] T065 Harden safe error messages in `ContosoDashboard/Services/DocumentService.cs`, `ContosoDashboard/Services/ClamAvMalwareScanner.cs`, and `ContosoDashboard/Pages/Documents.razor` so scanner output, command lines, storage roots, and user-supplied paths never reach responses.
- [ ] T066 Run `dotnet build .\ContosoDashboard\ContosoDashboard.csproj` and `dotnet test .\ContosoDashboard.Tests\ContosoDashboard.Tests.csproj` from the repository root, documenting any missing test or scanner prerequisites.
- [ ] T067 Run the offline quickstart scenarios in `specs/001-document-upload-management/quickstart.md`; run optional hosted Azure scenarios only when that profile is configured, reporting skipped checks and remaining gaps.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies.
- **Foundational (Phase 2)**: Depends on Setup completion and blocks every user story.
- **User Story 1 (Phase 3)**: Depends on Foundational and is the MVP increment.
- **User Story 2 (Phase 4)**: Depends on US1's available-document and authorization contracts.
- **User Story 3 (Phase 5)**: Depends on US1/US2 service and content-access boundaries for replacement, sharing, and deletion.
- **User Story 4 (Phase 6)**: Depends on US1/US2 document lifecycle and US3 audit/activity contracts for project/task/dashboard integration.
- **Optional Hosted Azure Profile (Phase 7)**: Depends on US1's stable scan-job contract and the web app service/registration touchpoints; offline mode remains complete without it.
- **Polish (Phase 8)**: Depends on all selected stories; hosted-profile validation tasks apply only if that profile is selected.

### User Story Dependencies

- **User Story 1 (P1)**: Starts after Foundation; establishes the pending/available scan lifecycle.
- **User Story 2 (P1)**: Depends on US1's available-document and authorization contracts.
- **User Story 3 (P2)**: Depends on US1/US2 service and content-access boundaries for replacement, sharing, and deletion.
- **User Story 4 (P2)**: Depends on US1/US2 document lifecycle and US3 audit/activity contracts for task/project/dashboard integration and administrator reporting.

### Within Each User Story

- Tests, when included, are written before implementation and must fail before the corresponding implementation is complete.
- Entity and DbContext work precedes service work.
- Service authorization and validation precede page and content-route exposure.
- Core implementation precedes notifications, integration, and reporting.
- Story checkpoints validate the story independently before proceeding.

---

## Parallel Opportunities

- T002-T005 in Setup can run in parallel.
- T007-T011 entity implementation tasks can run in parallel; T012-T019 depend on the entity definitions.
- T021-T023, T031-T033, T038-T039, and T045-T046 test groups can run in parallel within their phases. Hosted tests (T053) precede implementation; T054-T056 can start in parallel, then the trigger/configuration and result processor follow their project and queue contracts.
- Tests and tasks touching separate files can run in parallel after their prerequisites; implementation tasks that edit shared files such as `DocumentService.cs`, `Documents.razor`, or `Program.cs` must be sequenced.
- Polish tasks can run in parallel only when they touch distinct files; tasks editing `DocumentService.cs` must be sequenced.

## Parallel Example: User Story 1

```text
T021 Upload validation tests
T022 Scanner outcome tests
T023 Scan lifecycle/outbox tests
T024-T030 Implement upload, lifecycle, status, and UI after the corresponding tests establish expected behavior
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Phase 1: Setup.
2. Complete Phase 2: Foundational, including schema, local storage, scanner, and offline worker.
3. Complete Phase 3: User Story 1.
4. STOP and validate the upload quickstart, size boundaries, scanner failures, pending-state visibility, and clean terminal availability.
5. Deploy or demonstrate the offline MVP; do not enable hosted Azure dependencies.

### Incremental Delivery

1. Foundation plus US1: safe offline upload and scanning.
2. Add US2: authorized discovery and content delivery.
3. Add US3: maintenance, sharing, and revocation.
4. Add US4: project/task/dashboard/oversight integration.
5. Add the optional hosted profile only after the offline increment is verified.

### Parallel Team Strategy

1. Team completes Setup and Foundational together.
2. Implement US1 upload/scanning and stabilize its service contracts.
3. Continue through US2-US4 in dependency order; parallelize tests and isolated files, not concurrent edits to shared service/UI files.
4. Optional hosted Azure work follows the stable US1 job/outbox contract.
