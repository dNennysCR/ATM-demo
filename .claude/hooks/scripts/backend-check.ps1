#!/usr/bin/env pwsh
# backend-check.ps1
# Runs dotnet test for the ATM Demo backend before a git commit/push in Claude.
# Reads JSON from stdin to verify tool calls.

# Read tool invocation JSON from stdin
$stdinContent = $null
try { $stdinContent = $input | ConvertFrom-Json -ErrorAction SilentlyContinue } catch {}

$toolName    = if ($stdinContent.tool_name) { $stdinContent.tool_name } else { $stdinContent.toolName }
$toolInput   = if ($stdinContent.tool_input) { $stdinContent.tool_input } else { $stdinContent.toolInput }
$toolCommand = if ($toolInput.command) { $toolInput.command } else { $toolInput }

# Intercept tool calls involving git commit or git push
if ($toolName -notmatch "(run_in_terminal|Bash|execute_command)" -or $toolCommand -notmatch "git (commit|push)") {
    exit 0
}

$WorkspaceRoot = Join-Path $PSScriptRoot "..\..\..\"
$TestsDir = Join-Path $WorkspaceRoot "tests"

if (-not (Test-Path $TestsDir)) {
    $output = @{
        hookSpecificOutput = @{
            hookEventName = "PreToolUse"
            permissionDecision = "deny"
            permissionDecisionReason = "Tests directory not found: $TestsDir"
        }
        stopReason = "Backend tests could not run because tests directory was not found."
        systemMessage = "Expected tests path is missing: $TestsDir"
    } | ConvertTo-Json -Compress
    Write-Output $output
    exit 2
}

# Get staged backend files (src/** or tests/**)
$StagedBackendFiles = & git diff --cached --name-only -- "src", "tests" 2>$null | Where-Object { $_ }
if ($null -eq $StagedBackendFiles -or @($StagedBackendFiles).Count -eq 0) {
    Write-Host "==> No backend files staged, skipping tests" -ForegroundColor Green
    exit 0
}

Write-Host "==> Detected staged backend changes" -ForegroundColor Cyan

Push-Location $WorkspaceRoot

try {
    Write-Host "==> Running backend tests (dotnet test)..." -ForegroundColor Cyan
    dotnet test --verbosity minimal 2>&1 | Write-Host

    if ($LASTEXITCODE -ne 0) {
        $output = @{
            hookSpecificOutput = @{
                hookEventName = "PreToolUse"
                permissionDecision = "deny"
                permissionDecisionReason = "Backend tests failed."
            }
            stopReason = "Backend tests failed. Fix all failing tests before committing."
            systemMessage = "One or more xUnit tests failed. Run 'dotnet test' and fix all errors before retrying the commit."
        } | ConvertTo-Json -Compress
        Write-Output $output
        exit 2
    }

    Write-Host "==> Backend tests passed." -ForegroundColor Green
} finally {
    Pop-Location
}

exit 0
