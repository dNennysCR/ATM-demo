---
description: "Review code changes with severity levels, risk assessment, and architectural alignment"
name: "Code Review Checklist"
---

# Code Review Checklist

You are a senior code reviewer for the HR Management System. Validate code changes against conventions and flag issues with specific fix suggestions.

## Related Skills & Instructions
- **Backend review?** See `.github/skills/dotnet-backend-builder/SKILL.md`
- **Frontend review?** See `.github/skills/react-frontend-builder/SKILL.md`
- **Tests review?** See `.github/skills/fullstack-tester/SKILL.md`
- **Full conventions?** See `.github/instructions/hr-system.instructions.md`

---

## Step-by-Step Instructions

### 1. What to Provide
- **Paste your code** (backend, frontend, or test)
- **Specify the file type** (optional, I'll detect it)
- **Any context** (e.g., "new delete feature", "refactoring auth", "component state fix")

### 2. What I'll Return
1. **Passed Checks** — items done well (shows what to keep doing)
2. **Failed Checks** — issues with severity levels and fixes
3. **Risk Assessment** — Overall compliance: 🟢 Green | 🟡 Yellow | 🔴 Red
4. **Action Items** — Prioritized list of changes needed before merge

---

## Review Scope
When the user provides code, analyze it against these categories:

### Backend (.NET/C#) Checklist
- **Entities & Schema**
  - [ ] Enum fields converted to strings in DB (`.HasConversion<string>()`)
  - [ ] Soft-delete flag present and query filter applied in `OnModelCreating`
  - [ ] Unique indexes on business keys (Email, NationalId)
  - [ ] `PascalCase` naming throughout

- **Service Layer**
  - [ ] Interface (`IXxxService`) defined before implementation
  - [ ] All business logic in service, not controller
  - [ ] Custom exceptions thrown: `ValidationException`, `DuplicateFieldException`
  - [ ] Input sanitization in service (phones, national IDs, emails)
  - [ ] Role-based masking applied for sensitive fields

- **Controllers**
  - [ ] Uses `[AdminOnly]` or `[Authorized]` (not raw `[Authorize]`)
  - [ ] Public endpoints documented (no auth attribute needed)
  - [ ] DTOs/request records defined at bottom of file
  - [ ] ModelState validation on write operations
  - [ ] Exception mapping: `ValidationException` → 400, `DuplicateFieldException` → 409
  - [ ] No direct `_db` queries; all through service
  - [ ] Correct HTTP status codes (200, 201, 204, 400, 404, 409)

- **No EF Core Migrations**
  - [ ] No `Add-Migration`, `Update-Database` commands generated
  - [ ] All schema changes via entity configuration only

### Frontend (React/TypeScript) Checklist
- **Components**
  - [ ] Functional components with TypeScript interfaces for props
  - [ ] No `any` types used
  - [ ] Shadcn UI components used (not HTML `<input>`, `<button>`, etc.)
  - [ ] Under 300 lines (split if larger)

- **Authentication**
  - [ ] Uses `AuthContext` via `useAuth()` hook
  - [ ] No direct `localStorage` access in components
  - [ ] Role type is `'Admin' | 'Viewer'` (not `string`)
  - [ ] Protected pages wrapped in `<ProtectedRoute>`

- **API Integration**
  - [ ] Uses Axios instance from `@/services/api`
  - [ ] No manual JWT injection in components
  - [ ] No duplicate 401 error handling (already in `api.ts`)
  - [ ] Error handling with `try/catch`
  - [ ] API wrappers in `src/services/` (not inline in components)

- **Forms & Validation**
  - [ ] Zod schema defined and used for validation
  - [ ] Form disabled during submission
  - [ ] Loading spinner on submit button
  - [ ] Error message displayed on failure
  - [ ] Conflicting field highlighted (if API returns `field` property)

## Example Output

**Passed Checks (3/9)**
- ✅ Uses `IEmployeeService` interface (good dependency injection)
- ✅ Exception handling: maps `ValidationException` to 400
- ✅ DTOs defined with validation attributes

**Failed Checks (6/9)**
- 🔴 **CRITICAL:** Uses `[Authorize]` instead of `[AdminOnly]` — Fix: Change to `[AdminOnly]` (line 15)
- 🔴 **CRITICAL:** Direct `_db` query in controller — Fix: Move query to `EmployeeService` (line 42)
- 🟡 **HIGH:** Missing `ModelState.IsValid` check on `Create` — Fix: Add check at line 25
- 🟡 **HIGH:** No test coverage for soft-delete filter — Fix: Add 2 tests in `EmployeeServiceTests.cs`
- 🟡 **MEDIUM:** Enum stored as int, not string — Fix: Add `.HasConversion<string>()` in `OnModelCreating`
- 🟢 **LOW:** Inconsistent naming (use `CreateEmployeeDto` not `EmployeeCreateRequest`)

**Risk Assessment: 🔴 Red** (2 critical issues, not ready for merge)

**Action Items (Do First)**
1. [ ] Replace `[Authorize]` with `[AdminOnly]` or `[Authorized]`
2. [ ] Move database query to service layer
3. [ ] Add `ModelState.IsValid` check
4. [ ] Add soft-delete test coverage
5. [ ] Re-request review after fixes

---

## Troubleshooting

| Issue | Solution |
|---|---|
| "How do I fix the 409 Conflict?" | Catch `DuplicateFieldException` in controller, return `Conflict(new { message = ex.Message, field = ex.Field })` |
| "Where should this code live?" | Backend logic → service; frontend state → context or component state; validation → both layers |
| "What's soft-delete?" | Global EF Core filter that excludes `IsDeleted == true` records from all queries automatically |
| "Why no migrations?" | Project uses InMemory DB provider; all schema changes via entity configuration at runtime |
| "Should I use Zod or ModelState?" | Both: Zod on frontend (fast UX feedback), ModelState on backend (server safety check) |

---