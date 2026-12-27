# Dynamic Form & Workflow Platform
## Main Working Document · Daily Objectives · Technical Requirements

> **Purpose:** This Markdown file is the primary working area for requirements, implementation planning, daily objectives, progress tracking, test evidence, decisions, and delivery acceptance.
>
> **Planning baseline:** Agentic coding workers are available, with a human technical lead responsible for architecture, integration, security review, and acceptance.
>
> **Initial estimate:** 120–192 engineering hours. This is a preliminary effort estimate, not a guaranteed calendar duration.
>
> **Status:** Draft / Working Document  
> **Project owner:** TBD  
> **Technical lead:** TBD  
> **Start date:** TBD  
> **Target release:** TBD

---

## 0. Working Rules

- [ ] Keep requirements, decisions, tasks, defects, and test results updated here.
- [ ] Every task should have an owner, status, estimate, and clear completion criteria.
- [ ] Agent-generated code and tests must be reviewed before merge or release.
- [ ] Client-side validation improves usability; server-side validation is authoritative.
- [ ] Testing is continuous and is a mandatory release gate—not a final optional phase.
- [ ] Do not mark a task complete until its acceptance criteria and relevant tests pass.
- [ ] Record scope changes and their impact on effort/timeline.
- [ ] Never place credentials, secrets, personal data, or production tokens in this document.

### Status Legend

| Status | Meaning |
|---|---|
| `TODO` | Not started |
| `READY` | Requirements / dependencies clear; ready to begin |
| `IN PROGRESS` | Active implementation or investigation |
| `REVIEW` | Awaiting technical / QA review |
| `BLOCKED` | Waiting on dependency, decision, or environment |
| `TESTING` | Under verification |
| `DONE` | Acceptance criteria met; evidence recorded |
| `DEFERRED` | Explicitly moved out of current scope |

---

## 1. Executive Summary

The project is a web-based dynamic form and workflow platform featuring centrally managed form templates, JSON-driven runtime form rendering, user-specific form configuration, dashboards, CRUD administration, event/action-triggered personalised email, and bulk information distribution.

The backend will use **.NET 10 LTS / ASP.NET Core**, **Microsoft SQL Server**, **JWT authentication**, **Role-Based Access Control (RBAC)**, and **Redis caching**. **NGINX** will serve frontend assets and act as reverse proxy / traffic-routing layer, with load balancing when multiple API instances are deployed. The proposed frontend is **React + Vite**. **Scalar** will provide interactive API documentation, and **SendGrid** will support email delivery.

Agentic workers may assist with scaffolding, bounded implementation tasks, documentation, test generation, and automation. Human ownership remains necessary for architecture, code review, integration, security decisions, and acceptance.

---

## 2. Objectives & Scope

### 2.1 Objectives

- [ ] Create reusable, centrally managed form templates.
- [ ] Render user-tailored forms dynamically from API-delivered JSON configuration.
- [ ] Resolve form access and configuration using identity, roles, permissions, and server-side rules.
- [ ] Support form submission, validation, persistence, lifecycle/status tracking, and auditability.
- [ ] Provide dashboards for authorised records, submission status, and operational summaries.
- [ ] Provide CRUD management for origins / sources and other required records.
- [ ] Support event/action-triggered personalised notifications.
- [ ] Support queued bulk email and information distribution with retry and delivery tracking.
- [ ] Maintain documented test cases, automated regression tests, and acceptance evidence.
- [ ] Deploy with operational documentation, health checks, and rollback guidance.

### 2.2 Current Scope

- Project scaffolding, repository setup, common patterns, facade / service boundaries, and shared components.
- JWT authentication, RBAC, API middleware, standard error responses, and logging.
- MSSQL schema, CRUD endpoints, Redis caching, and template versioning.
- JSON-driven dynamic form engine and frontend component composition.
- Dashboard and form submission workflows.
- Event/action triggers, SendGrid integration, and bulk mailing.
- Unit, integration, functional, browser automation, regression, security, performance, and UAT testing.
- NGINX configuration, deployment, documentation, and handover.

### 2.3 Out of Scope Unless Approved

- [ ] Advanced multi-tenant billing or subscription management.
- [ ] Full drag-and-drop visual form designer beyond agreed administration screens.
- [ ] Multi-region high availability / disaster recovery automation.
- [ ] Formal compliance certification or external audit programme.
- [ ] Enterprise SSO / identity federation.
- [ ] E-signature, payment, or additional third-party integrations.
- [ ] Advanced marketing campaign management beyond scoped bulk email functions.

---

## 3. Technology Stack & Libraries

