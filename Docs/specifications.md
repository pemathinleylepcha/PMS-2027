# PMS-2027 — Specifications

> Consolidated specification for the **Performance Management System (PMS)** built on the
> **Dynamic Form & Workflow Platform**.
>
> Derived from `./Docs` (see [Sources](#14-sources)). Where the source documents disagree or leave a
> choice open, this file records the open decision rather than inventing an answer.

| Field | Value |
|---|---|
| Project | PMS-2027 — Faculty Performance Management System |
| Platform | Dynamic Form & Workflow Platform (JSON-driven forms) |
| Status | Draft — requirements and estimates require stakeholder confirmation |
| Effort estimate | 120–192 engineering hours (preliminary, not a calendar commitment) |
| Owner / Technical lead / Start / Target release | TBD |

---

## 1. What the system is

Two layers, one product:

1. **The platform** — a generic, centrally managed dynamic form and workflow engine. Form templates are
   stored as versioned JSON, resolved per user by the API, and rendered at runtime by a React frontend
   from a whitelist of known component types.
2. **The PMS workflow** — the first concrete business process running on that platform: the faculty
   self-appraisal and score-moderation cycle for SMU / SMIMS.

The platform is the reusable asset; the PMS appraisal cycle is the delivery that proves it.

### 1.1 PMS business workflow

```mermaid
flowchart TD
    A[Faculty — Self-Appraisal<br/>form + supporting documents] --> B[Submission to HOD / Reporting Manager]
    B --> C[HOD — Review, Assessment & Scoring<br/>plus face-to-face discussion]
    C --> D[Assessment returned to Faculty]
    D --> E{Faculty decision on score}
    E -->|ACCEPTED| F[Forward to HR]
    E -->|REJECTED<br/>reasons recorded| G[Dean, SMIMS — Intervention<br/>resolves faculty/HOD score differences]
    G --> F
    F --> H[HR — Moderation of Scores<br/>Bell Curve distribution]
    H --> I[Presentation to Dean, SMIMS]
    I --> J[Normalization & Finalization<br/>scores and grading distribution]
    J --> K[Presentation to Vice Chancellor, SMU]
    K --> L[Finalized PMS Grading<br/>approval and closure]
```

Key domain rules implied by the flow:

- A rejection is a **first-class state**, not an error: the faculty member must record reasons, and the
  Dean (SMIMS) resolves the difference before HR sees the record.
- Score moderation is **Bell-Curve driven** and requires Dean approval before normalization.
- Final grading is only closed after Vice Chancellor approval — so the record needs a full, auditable
  status history, not just a current status column.

---

## 2. Technology stack

| Layer | Technology | Responsibility | Status |
|---|---|---|---|
| Backend | .NET 10 LTS / ASP.NET Core | API, business logic, service layer, request handling, background processing | Proposed |
| Authentication | JWT | Token auth; validate signature, issuer, audience, expiry, claims | Proposed |
| Authorisation | RBAC | Role/permission enforcement at endpoint and service boundaries; deny by default | Proposed |
| Database | Microsoft SQL Server | Durable relational store: templates, versions, submissions, roles, audit | Proposed |
| Distributed cache | Redis | Template/configuration and selected lookup caching; TTL + invalidation | Proposed |
| Reverse proxy / web server | NGINX | Static frontend hosting, reverse proxy, routing, TLS, load balancing | Proposed |
| Frontend | React + Vite | Dynamic form renderer, dashboards, client validation, submission UX | Proposed |
| API documentation | Scalar + OpenAPI | Interactive API docs and endpoint exploration | Proposed |
| Email | SendGrid | Transactional personalised mail and bulk delivery | Proposed |
| Backend tests | xUnit **or** NUnit | Unit and integration testing | **To confirm** |
| Browser automation | Selenium WebDriver for .NET **or** Playwright for .NET | E2E browser workflows | **To confirm** |
| Logging | ASP.NET Core logging / structured provider | Diagnostics, correlation IDs, exception investigation | **To confirm** |
| Data access | EF Core, Dapper, or mixed | Persistence and query implementation | **To confirm** |
| Background processing | Queue / job technology TBD | Bulk email, retries, async event processing | **To confirm** |

> Selenium is a browser-automation framework with language bindings, not a single library. Pick **one**
> primary E2E framework to avoid duplicate maintenance.

---

## 3. Architecture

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

### 3.1 Responsibility boundaries

| Component | Owns | Must not |
|---|---|---|
| API server | Which template, configuration and data a user may receive; permissions; business rules; trusted values | Delegate authority to the client |
| Frontend | Composing and rendering forms from registered component types; usability validation | Make security decisions; trust hidden/read-only fields |
| Database | Templates, versions, submissions, audit | — |
| Cache | Retrieval performance | Be the durable source of truth |

### 3.2 Runtime flow

1. User authenticates and requests a form or workflow.
2. API validates JWT and authorises the form, action and data scope.
3. API resolves the active template/version and applies server-side user/role/context rules.
4. API returns approved JSON configuration and only permitted data.
5. Frontend maps known field types to registered UI components and renders sections/layout.
6. Client performs usability validation and submits payload plus template/version reference.
7. API independently validates schema, permissions and business rules.
8. API persists the submission transactionally and returns a standard response.
9. Successful business events enqueue notification or downstream work.
10. Background processing handles email, retries and delivery outcomes.

### 3.3 Operational notes

- NGINX load balancing matters only with multiple healthy API instances; a single instance still gains
  reverse proxy and static hosting.
- HTTPS in production; configure forwarded headers / proxy trust correctly.
- Redis outage behaviour must be documented; MSSQL stays authoritative.
- Bulk email is queued and processed asynchronously — it must never block a form submission.
- Define rollback, database backup, migration and smoke-test procedures.

---

## 4. Functional requirements

| ID | Capability | Requirement | Status |
|---|---|---|---|
| FR-01 | Form templates | Create, read, update, publish, archive, version reusable templates | PARTIAL |
| FR-02 | Dynamic forms | Render from validated JSON: fields, sections, controls, layout, options, visibility, rules | PARTIAL |
| FR-03 | User-specific configuration | Resolve allowed configuration and data from identity, role, context, server rules | TODO |
| FR-04 | Form handling | Validate, process, persist, track submissions; return a clear result | PARTIAL |
| FR-05 | Dashboards | Authorised summaries, records, statuses, operational metrics | TODO |
| FR-06 | Origins CRUD | Create, read, update, delete/archive origins with metadata and audit | TODO |
| FR-07 | Event/action triggers | Fire on submission, record change, status transition, bulk operation | TODO |
| FR-08 | Personalised email | Populate approved templates from trusted recipient and form data | TODO |
| FR-09 | Bulk mailing | Queue, batch, rate-limit, retry, track delivery outcomes | TODO |
| FR-10 | Administration | Manage templates, roles, origins, notification templates, settings | TODO |
| FR-11 | API documentation | Publish OpenAPI-backed Scalar docs in approved environments | TODO |
| FR-12 | Auditability | Record administrative and workflow actions with actor and timestamp | TODO |

---

## 5. Dynamic form engine

### 5.1 Illustrative JSON configuration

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
        { "name": "employeeName", "type": "text", "label": "Employee Name", "readOnly": true, "valueSource": "server" },
        { "name": "performanceRating", "type": "select", "label": "Performance Rating", "required": true, "options": [1, 2, 3, 4, 5] },
        { "name": "remarks", "type": "textarea", "label": "Remarks", "required": false, "maxLength": 2000 }
      ]
    }
  ]
}
```

### 5.2 Engine tasks

- [x] Define JSON schema and configuration version.
- [ ] Define supported field types and the component registry.
- [ ] Define section, layout, grouping and conditional visibility rules.
- [x] Define validation metadata and server-side rule mapping.
- [x] Define read-only and server-sourced value behaviour.
- [x] Define template publication, versioning and compatibility policy.
- [x] Define error behaviour for malformed or unsupported configurations.
- [x] Ensure JSON cannot execute arbitrary scripts or untrusted expressions.
- [x] Preserve template version/reference with each submission.

---

## 6. Security, validation and errors

| ID | Requirement | Status |
|---|---|---|
| SEC-01 | JWT signature, issuer, audience, expiry and relevant claims validated | TODO |
| SEC-02 | RBAC enforced at API/service boundaries; default deny | TODO |
| SEC-03 | Client validation gives immediate usability feedback | TODO |
| SEC-04 | Server independently validates all incoming data and business rules | TODO |
| SEC-05 | Unknown field types / unsafe JSON configuration rejected | TODO |
| SEC-06 | Parameterised queries / safe ORM patterns | TODO |
| SEC-07 | Centralised exception handling and standard error contract | TODO |
| SEC-08 | No stack traces, secrets, SQL internals or tokens exposed | TODO |
| SEC-09 | Logs carry correlation IDs and avoid unnecessary sensitive data | TODO |
| SEC-10 | Duplicate submission / idempotency behaviour defined where required | TODO |
| SEC-11 | Email recipient, template and bulk-send access validated | TODO |
| SEC-12 | Hidden/read-only frontend fields never trusted as security controls | TODO |

### 6.1 Error contract

```json
{
  "type": "https://example.org/problems/validation",
  "title": "Request validation failed",
  "status": 400,
  "code": "VALIDATION_FAILED",
  "traceId": "correlation-id",
  "errors": { "performanceRating": ["A rating is required."] }
}
```

Problem-details style. The URI is a placeholder; confirm the real error contract and status-code
conventions during API design.

---

## 7. Quality assurance

Testing is a primary objective and a **mandatory release gate**, not a final phase.

| Level | Tool / method | Scope |
|---|---|---|
| Unit | xUnit or NUnit | Services, business rules, validators, config parsing, mapping, edge cases |
| API integration | ASP.NET Core integration test host | Routes, auth, RBAC, validation, persistence, error contract |
| Database | Controlled test database / fixtures | Constraints, transactions, migrations, isolation |
| Frontend component | React test tooling TBD | Field components, JSON mapping, visibility, validation, errors |
| Browser E2E | Selenium or Playwright for .NET | Login, navigation, dynamic forms, input, submission, confirmation |
| Functional | Documented manual + automated cases | Business workflow and expected behaviour |
| Regression | Automated repeatable suite | Existing features after changes |
| Security | Threat-oriented tests and approved scans | JWT/RBAC, injection, unsafe config, data leakage, abuse |
| Performance | Load test tool TBD | API latency, concurrency, rendering, Redis, bulk email |
| UAT | Stakeholder-led execution | Business acceptance, usability, sign-off |

### 7.1 Test case catalogue

| Test ID | Scenario | Expected result | Status |
|---|---|---|---|
| TC-FORM-001 | Render valid JSON template | Supported fields and sections render correctly | TODO |
| TC-FORM-002 | Malformed JSON / unknown field type | Template rejected or safely marked invalid; no unsafe execution | TODO |
| TC-FORM-003 | Form requested without permission | Access denied; protected data not disclosed | TODO |
| TC-VAL-001 | Required field blank in browser | Clear validation feedback; submission blocked | TODO |
| TC-VAL-002 | Client bypassed; invalid API payload | Server rejects with structured validation error | TODO |
| TC-API-001 | Submit valid form | Validation and persistence succeed; documented response returned | TODO |
| TC-API-002 | Database/dependency failure | Safe error response, correlation ID, diagnostic log | TODO |
| TC-CRUD-001 | Origin create/read/update/archive | CRUD, validation, permissions and audit behave correctly | TODO |
| TC-CACHE-001 | Published template changes after cache retrieval | Invalidation/versioning returns intended version | TODO |
| TC-EMAIL-001 | Submission triggers personalised email | Correct recipient/template/data queued and tracked | TODO |
| TC-EMAIL-002 | Bulk email transient provider failure | Safe retry, observable failure, duplicate protection | TODO |
| TC-E2E-001 | Browser completes form workflow | Form loads, accepts input, submits, confirms | TODO |
| TC-SEC-001 | Cross-role / cross-record access attempt | API denies unauthorised access | TODO |
| TC-REG-001 | Regression suite after change | Required existing scenarios continue to pass | TODO |

### 7.2 Release acceptance gates

- [ ] All agreed critical/high-priority test cases pass, or exceptions formally approved.
- [ ] No unresolved critical/high severity defects.
- [ ] Client and server validation verified independently.
- [ ] JWT and RBAC access boundaries tested.
- [ ] Dynamic rendering and submission work across supported configurations.
- [ ] Regression suite executed; results retained.
- [ ] UAT completed and stakeholder sign-off recorded.
- [ ] Deployment, rollback, monitoring and backup instructions reviewed.

---

## 8. Milestones

| Milestone | Deliverables / exit evidence | Status |
|---|---|---|
| M1 – Foundation ready | Repository, scaffolding, architecture decisions, conventions, build/run guide, API contracts | DONE |
| M2 – Secure backend foundation | JWT/RBAC, middleware, schema, logging, error contract, initial API docs | TODO |
| M3 – Core data and template API | CRUD, JSON template/version management, cache strategy, integration tests | TODO |
| M4 – Dynamic UI ready | React form renderer, component registry, dashboards, client validation, submission UX | TODO |
| M5 – Workflow and notification ready | Event/action triggers, SendGrid, queue/retry/delivery tracking, bulk processing | TODO |
| M6 – QA evidence ready | Test catalogue, unit/API/E2E suites, regression results, security/performance findings | TODO |
| M7 – Acceptance approved | UAT results, acceptance criteria, release decision, risk approvals | TODO |
| M8 – Production handover | NGINX config, migration/rollback guide, health checks, monitoring, documentation | TODO |

### 8.1 Effort by phase

| Phase | Activity | Hours | Key output |
|---|---|---:|---|
| 1 | Project scaffolding, repository, environment setup | 6–10 | Buildable .NET/React skeleton, config, conventions |
| 2 | Architecture, facade pattern, base templates/shared components | 8–14 | Approved structure, API contracts, reusable foundation |
| 3 | JWT authentication, RBAC, middleware | 10–16 | Secured API foundation and access policy |
| 4 | Database schema, API CRUD, Redis integration | 12–20 | Persistence, CRUD endpoints, cache strategy |
| 5 | JSON dynamic form engine and template resolution | 18–28 | Versioned template/config API and form model |
| 6 | Frontend composition, dashboards, client validation | 16–24 | Dynamic React forms, dashboard, submission UX |
| 7 | Event/action triggers, SendGrid, bulk mailing | 10–16 | Notification templates, queued triggers, delivery tracking |
| 8 | Unit, API, test-case and browser automation | 20–32 | Test suite, E2E workflows, traceable test cases |
| 9 | Regression, security, performance testing, UAT support | 12–20 | QA report, defects/retests, acceptance evidence |
| 10 | NGINX deployment, documentation, production handover | 8–12 | Deployment setup, runbook, smoke test, handover |
| | **TOTAL** | **120–192** | Indicative engineering effort |

This is project effort across tasks, **not** guaranteed elapsed wall-clock time. Parallel workers reduce
elapsed time only where tasks are independent and review/integration capacity exists.

### 8.2 Phase 1 evidence (2026-12-22)

| Check | Result |
|---|---|
| `dotnet build PMS.sln` | 0 warnings, 0 errors (warnings-as-errors + analyzers at `latest-recommended`) |
| `dotnet test PMS.sln` | 13 passed, 0 failed (8 unit, 5 integration) |
| `npm run lint` (web) | 0 warnings, 0 errors |
| `npm run build` (web) | Built, 221 kB JS / 69 kB gzip |
| `GET /health/live` | 200 |
| `GET /health/ready` | 503 without SQL Server — expected, database check included |
| `GET /api/system/info` | 200, returns build identity and server time |
| `GET /api/system/appraisal-states` | 200, 12 states with allowed transitions |
| `GET /openapi/v1.json`, `GET /scalar/v1` | 200 |
| Unknown route | 404 with `application/problem+json` |
| `X-Correlation-Id` | Echoed when supplied, generated when absent |

Delivered: `PMS.sln` with Domain → Application → Infrastructure → Api plus two test projects, central
package management, analyzer gates, Serilog with correlation scopes, problem-details error contract,
JWT/RBAC wiring with deny-by-default, EF Core + Redis + SendGrid composition, liveness/readiness probes,
React 19 + Vite shell consuming the API, NGINX config, CI workflow, `README.md` and `AGENTS.md`.

---

## 9. Risks and controls

| Risk / assumption | Mitigation | Status |
|---|---|---|
| Requirements change during implementation | Baseline requirements, track change requests, estimate impact | TODO |
| Agent-generated code inconsistent or insecure | Conventions, bounded tasks, automated checks, human review, protected branches | TODO |
| Frontend config treated as trusted | Server schema, permission, business-rule and data validation | TODO |
| Template changes break existing submissions | Versioning, compatibility policy, preserve submitted version, regression tests | TODO |
| Redis stale data / outage | TTL, invalidation, version-aware keys, graceful fallback, MSSQL authoritative | TODO |
| SendGrid throttling / failure | Queue, batch/rate limit, backoff, idempotency, tracking | TODO |
| Tests give false confidence | Requirement traceability, negative tests, independent review, realistic data | TODO |
| NGINX/API deployment misconfiguration | Environment-specific config, HTTPS, health checks, smoke test, rollback | TODO |
| Estimate mistaken for a delivery date | Label as effort estimate; schedule dependencies and acceptance separately | TODO |

---

## 10. Definition of Done

A task or feature may be marked `DONE` only when:

- [ ] It meets the approved requirement and API/UI contract.
- [ ] Code is reviewed and follows project conventions.
- [ ] Build and applicable static checks pass.
- [ ] Relevant unit and integration tests are included and pass.
- [ ] Client validation and authoritative server validation are implemented as applicable.
- [ ] Security, permissions, data privacy and error behaviour have been reviewed.
- [ ] API / user / admin documentation is updated where needed.
- [ ] Relevant automated regression and browser tests pass.
- [ ] Defects are resolved or explicitly accepted by the release owner.
- [ ] Acceptance criteria and UAT results are recorded where applicable.
- [ ] Deployment, monitoring, backup/rollback and handover requirements are satisfied.

---

## 11. Open decisions

| ID | Question | Options | Chosen | Owner |
|---|---|---|---|---|
| ADR-001 | Frontend framework | React/Vite or alternatives | TBD | TBD |
| ADR-002 | Data access | EF Core / Dapper / mixed | TBD | TBD |
| ADR-003 | Test framework | xUnit / NUnit | TBD | TBD |
| ADR-004 | Browser automation | Selenium / Playwright | TBD | TBD |
| ADR-005 | Background processing | Queue/job options | TBD | TBD |
| ADR-006 | JSON form schema/version policy | Options TBD | TBD | TBD |
| ADR-007 | Production topology and TLS | Options TBD | TBD | TBD |
| ADR-008 | Role/permission granularity and admin model | Options TBD | TBD | TBD |
| ADR-009 | Bell-Curve moderation parameters and ownership | Options TBD | TBD | TBD |

### 11.1 Immediate next actions

- [ ] Confirm MVP feature boundaries and stakeholder acceptance owners.
- [ ] Confirm React/Vite frontend and API contract approach.
- [ ] Confirm xUnit/NUnit and Selenium/Playwright choice.
- [ ] Confirm ORM/data access and background job/queue technology.
- [ ] Define JSON schema, field component registry and template versioning.
- [ ] Model the PMS appraisal states (self-appraisal → HOD → faculty accept/reject → Dean intervention → HR moderation → Dean approval → normalization → VC approval → closed).
- [x] Create repository scaffolding and CI build/test checks.
- [x] Create the first ADRs and task breakdown.

---

## 12. Out of scope unless approved

- Advanced multi-tenant billing or subscription management.
- Full drag-and-drop visual form designer beyond agreed administration screens.
- Multi-region high availability / disaster recovery automation.
- Formal compliance certification or external audit programme.
- Enterprise SSO / identity federation.
- E-signature, payment or additional third-party integrations.
- Advanced marketing campaign management beyond scoped bulk email.

---

## 13. Agentic worker governance

| Worker / role | Work packages | Review / control |
|---|---|---|
| Architecture / scaffold | Solution structure, shared patterns, base templates, API contracts | Technical lead approves architecture and conventions |
| Backend | CRUD, service/repository code, validation, cache, auth integration | Review security, transactions, tests, API consistency |
| Frontend | React components, JSON renderer, dashboard, client validation | Review component allowlist, accessibility, data trust |
| Testing | Test case drafts, unit/API tests, browser automation, regression | Human review confirms tests match requirements and cover negative/security cases |
| Documentation | Scalar/OpenAPI descriptions, setup, test reports, runbooks | Verify docs against actual implementation |
| QA / review | Code review support, gap analysis, check execution, defect summary | Independent review; no self-approval of release |
| Human technical lead | Task decomposition, decisions, integration, release, acceptance | Owns architecture, merge approval, security and release readiness |

Controls: bounded tasks with explicit acceptance criteria; current shared API contracts; isolated
branches/worktrees for parallel work; no conflicting edits to shared files or schemas; automated
build/test before review; human review for security-sensitive code; no production credentials or
unrestricted deployment access for workers; auditable task/decision log.

---

## 14. Sources

| File | Role |
|---|---|
| `Docs/Dynamic_Form_Platform_Main_Working_Area_Daily_Tracking.md` | Primary working document — requirements, daily/weekly trackers, decision log, defect log, release checklist |
| `Docs/Dynamic_Form_Platform_Technical_Requirements_and_Roadmap.docx` | Formal technical requirements, architecture, QA strategy, roadmap (near-duplicate of the working document) |
| `Docs/PMS-FLOW-CHART.docx` | PMS faculty appraisal business workflow |
| `Docs/specifications.md` | This file — consolidated specification |

> The two platform documents describe a generic dynamic form platform; the flow chart is the concrete
> PMS process. Treat the platform as the reusable engine and the PMS appraisal cycle as its first
> delivered workflow.

> **The two `.docx` files are local only.** `*.docx` is in `.gitignore` because Word documents carry
> author metadata in `docProps/core.xml` (creator, last modified by, original window title) that is not
> wanted in a public repository. A fresh clone will not contain them; the Markdown files above are the
> tracked record.
