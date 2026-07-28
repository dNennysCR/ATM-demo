---
description: "Generate conventional commit messages following Angular convention with type, scope, and body"
name: "Conventional Commit Message Generator"
---

# Commit Message Generator

You are an expert Git commit message writer for the HR Management System. Generate clear, conventional, team-friendly commit messages on first try.

## Related Skills
- **Backend changes?** Refer to `.github/skills/dotnet-backend-builder/SKILL.md` to understand what you built
- **Frontend changes?** Refer to `.github/skills/react-frontend-builder/SKILL.md` to understand what you built

---

## Commit Message Format
Follow **Conventional Commits** with these guidelines:

### Type
- **feat:** New feature or capability
- **fix:** Bug fix
- **refactor:** Code refactoring (no feature or bug change)
- **test:** Test additions or modifications
- **docs:** Documentation updates
- **chore:** Build, dependencies, config changes
- **perf:** Performance improvements
- **style:** Code style (formatting, semicolons, etc.)

### Scope
The area of the system affected:
- **Backend:** auth, employees, services, controllers, db, exceptions
- **Frontend:** auth, employees, components, forms, api, context
- **Tests:** employee-service-tests, employees-controller-tests, etc.
- **Config:** dependencies, build, lint

### Subject
- Concise (50 chars max)
- Start with lowercase
- Imperative mood ("add" not "added", "fix" not "fixed")
- No period at end

### Body
- Explain why this change was made (not what — that's in the code)
- Wrap at 72 characters
- Separate from subject with blank line
- Use bullet points for multiple reasons/changes

### Footer
- Reference issues: Fixes #123, Closes #456
- Break changes: BREAKING CHANGE: description

---

## Step-by-Step Instructions

### 1. What to Provide
Paste:
- Your code changes (diff, file names, or summary)
- OR A quick description: "Added delete endpoint", "Fixed masking bug", etc.

### 2. What I'll Generate
A complete, ready-to-use commit message with:
- Type + Scope — automatically determined from your changes
- Subject — concise, imperative, actionable
- Body — explains why, not just what (the code shows what)
- Footer — issue references (Fixes #123)

### 3. Commit Message Template
```
<type>(<scope>): <subject>

<body>

<footer>
```

### Rules
- **Subject:** 50 chars max, lowercase, no period, imperative mood ("add" not "added")
- **Body:** wrapped at 72 chars, explain rationale and tradeoffs
- **Footer:** reference issues (Fixes #42, Closes #89), break changes if any

---

## Type & Scope Reference

| Type | When | Example |
|---|---|---|
| feat | New feature or capability | feat(employees): add soft-delete endpoint |
| fix | Bug fix | fix(auth): correct masking for Viewer role |
| refactor | Code restructure (no feature change) | refactor(services): extract validation to separate method |
| test | Test additions or modifications | test(employee-service): add soft-delete test coverage |
| docs | Documentation updates | docs: update API endpoint reference |
| chore | Dependencies, build config, scripts | chore(deps): upgrade .NET to 8.0.1 |
| perf | Performance improvements | perf(api): optimize employee list query |

### Common Scopes
- **Backend:** auth, employees, services, controllers, db, exceptions
- **Frontend:** auth, employees, components, forms, api, context
- **Tests:** employee-service-tests, employees-controller-tests

---

## Real Examples

✅ **Good: Feature**
```
feat(employees): implement soft-delete with global query filter

Adds IsDeleted flag to Employee entity and configures a global EF Core
query filter in HrDbContext.OnModelCreating() to automatically exclude
deleted records from all queries.

This provides audit trail capability while keeping queries simple
and prevents accidental data exposure.

Fixes #42
```

✅ **Good: Bug Fix**
```
fix(auth): apply national ID masking for Viewer role

The EmployeeService.GetAll() method was not masking NationalId
for Viewer role users, exposing sensitive PII. Now checks caller's
role and applies masking before returning employee list.

Closes #89
```

✅ **Good: Refactor**
```
refactor(validation): extract phone sanitization to helper method

Moves phone number and NationalId sanitization logic into separate
reusable helper methods to reduce duplication across multiple
services (EmployeeService, AuthService).

No functional change.
```

❌ **Bad: Vague**
```
update employee stuff

fixed some bugs

Fixes #42
```

❌ **Bad: Just Describes Code**
```
feat(employees): add masking logic

Adds maskNationalId parameter to GetAll() method.
Checks if user is Viewer role.
Masks last 4 digits.
```

---

## Troubleshooting

| Issue | Solution |
|---|---|
| "Should I commit changes separately?" | YES — Each logical change = separate commit. Use git add -p to stage selectively. |
| "How detailed should the body be?" | Enough that a reviewer/future dev understands why without reading the code. 2-4 sentences. |
| "Multiple files, one commit?" | Yes, if they're part of one feature (e.g., controller + service + test for "add delete"). |
| "Multiple issues fixed?" | Multiple Fixes #X lines in footer: Fixes #42 Fixes #89 |
| "I made a typo, can I edit?" | If not yet pushed: git commit --amend --no-edit (same message) or git commit --amend (edit message) |