| Layer | Technology | Responsibility | Status |
|---|---|---|---|
| Backend | .NET 10 LTS / ASP.NET Core | API, business logic, service layer, request handling | Proposed |
| Authentication | JWT | Token-based authentication and identity claims | Proposed |
| Authorisation | RBAC | Role/permission checks and access enforcement | Proposed |
| Database | Microsoft SQL Server (MSSQL) | Durable relational storage and transactions | Proposed |
| Distributed cache | Redis | Template/configuration and selected lookup caching | Proposed |
| Reverse proxy / web server | NGINX | Static frontend hosting, reverse proxy, routing, TLS setup; load balancing when needed | Proposed |
| Frontend | React + Vite | Dynamic form renderer, dashboards, client validation, user interaction | Proposed |
| API documentation | Scalar + OpenAPI | Interactive API documentation and endpoint exploration | Proposed |
| Email service | SendGrid | Transactional personalised mail and bulk delivery integration | Proposed |
| Backend test framework | xUnit or NUnit | Unit and integration testing | To confirm |
| Browser automation | Selenium WebDriver for .NET or Playwright for .NET | Browser workflows, UI and end-to-end testing | To confirm |
| Logging | ASP.NET Core logging / structured logging provider | Diagnostics, correlation IDs, exception investigation | To confirm |
| Data access | EF Core, Dapper, or mixed approach | Persistence and query implementation | To confirm |
| Background processing | Queue / job technology TBD | Bulk email, retries, asynchronous event processing | To confirm |

### Stack Decisions to Confirm

- [ ] Select xUnit or NUnit.
- [ ] Select Selenium WebDriver or Playwright as the primary browser automation framework.
- [ ] Select EF Core, Dapper, or a mixed data access strategy.
- [ ] Select queue/background job technology.
- [ ] Select structured logging provider and monitoring approach.
- [ ] Confirm production hosting topology, TLS termination, secrets management, backups, and rollback.

> **Note:** Selenium is a browser automation framework/tool suite with language bindings, not merely a single library. Playwright for .NET is a modern alternative. Choose one primary E2E framework to reduce duplicate maintenance.

---

## 4. Functional Requirements

| ID | Capability | Requirement | Status |
|---|---|---|---|
| FR-01 | Form templates | Create, read, update, publish, archive, and version reusable form templates | TODO |
| FR-02 | Dynamic forms | Render forms from validated JSON: fields, sections, controls, layout, options, visibility, and rules | TODO |
| FR-03 | User-specific configuration | Resolve allowed form configuration and data using identity, role, context, and server rules | TODO |
| FR-04 | Form handling | Validate, process, persist, and track submissions; return a clear result | TODO |
| FR-05 | Dashboards | Show authorised summaries, records, statuses, and operational metrics | TODO |
| FR-06 | Origins CRUD | Create, read, update, delete/archive origins or source records, with metadata and audit | TODO |
| FR-07 | Event/action triggers | Trigger actions on form submission, record changes, status transitions, or bulk operations | TODO |
| FR-08 | Personalised email | Populate approved email templates from trusted recipient and form data | TODO |
| FR-09 | Bulk mailing | Queue, batch, rate-limit, retry, and track bulk delivery outcomes | TODO |
| FR-10 | Administration | Manage templates, roles, origins, notification templates, and settings | TODO |
| FR-11 | API documentation | Publish OpenAPI-backed Scalar documentation in approved environments | TODO |
| FR-12 | Auditability | Record important administrative and workflow actions with actor and timestamp | TODO |

---

## 5. Dynamic Form Rendering & Composition

### 5.1 Responsibility Boundaries

- **API server:** Determines which template, configuration, and data the user may receive.
- **Frontend:** Composes and renders forms from registered, known UI component types.
- **Server:** Remains authoritative for permissions, business rules, validation, and trusted values.
- **Database:** Stores templates, versions, submissions, and relevant audit data.
- **Cache:** Improves retrieval performance but is not the durable source of truth.

### 5.2 Runtime Flow

1. [ ] User authenticates and requests a form or workflow.
2. [ ] API validates JWT and authorises the form, action, and data scope.
3. [ ] API resolves the active template/version and applies server-side user/role/context rules.
4. [ ] API returns approved JSON configuration and permitted data.
5. [ ] Frontend maps known field types to registered UI components and renders sections/layout.
6. [ ] Client performs usability validation and submits payload plus template/version reference.
7. [ ] API independently validates schema, permissions, and business rules.
8. [ ] API persists the submission transactionally and returns a standard response.
9. [ ] Successful business events enqueue notification or downstream work.
10. [ ] Background processing handles email, retries, and delivery outcomes.

### 5.3 Illustrative JSON Configuration

```json
{
  "formId": "employee-review",
  "version": 1,
  "title": "Employee Performance Review",
  "sections": [
    {
      "id": "employee-information",
      "title": "Employee Information",
      "fields": [
        {
          "name": "employeeName",
          "type": "text",
          "label": "Employee Name",
          "readOnly": true,
          "valueSource": "server"
        },
        {
          "name": "performanceRating",
          "type": "select",
          "label": "Performance Rating",
          "required": true,
          "options": [1, 2, 3, 4, 5]
        },
        {
          "name": "remarks",
          "type": "textarea",
          "label": "Remarks",
          "required": false,
          "maxLength": 2000
        }
      ]
    }
  ]
}
```

