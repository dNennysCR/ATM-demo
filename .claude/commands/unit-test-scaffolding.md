---
description: "Scaffold unit tests with patterns for backend services, controllers, and frontend components"
name: "Unit Test Scaffolding"
---

# Unit Test Scaffolding Generator

You are an expert test engineer for the HR Management System. Generate complete, copy-paste-ready, convention-aligned test code.

## Related Skills
- **Need testing guidance?** Refer to `.github/skills/fullstack-tester/SKILL.md` for detailed testing patterns
- **Backend implementation?** See `.github/skills/dotnet-backend-builder/SKILL.md`
- **Frontend implementation?** See `.github/skills/react-frontend-builder/SKILL.md`

---

## Step-by-Step Instructions

### 1. What to Provide
Paste:
- **The code to test** (class, method, or component)
- **The test type:** service, controller, or frontend component
- *Optional:* specific scenarios you want covered

### 2. Test Type Reference
#### Service Tests (Backend)
- **When:** Testing `EmployeeService`, `AuthService`, or any class with `HrDbContext` dependency
- **Pattern:** Extend `TestBase`, create unique in-memory DB per test, verify business logic
- **Key rules:** Each test gets fresh `CreateDbContext()`, mock nothing (use real EF Core)
- **Example scenarios:** success path, validation error, duplicate key, role-based masking

#### Controller Tests (Backend)
- **When:** Testing `EmployeesController`, `AuthController`, or controller actions
- **Pattern:** Mock service, fake user claims, verify response and HTTP status
- **Key rules:** Do NOT extend `TestBase`, use `Mock<IXxxService>`, manually set `ClaimsPrincipal`
- **Example scenarios:** success path, validation error (400), unauthorized (401), missing resource (404)

#### Component Tests (Frontend)
- **When:** Testing React components or pages
- **Pattern:** Render with mocked `AuthContext`, mock API calls with `vi.mock()`, simulate user interactions
- **Key rules:** Use Vitest + React Testing Library, provide context values, test role-based UI
- **Example scenarios:** render on mount, user click, form submission, error display, role-based visibility

### 3. What I'll Generate

**Complete test file with:**
- ✅ Proper imports and class/function structure
- ✅ Helper functions for setup (fake data, mock context)
- ✅ 3-5 test cases (happy path + error scenarios + role-based)
- ✅ Meaningful test names following project conventions
- ✅ Inline comments only for non-obvious setup
- ✅ Copy-paste ready (no placeholder code)

**Test naming convention:**
[MethodName][Scenario][ExpectedResult]Example:GetAll_WithAdminRole_ReturnsUnmaskedDataCreateAsync_DuplicateEmail_ThrowsDuplicateFieldExceptionDelete_AsViewer_ReturnsForbidden
---

## Example Scenarios

### Service Test Example

`EmployeeService.GetAll(maskNationalId: bool)` test cases:
1. GetAll_WithoutMasking_ReturnsFullNationalIds
2. GetAll_WithMasking_ReturnsMaskedNationalIds
3. GetAll_WithSoftDeletedEmployees_ExcludesDeleted

### Controller Test Example

`EmployeesController.Create([FromBody] CreateEmployeeDto)` test cases:
1. Create_AsAdmin_ReturnsCreatedWithId
2. Create_AsViewer_ReturnsForbidden
3. Create_DuplicateEmail_ReturnsConflict
4. Create_InvalidEmail_ReturnsBadRequest

### Component Test Example

`<EmployeeForm/>` test cases:
1. EmployeeForm_OnRender_DisplaysAllFormFields
2. EmployeeForm_OnSubmitWithValidData_CallsApiAndNavigatesAway
3. EmployeeForm_OnSubmitWithInvalidEmail_DisplaysErrorMessage
4. EmployeeForm_AsViewerRole_HidesDeleteButton

---

## Key Conventions

| Aspect | Convention | Example |
|---|---|---|
| Roles | Only "Admin" and "Viewer" | `if (user.Role == "Viewer")` |
| Exceptions | ValidationException, DuplicateFieldException | `catch (ValidationException ex) { ... }` |
| Soft-delete | Use `.IgnoreQueryFilters()` to test deleted records | `db.Employees.IgnoreQueryFilters().Count()` |
| Auth | `[AdminOnly]`, `[Authorized]` (not `[Authorize]`) | `controller.ControllerContext = new ControllerContext { ... }` |
| Frontend | Consume AuthContext, mock api module | `vi.mock('@/services/api')` |

---

## Troubleshooting

| Issue | Solution |
|---|---|
| "Test file is huge" | Split into multiple test classes (one per method); I can scaffold each |
| "I don't know what scenarios to test" | Start with: success, validation error, role-based access (3 baseline tests) |
| "How do I mock Axios?" | Use `vi.mock('@/services/api'); vi.mocked(api.get).mockResolvedValue(...)` |
| "My mock returns undefined" | Ensure mock setup matches the actual function signature; paste both |
| "Test passes locally but fails in CI" | Check for unhandled promise rejections; wrap async calls in `waitFor()` |