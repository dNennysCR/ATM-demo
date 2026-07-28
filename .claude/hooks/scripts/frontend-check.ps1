#!/usr/bin/env pwsh
# frontend-check.ps1
# Placeholder for ATM Demo frontend checks before git commit/push.
# Blazor WASM projects typically don't require separate frontend build checks
# (they are built with `dotnet build`), but this script is here for future use.

# Read tool invocation JSON from stdin
$stdinContent = $null
try { $stdinContent = $input | ConvertFrom-Json -ErrorAction SilentlyContinue } catch {}

# Normalization for Claude / Copilot payload differences
$toolName    = if ($stdinContent.tool_name) { $stdinContent.tool_name } else { $stdinContent.toolName }
$toolInput   = if ($stdinContent.tool_input) { $stdinContent.tool_input } else { $stdinContent.toolInput }
$toolCommand = if ($toolInput.command) { $toolInput.command } else { $toolInput }

# Intercept tool calls involving git commit or git push
if ($toolName -notmatch "(run_in_terminal|Bash|execute_command)" -or $toolCommand -notmatch "git (commit|push)") {
    exit 0
}

# For Blazor WASM, frontend is part of the backend build (dotnet build)
# No separate npm/TypeScript/lint checks needed.
Write-Host "==> ATM Demo uses Blazor WASM (part of dotnet build), skipping frontend-specific checks" -ForegroundColor Green

exit 0