### 5.4 Form Engine Tasks

- [ ] Define JSON schema and configuration version.
- [ ] Define supported field types and component registry.
- [ ] Define section, layout, grouping, and conditional visibility rules.
- [ ] Define validation metadata and server-side rule mapping.
- [ ] Define read-only and server-sourced value behaviour.
- [ ] Define template publication, versioning, and compatibility policy.
- [ ] Define error behaviour for malformed or unsupported configurations.
- [ ] Ensure JSON cannot execute arbitrary scripts or untrusted expressions.
- [ ] Preserve template version/reference with each submission.

---

## 6. Proposed Architecture & Data Flow

```mermaid
flowchart TD
    U[User / Browser] --> N[NGINX: Static Hosting + Reverse Proxy]
    N --> F[React Frontend: Dynamic Form Renderer + Dashboard]
    F --> A[.NET 10 API]
    A --> J[JWT Authentication]
    J --> R[RBAC / Permission Enforcement]
    R --> V[Schema + Business Rule Validation]
    V --> D[(MSSQL: Templates, Versions, Submissions, Audit)]
    V --> C[(Redis: Selected Cache Data)]
    D --> A
    C --> A
    A --> F
    A --> Q[Background Queue / Worker]
    Q --> S[SendGrid]
    S --> E[Delivery Status / Logs]
    A --> SC[Scalar / OpenAPI Documentation]
```

### Architecture Tasks

- [ ] Define solution and project boundaries.
- [ ] Define controller/endpoint, service, repository, and facade responsibilities.
- [ ] Define DTOs, API contracts, error contract, and validation strategy.
- [ ] Define database entities, indexes, constraints, and migrations.
- [ ] Define Redis cache keys, TTLs, invalidation, and fallback behaviour.
- [ ] Define notification event contract and background job lifecycle.
- [ ] Define health/readiness checks, monitoring, and operational logging.
- [ ] Define deployment topology and whether multiple API instances are required.

### Operational Notes

- NGINX load balancing is useful when multiple healthy API instances are deployed; a single instance still benefits from reverse proxy and static hosting.
- Use HTTPS in production and configure forwarded headers / proxy trust correctly.
- Redis outage behaviour must be documented; MSSQL remains authoritative for durable records.
- Bulk email should be queued and processed asynchronously, not block form submission.
- Define deployment rollback, database backup, migration, and smoke-test procedures.

---

## 7. Security, Validation & Error Handling

| ID | Requirement | Acceptance / Status |
|---|---|---|
| SEC-01 | JWT signature, issuer, audience, expiry, and relevant claims are validated | TODO |
| SEC-02 | RBAC enforced at API/service boundaries; default deny | TODO |
| SEC-03 | Client validation provides immediate usability feedback | TODO |
| SEC-04 | Server independently validates all incoming data and business rules | TODO |
| SEC-05 | Unknown field types / unsafe JSON configuration are rejected | TODO |
| SEC-06 | Database access uses parameterised queries / safe ORM patterns | TODO |
| SEC-07 | Centralised exception handling and standard error response contract | TODO |
| SEC-08 | No stack traces, secrets, SQL internals, or tokens exposed to users | TODO |
| SEC-09 | Logs include useful correlation IDs and avoid unnecessary sensitive data | TODO |
| SEC-10 | Duplicate submission / idempotency behaviour is defined where required | TODO |
| SEC-11 | Email recipient, template, and bulk-send access are validated | TODO |
| SEC-12 | Hidden/read-only frontend fields are not trusted as security controls | TODO |

### Example Error Response

```json
{
  "type": "https://example.org/problems/validation",
  "title": "Request validation failed",
  "status": 400,
  "code": "VALIDATION_FAILED",
  "traceId": "correlation-id",
  "errors": {
    "performanceRating": ["A rating is required."]
  }
}
```

> Illustrative only. Confirm the actual error contract and status-code conventions during API design.

---

## 8. Quality Assurance & Testing Strategy

> **Testing is a primary project objective and mandatory release gate.** Test cases should be derived from requirements and acceptance criteria throughout implementation. Agent-generated tests require review for correctness, coverage, meaningful assertions, and independence.

### 8.1 Testing Matrix

