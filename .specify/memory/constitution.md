<!--
Sync Impact Report
Version change: template/unratified -> 1.0.0 (initial adoption)
Modified principles: placeholders -> I. Training-Only Scope; II. Layered Architecture;
  III. Authorization and Data Isolation; IV. Offline-First; V. Verifiable Changes
Added sections: Additional Constraints; Development Workflow
Removed sections: none
Follow-up TODO: Confirm the original ratification date.
-->

# ContosoDashboard Constitution

## Core Principles

### I. Training-Only Scope
ContosoDashboard and its architecture are educational examples, not production
software. Changes MUST preserve the repository's training purpose and MUST NOT
describe mock authentication, sample data, or simplified security controls as
production-ready. Any requirement to make the application production-ready must
be explicit and separately planned.

### II. Layered Architecture
Application pages MUST use the service layer for business operations rather than
embedding database access in UI components. Services, data models, and
`ApplicationDbContext` MUST remain separated by responsibility and be registered
through dependency injection. Changes MUST follow the existing async patterns for
database and service operations.

### III. Authorization and Data Isolation
Protected pages MUST retain authentication enforcement. User-scoped data
operations MUST verify the caller's access in the service layer, not rely solely
on UI visibility or caller-supplied identifiers. Role-based behavior MUST follow
the existing role hierarchy. The mock account-selection login is for training
only and MUST NOT be treated as real identity verification.

### IV. Offline-First
Core training functionality MUST run locally without a cloud subscription or
external service dependency. New infrastructure integrations MUST be explicitly
required and designed so they do not silently become prerequisites for the
offline training workflow. Abstractions for future integrations are appropriate
when they solve a concrete need without complicating current behavior.

### V. Verifiable Changes
Changes MUST preserve existing behavior outside their stated scope and MUST be
validated with the narrowest relevant build or tests available. New or changed
behavior MUST have focused verification where practical. Build failures and
validation warnings relevant to a change MUST be reported rather than hidden.

## Additional Constraints

- Follow the existing ASP.NET Core, Blazor Server, Entity Framework Core, and
  SQL Server LocalDB project configuration. The project file is authoritative for
  the target framework and package versions.
- Keep user-facing behavior and authorization consistent with the seeded roles
  and the service-level access checks.
- Do not introduce cloud service dependencies into the offline training setup.
- Treat README limitations and security caveats as part of the product contract;
  update directly related documentation when behavior changes.

## Development Workflow

- Use Spec Kit artifacts to develop substantial features: define user value and
  acceptance scenarios, create a technical plan, and derive implementation tasks.
- Keep changes focused; avoid unrelated refactoring and unnecessary dependencies.
- Validate changes with the applicable build and tests. If the repository lacks
  a relevant test, describe the verification performed and any remaining risk.
- Review changes for training scope, access control, and consistency with the
  layered architecture before considering them complete.

## Governance

This constitution guides feature specifications, implementation plans, code
changes, and reviews for ContosoDashboard. Amendments require a clear rationale,
maintainer review, and an update to the version and amendment date below.
Versioning follows semantic intent: MAJOR for incompatible principle changes,
MINOR for new or materially expanded principles or sections, and PATCH for
clarifications that do not change policy. Reviews MUST flag deviations from
these principles and either correct them or document an approved exception.

**Version**: 1.0.0 | **Ratified**: TODO(RATIFICATION_DATE): confirm original adoption date | **Last Amended**: 2026-12-28