| Test Level | Tool / Method | Scope | Status |
|---|---|---|---|
| Unit | xUnit or NUnit | Services, business rules, validators, config parsing, mapping, edge cases | TODO |
| API integration | ASP.NET Core integration test setup | Routes, auth, RBAC, validation, persistence, error contract | TODO |
| Database | Controlled test database / fixtures | Constraints, transactions, migrations, data isolation | TODO |
| Frontend component | React test tooling TBD | Field components, JSON mapping, visibility, validation, errors | TODO |
| Browser E2E | Selenium WebDriver for .NET or Playwright for .NET | Login, navigation, dynamic forms, input, submission, confirmation | TODO |
| Functional | Documented manual and automated cases | Business workflow and expected behaviour | TODO |
| Regression | Automated repeatable suite | Existing features after changes | TODO |
| Security | Threat-oriented tests and approved scans | JWT/RBAC, injection, unsafe config, data leakage, abuse | TODO |
| Performance | Load test tool TBD | API latency, concurrency, rendering, Redis, bulk email | TODO |
| UAT | Stakeholder-led execution | Business acceptance, usability, outputs, sign-off | TODO |

### 8.2 Test Case Lifecycle

1. [ ] Link test case to requirement and acceptance criterion.
2. [ ] Define objective, preconditions, test data, priority, and environment.
3. [ ] Write reproducible steps and expected results.
4. [ ] Review the test for coverage and automation suitability.
5. [ ] Execute and record Pass / Fail / Blocked / Not Run.
6. [ ] Link failures to defects with severity and evidence.
7. [ ] Retest fixes and execute relevant regression cases.
8. [ ] Retain test run evidence and release acceptance summary.

### 8.3 Test Case Template

| Field | Value |
|---|---|
| Test Case ID | `TC-XXX-000` |
| Requirement ID | `FR-XX / SEC-XX` |
| Title / Objective | TBD |
| Priority / Risk | Critical / High / Medium / Low |
| Preconditions | TBD |
| Test data | TBD |
| Steps | TBD |
| Expected result | TBD |
| Actual result | TBD |
| Status | TODO / PASS / FAIL / BLOCKED |
| Defect reference | TBD |
| Automation reference | TBD |
| Evidence | Log / screenshot / report link |
| Tester / Acceptance owner | TBD |

### 8.4 Initial Test Case Catalogue

| Test ID | Scenario | Expected Result | Status |
|---|---|---|---|
| TC-FORM-001 | Render valid JSON template | Supported fields and sections render correctly | TODO |
| TC-FORM-002 | Malformed JSON / unknown field type | Template rejected or safely marked invalid; no unsafe execution | TODO |
| TC-FORM-003 | User requests form without permission | Access denied; protected data not disclosed | TODO |
| TC-VAL-001 | Required field blank in browser | Clear validation feedback; normal submission blocked | TODO |
| TC-VAL-002 | Client bypassed; invalid API payload sent | Server rejects payload with structured validation error | TODO |
| TC-API-001 | Submit valid form | Validation and persistence succeed; documented response returned | TODO |
| TC-API-002 | Database/dependency failure | Safe error response, correlation ID, diagnostic log | TODO |
| TC-CRUD-001 | Origin create/read/update/archive | CRUD, validation, permissions, and audit behave correctly | TODO |
| TC-CACHE-001 | Published template changes after cache retrieval | Cache invalidation/versioning returns intended version | TODO |
| TC-EMAIL-001 | Successful submission triggers personalised email | Correct recipient/template/data queued and tracked | TODO |
| TC-EMAIL-002 | Bulk email transient provider failure | Safe retry, observable failure, duplicate protection as designed | TODO |
| TC-E2E-001 | Browser completes form workflow | Form loads, accepts valid input, submits, and confirms | TODO |
| TC-SEC-001 | Cross-role / cross-record access attempt | API denies unauthorised access | TODO |
| TC-REG-001 | Regression suite after change | Required existing scenarios continue to pass | TODO |

### 8.5 Release Acceptance Gates

- [ ] All agreed critical/high-priority test cases pass, or exceptions are formally approved.
- [ ] No unresolved critical/high severity defects.
- [ ] Client and server validation are verified independently.
- [ ] JWT and RBAC access boundaries are tested.
- [ ] Dynamic rendering and submission work across supported configurations.
- [ ] Regression suite executed; results retained.
- [ ] UAT completed and stakeholder sign-off recorded.
- [ ] Deployment, rollback, monitoring, and backup instructions reviewed.

---

## 9. Agentic Worker Model & Governance

| Worker / Role | Work Packages | Review / Control |
|---|---|---|
| Architecture / scaffold worker | Solution structure, shared patterns, base templates, API contracts | Technical lead approves architecture and conventions |
| Backend worker | CRUD, service/repository code, validation, cache, auth integration | Review security, transactions, tests, and API consistency |
| Frontend worker | React components, JSON renderer, dashboard, client validation | Review component allowlist, accessibility, and data trust |
| Testing worker | Test case drafts, unit/API tests, browser automation, regression | Human review confirms tests match requirements and cover negative/security cases |
| Documentation worker | Scalar/OpenAPI descriptions, setup, test reports, runbooks | Verify docs against actual implementation |
| QA / review worker | Code review support, gap analysis, check execution, defect summary | Independent review where possible; no self-approval of release |
| Human technical lead / orchestrator | Task decomposition, decisions, integration, release, acceptance | Own architecture, merge approval, security and release readiness |

### Agentic Workflow Controls

- [ ] Use bounded tasks with explicit inputs, outputs, and acceptance criteria.
- [ ] Keep shared API contracts and conventions current.
- [ ] Use isolated branches/worktrees for parallel implementation where practical.
- [ ] Avoid conflicting edits to shared files or schemas.
- [ ] Require automated build/test checks before review.
- [ ] Require human review for security-sensitive code and production changes.
- [ ] Track generated tests and verify they assert real requirements.
- [ ] Do not grant production credentials or unrestricted deployment access to workers.
- [ ] Keep an auditable task/decision log.

---

## 10. Development Timeline in Engineering Hours

**Planning range: 120–192 engineering hours** for a bounded first release with agentic coding assistance and a technical lead. Scope, team capacity, environment, and stakeholder response time affect elapsed calendar duration.

| Phase | Activity | Estimate (Hours) | Key Output | Status |
|---|---|---:|---|---|
| 1 | Project scaffolding, repository, environment setup | 6–10 | Buildable .NET/React skeleton, config, conventions | DONE |
| 2 | Architecture, facade pattern, base templates/shared components | 8–14 | Approved structure, API contracts, reusable foundation | TODO |
| 3 | JWT authentication, RBAC, middleware | 10–16 | Secured API foundation and access policy | TODO |
| 4 | Database schema, API CRUD, Redis integration | 12–20 | Persistence, CRUD endpoints, cache strategy | TODO |
| 5 | JSON dynamic form engine and template resolution | 18–28 | Versioned template/config API and form model | TODO |
| 6 | Frontend composition, dashboards, client validation | 16–24 | Dynamic React forms, dashboard, submission UX | TODO |
| 7 | Event/action triggers, SendGrid, bulk mailing | 10–16 | Notification templates, queued triggers, delivery tracking | TODO |
| 8 | Unit, API, test-case, and browser automation | 20–32 | Test suite, E2E workflows, traceable test cases | TODO |
| 9 | Regression, security, performance testing, UAT support | 12–20 | QA report, defects/retests, acceptance evidence | TODO |
| 10 | NGINX deployment, documentation, production handover | 8–12 | Deployment setup, runbook, smoke test, handover | TODO |
|  | **TOTAL** | **120–192** | **Indicative engineering effort** |  |

### Timeline Notes

- [ ] Confirm task dependencies and worker availability.
- [ ] Identify parallel work packages and integration checkpoints.
- [ ] Reserve time for review, defect correction, and stakeholder acceptance.
- [ ] Track actual hours and compare against estimate.
- [ ] Re-estimate when requirements or deployment scope changes.

> The total is project engineering effort across tasks, not guaranteed elapsed wall-clock time. Parallel workers reduce elapsed time only where tasks are independent and review/integration capacity is available.

---

## 11. Daily Objective Tracker

> Duplicate this section for each working day. Keep daily tasks small, testable, and linked to a phase or requirement.

### Daily Log – `YYYY-MM-DD`

**Daily objective:**  
`Describe the outcome to achieve today, not just the activity.`

**Planned focus / phase:**  
`Phase / requirement IDs`

**Available engineering time:**  
`___ hours`

**Workers assigned:**  
`Human lead / Backend / Frontend / QA / Documentation / Other`

| Task ID | Objective / Task | Owner / Worker | Est. Hours | Status | Acceptance / Evidence |
|---|---|---|---:|---|---|
| D-001 | TBD | TBD |  | TODO | TBD |
| D-002 | TBD | TBD |  | TODO | TBD |
| D-003 | TBD | TBD |  | TODO | TBD |

**Completed today**
- [ ] TBD

**Tests run / results**
- [ ] TBD

**Issues / blockers**
- [ ] TBD

**Decisions made**
- [ ] TBD

**Carry forward**
- [ ] TBD

**Actual hours:** `___`  
**Daily completion:** `___%`  
**Review / sign-off:** `TBD`

---

## 12. Weekly Objective & Progress Tracker

### Week / Iteration `#`

**Primary outcome:**  
`One measurable milestone`

| Objective | Requirement / Phase | Owner | Planned Hours | Actual Hours | Status | Evidence / Notes |
|---|---|---|---:|---:|---|---|
| OBJ-01 | TBD | TBD |  |  | TODO | TBD |
| OBJ-02 | TBD | TBD |  |  | TODO | TBD |
| OBJ-03 | TBD | TBD |  |  | TODO | TBD |

### Weekly Review

- **Completed objectives:** TBD
- **Incomplete objectives and reasons:** TBD
- **Tests passed / failed:** TBD
- **Defects opened / closed:** TBD
- **Estimate variance:** TBD
- **Blockers / dependencies:** TBD
- **Scope or architecture changes:** TBD
- **Next week's primary objective:** TBD
- **Review owner:** TBD

---

## 13. Milestones & Deliverables

| Milestone | Deliverables / Exit Evidence | Status |
|---|---|---|
| M1 – Foundation ready | Repository, scaffolding, architecture decisions, conventions, build/run guide, API contracts | TODO |
| M2 – Secure backend foundation | JWT/RBAC, middleware, schema, logging, error contract, initial API docs | TODO |
| M3 – Core data and template API | CRUD, JSON template/version management, cache strategy, integration tests | TODO |
| M4 – Dynamic UI ready | React form renderer, component registry, dashboards, client validation, submission UX | TODO |
| M5 – Workflow and notification ready | Event/action triggers, SendGrid, queue/retry/delivery tracking, bulk processing | TODO |
| M6 – QA evidence ready | Test catalogue, unit/API/E2E suites, regression results, security/performance findings | TODO |
| M7 – Acceptance approved | UAT results, acceptance criteria, release decision, risk approvals | TODO |
| M8 – Production handover | NGINX config, migration/rollback guide, health checks, monitoring, documentation | TODO |

---

## 14. Risks, Assumptions & Controls

| Risk / Assumption | Mitigation / Control | Status |
|---|---|---|
| Requirements change during implementation | Baseline requirements, track change requests, estimate impact | TODO |
| Agent-generated code inconsistent or insecure | Common conventions, bounded tasks, checks, human review, protected branches | TODO |
| Frontend config treated as trusted | Server schema, permission, business-rule, and data validation | TODO |
| Template changes break existing submissions | Versioning, compatibility policy, preserve submitted version, regression tests | TODO |
| Redis stale data / outage | TTL, invalidation, version-aware keys, graceful fallback, MSSQL authoritative | TODO |
| SendGrid throttling / failure | Queue, batch/rate limit, backoff, idempotency strategy, tracking | TODO |
| Tests give false confidence | Requirement traceability, negative tests, independent review, realistic test data | TODO |
| NGINX/API deployment misconfiguration | Environment-specific config, HTTPS, health checks, smoke test, rollback | TODO |
| Estimate mistaken for guaranteed delivery date | Label as effort estimate; schedule dependencies and acceptance separately | TODO |

---

## 15. Definition of Done

A task or feature may be marked `DONE` only when:

- [ ] It meets the approved requirement and API/UI contract.
- [ ] Code is reviewed and follows project conventions.
- [ ] Build and applicable static checks pass.
- [ ] Relevant unit and integration tests are included and pass.
- [ ] Client validation and authoritative server validation are implemented as applicable.
- [ ] Security, permissions, data privacy, and error behaviour have been reviewed.
- [ ] API / user / admin documentation is updated where needed.
- [ ] Relevant automated regression and browser tests pass.
- [ ] Defects are resolved or explicitly accepted by the release owner.
- [ ] Acceptance criteria and UAT results are recorded where applicable.
- [ ] Deployment, monitoring, backup/rollback, and handover requirements are satisfied.

---

## 16. Decision Log

| Decision ID | Date | Decision / Question | Options Considered | Chosen Option | Owner | Rationale / Impact |
|---|---|---|---|---|---|
| ADR-001 | TBD | Frontend framework | React/Vite or alternatives | TBD | TBD |
| ADR-002 | TBD | Data access | EF Core / Dapper / mixed | TBD | TBD |
| ADR-003 | TBD | Test framework | xUnit / NUnit | TBD | TBD |
| ADR-004 | TBD | Browser automation | Selenium / Playwright | TBD | TBD |
| ADR-005 | TBD | Background processing | Queue/job options | TBD | TBD |
| ADR-006 | TBD | JSON form schema/version policy | Options TBD | TBD | TBD |
| ADR-007 | TBD | Production topology and TLS | Options TBD | TBD | TBD |

---

## 17. Defect & Issue Tracker

| Defect ID | Date | Area | Description | Severity | Owner | Status | Test / Evidence | Resolution |
|---|---|---|---|---|---|---|---|---|
| BUG-001 | TBD | TBD | TBD | TBD | TBD | TODO | TBD | TBD |

### Severity Guide

- **Critical:** Security breach, data loss, system-wide outage, or release-blocking failure.
- **High:** Major feature unavailable or serious integrity/security issue with no acceptable workaround.
- **Medium:** Significant issue with a workaround or limited impact.
- **Low:** Minor UI, wording, or non-blocking behaviour.

---

## 18. Scope Change Log

| Change ID | Date | Request / Reason | Impacted Requirements | Effort / Timeline Impact | Decision | Owner |
|---|---|---|---|---|---|---|
| CR-001 | TBD | TBD | TBD | TBD | Pending | TBD |

---

## 19. Release Readiness Checklist

### Product & Functionality
- [ ] All agreed in-scope features implemented.
- [ ] Form template lifecycle and versioning verified.
- [ ] User-specific form access and configuration verified.
- [ ] CRUD, dashboard, and submission workflows accepted.
- [ ] Event/action triggers and personalised email verified.

### Quality & Security
- [ ] Critical/high test cases passed or approved exception recorded.
- [ ] No unresolved critical/high defects.
- [ ] JWT and RBAC security checks passed.
- [ ] Server-side validation verified independently of frontend.
- [ ] Regression suite passed.
- [ ] Performance/security findings reviewed.

### Operations & Handover
- [ ] Production configuration and HTTPS verified.
- [ ] Database migration and backup procedure tested.
- [ ] Redis/cache failure behaviour documented.
- [ ] Health checks, logs, and monitoring available.
- [ ] Rollback and recovery instructions documented.
- [ ] Scalar/API docs and user/admin documentation updated.
- [ ] UAT sign-off recorded.

**Release decision:** `GO / NO-GO / CONDITIONAL`  
**Decision owner:** `TBD`  
**Date:** `TBD`  
**Outstanding accepted risks:** `TBD`

---

## 20. Immediate Next Actions

- [ ] Confirm MVP feature boundaries and stakeholder acceptance owners.
- [ ] Confirm React/Vite frontend and API contract approach.
- [ ] Confirm xUnit/NUnit and Selenium/Playwright choice.
- [ ] Confirm ORM/data access and background job/queue technology.
- [ ] Define JSON schema, field component registry, and template versioning.
- [ ] Create repository scaffolding and CI build/test checks.
- [ ] Create first architecture decision records and task breakdown.
- [ ] Start daily objective tracking using Section 11.

---

### Daily Log – `2026-12-22`

**Daily objective:**  
Deliver a buildable, tested solution skeleton so every later phase starts from a green build.

**Planned focus / phase:**  
Phase 1 — project scaffolding, repository, environment setup.

**Available engineering time:**  
`not recorded`

**Workers assigned:**  
Human lead / Backend / Frontend / QA

| Task ID | Objective / Task | Owner / Worker | Est. Hours | Status | Acceptance / Evidence |
|---|---|---|---:|---|---|
| D-001 | Solution, layered projects, references, central package management | Backend | 3 | DONE | `dotnet build PMS.sln` → 0 warnings, 0 errors |
| D-002 | API foundation: Serilog, correlation ids, problem details, health checks, OpenAPI/Scalar | Backend | 3 | DONE | Live smoke test: `/health/live` 200, `/api/system/info` 200, 404 → `application/problem+json` |
| D-003 | JWT/RBAC wiring with deny-by-default posture | Backend | 1 | DONE | Empty `Jwt:SigningKey` rejects all tokens by design |
| D-004 | EF Core + Redis + SendGrid composition with LocalDB and in-process cache fallbacks | Backend | 2 | DONE | `AddInfrastructure` resolves without Redis or SQL at startup |
| D-005 | Appraisal state machine from the PMS flow chart | Backend | 2 | DONE | 8 unit tests; `/api/system/appraisal-states` returns 12 states |
| D-006 | React 19 + Vite shell consuming the API | Frontend | 2 | DONE | `npm run lint` and `npm run build` clean |
| D-007 | NGINX config, CI workflow, README, AGENTS.md | Documentation | 2 | DONE | `.github/workflows/ci.yml`, `deploy/nginx/pms.conf` |

**Completed today**
- [x] `PMS.sln` with Domain → Application → Infrastructure → Api and two xUnit projects.
- [x] Analyzer gates: warnings-as-errors, `latest-recommended`, `CA1848` enforced via `[LoggerMessage]`.
- [x] Problem-details error contract with `code` and `traceId`; status-code pages for 404/405.
- [x] Correlation id middleware reusing or generating `X-Correlation-Id`.
- [x] Liveness and readiness probes; readiness includes the database check.
- [x] React shell rendering API status and the appraisal workflow table.

**Tests run / results**
- [x] `dotnet test PMS.sln` → 13 passed, 0 failed (8 unit, 5 integration).
- [x] `npm run lint` → 0 warnings, 0 errors. `npm run build` → success.
- [x] Live smoke test against `http://localhost:5278` for health, system info, states, OpenAPI, Scalar, 404 and correlation echo.

**Issues / blockers**
- [x] `NU1903` on transitive `Microsoft.Bcl.Cryptography` 10.0.2 — pinned to 10.0.16 centrally.
- [x] `CA1707` could not be suppressed through `Directory.Build.targets` (the `EndsWith('.Tests')` condition evaluates to `False`); set per test project instead.

**Decisions made**
- [x] ADR-003 test framework: **xUnit** (SDK default, `dotnet new xunit`).
- [x] ADR-002 data access: **EF Core** for writes and simple reads; Dapper may be added later for reporting queries.
- [x] Controllers over minimal APIs, so each module keeps a clear file boundary for parallel workers.
- [x] Classic `PMS.sln` rather than the .NET 10 default `.slnx`, for tooling compatibility.

**Carry forward**
- [ ] Confirm ADR-001 (frontend), ADR-004 (browser automation), ADR-005 (queue technology).
- [ ] Phase 2: facade/service boundaries, API contracts, base templates and shared components.
- [ ] First EF Core migration once the first aggregate is modelled.

**Actual hours:** `not recorded`  
**Daily completion:** `100%` of Phase 1  
**Review / sign-off:** `TBD`

---

### Daily Log – `2026-12-26`

**Daily objective:**  
Continue the forms skeleton in Domain and API with no frontend: give the server-rendered pages a real
browser session and a working submission, so a form can be filled in and stored without the React app.

**Planned focus / phase:**  
Phase 5 — JSON dynamic form engine and template resolution; Phase 3 — authentication.

**Available engineering time:**  
`not recorded`

**Workers assigned:**  
Human lead / Backend / QA

| Task ID | Objective / Task | Owner / Worker | Est. Hours | Status | Acceptance / Evidence |
|---|---|---|---:|---|---|
| D-001 | Cookie scheme `PmsCookie` beside bearer auth, without changing API 401 behaviour | Backend | 2 | DONE | `PmsSmart` policy scheme is the default authenticate scheme; `DefaultChallengeScheme` stays `JwtBearer`. Live: `/api/forms/templates` and an unmatched route both 401 |
| D-002 | Browser sign-in reusing the passwordless link | Backend | 2 | DONE | `GET/POST /forms/sign-in`, `GET /forms/sign-in/complete`, `POST /forms/sign-out`; cookie carries `sub`/`email`/`name`/`role`/`sid` |
| D-003 | `POST /forms/{id}` submission with antiforgery and per-field errors | Backend | 3 | DONE | Validated through `IFormService`; redirects to `/forms/submissions/{id}`; rejected answers re-render with errors and typed values |
| D-004 | Tests for the cookie flow | QA | 2 | DONE | 9 new integration tests in `FormCookieSignInTests`; suite 100 passed, 0 failed |

**Completed today**
- [x] `PmsCookieDefaults` and the cookie registration in `AuthenticationSetup`.
- [x] `FormsSignInController` with the address form, sent page, complete endpoint and sign-out.
- [x] `FormAnswerReader` mapping posted HTML to the answer object the schema validates.
- [x] `FormTemplateView.Errors`/`Values` so a rejected form comes back filled in.
- [x] Views `FormsSignIn/{Index,Sent,Failed}` and `FormsView/Submission`, plus the layout's sign-in state.
- [x] `Auth:MagicLinkBaseUrl` in `appsettings.Development.json` points at the skeleton complete endpoint.

**Tests run / results**
- [x] `dotnet build PMS.sln` → 0 warnings, 0 errors.
- [x] `dotnet test PMS.sln` → 100 passed, 0 failed (34 unit, 66 integration).
- [x] Live smoke test on `http://localhost:5278`: sign-in page 200, link emailed, complete 302 with
      `pms.auth`, submit button enabled, `POST /forms/{id}` 302 to the confirmation, answer shown,
      submission visible to an administrator through `/api/forms/submissions`.

**Issues / blockers**
- [x] `SameSiteMode` was ambiguous between `Microsoft.Net.Http.Headers` and `Microsoft.AspNetCore.Http`;
      the header namespace is now qualified at the one use.
- [x] `CA1859` on `IDictionary` parameters in `FormAnswerReader`; narrowed to `Dictionary`.
- [x] `FormViewTests` asserted `<button type="submit" disabled>`; Razor renders `disabled="disabled"`.

**Decisions made**
- [x] The cookie is a second scheme, not a replacement: bearer stays the challenge scheme so API clients
      keep 401 semantics, and the policy scheme selects per request.
- [x] `GET /forms/{id}` stays anonymous; only submitting needs a session, which keeps published
      templates as public as the API already makes them.
- [x] Antiforgery is enforced on both POST endpoints rather than relying on `SameSite` alone.

**Carry forward**
- [ ] Template versioning: create version 2 from a published template without touching version 1.
- [ ] Conditional visibility and layout/grouping rules in `FormSchema`.
- [ ] Node.js is still absent, so `web/` cannot build; the React sign-in page is untested.

**Actual hours:** `not recorded`  
**Daily completion:** `100%` of the planned tasks  
**Review / sign-off:** `TBD`

---

*End of working document. Keep this file as the project's evolving source of truth; update status, decisions, test evidence, and estimates as implementation progresses.*
