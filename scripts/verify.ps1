#Requires -Version 7.2
<#
.SYNOPSIS
    Runs the definition of done for this repository and prints a summary.

.DESCRIPTION
    Steps, in order (a step is skipped when a step it needs did not pass):
      1. Build the three solutions (Inventory, Provisioning, Provisioning worker).
      2. Unit tests (Inventory, Provisioning).
      3. Integration tests (Inventory, Provisioning); they need Docker (Testcontainers).
      4. Provisioning UI: generated API client is up to date with the OpenAPI JSON, lint, build.
      5. Playwright end-to-end tests (mocked API).

    Checks that encode past lessons:
      - A test project that runs zero tests fails the step (a missing Microsoft.NET.Test.Sdk makes
        `dotnet test` skip a project silently).
      - Building the Provisioning API and regenerating the client can rewrite files with different
        line endings only; those changes are reverted so they do not show up as uncommitted work.
      - Lint errors fail; lint warnings are reported for review, not fixed.

    With -Changed, only the steps affected by the files that differ from main run (see $ScopeRules).
    A file that no rule knows runs everything.

    Exit code 0 when every step that ran passed, 1 otherwise.

.EXAMPLE
    ./scripts/verify.ps1
    Everything (needs Docker and the Playwright browser).

.EXAMPLE
    ./scripts/verify.ps1 -SkipIntegration -SkipE2E
    Fast loop: builds, unit tests, contracts, lint and UI build.

.EXAMPLE
    ./scripts/verify.ps1 -Changed
    Only what the branch affects (commits since main plus uncommitted files). For each slice; run everything before a PR.

.EXAMPLE
    ./scripts/verify.ps1 -Configuration Release -FailFast
    Same configuration as CI, stopping at the first failure.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Debug',

    # Run only the steps affected by the files that differ from main.
    [switch] $Changed,

    # Skip the integration tests (no Docker needed).
    [switch] $SkipIntegration,

    # Skip the Provisioning UI steps (contracts, lint, build) and the Playwright tests.
    [switch] $SkipUi,

    # Skip only the Playwright tests.
    [switch] $SkipE2E,

    # Skip the remaining steps after the first failure.
    [switch] $FailFast
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$UiDir = Join-Path $RepoRoot 'src/provisioning-ui'
$E2EDir = Join-Path $RepoRoot 'tests/provisioning-ui-tests'
$OpenApiJson = 'src/Provisioning/SmartInventory.Provisioning.API/openapi/SmartInventory.Provisioning.API.json'
$GeneratedClient = 'src/provisioning-ui/src/generated'

# What each file affects, for -Changed. The first matching rule wins; a file without a rule affects everything.
# A folder listed here should also be in the path filters of .github/workflows/ci-*.yml.
$AllScopes = @('Inventory', 'Provisioning', 'Ui')
$ScopeRules = @(
    # Not built or tested.
    @{ Pattern = '\.md$|^docs/|^infrastructure/|^\.claude/'; Scopes = @() }

    # Shared by both services. The seeds' JSON files are the test data of every test project.
    @{ Pattern = '^src/Common/|^src/Inventory/SmartInventory\.(Domain|Identity\.[^/]+)/'; Scopes = @('Inventory', 'Provisioning') }
    @{ Pattern = '^tests/SmartInventory\.UnitTests\.Common/|^seeds/'; Scopes = @('Inventory', 'Provisioning') }

    # The UI client is generated from the OpenAPI JSON.
    @{ Pattern = '^src/Provisioning/SmartInventory\.Provisioning\.API/openapi/'; Scopes = @('Provisioning', 'Ui') }
    @{ Pattern = '^src/provisioning-ui/|^tests/provisioning-ui-tests/'; Scopes = @('Ui') }

    @{ Pattern = '^src/(Provisioning|Workers|config)/|^tests/SmartInventory\.Provisioning\.|^SmartInventory\.Provisioning\..*slnx$'; Scopes = @('Provisioning') }
    @{ Pattern = '^src/Inventory/|^tests/SmartInventory\.(UnitTests|IntegrationTests)/|^SmartInventoryManagement\.slnx$'; Scopes = @('Inventory') }
)

$script:Results = [System.Collections.Generic.List[object]]::new()
$script:StopRemaining = $false

#region Helpers

# Runs a native command, streams its output, and returns the exit code and the output lines.
function Invoke-Tool {
    param(
        [Parameter(Mandatory)] [string] $FilePath,
        [string[]] $ArgumentList = @(),
        [string] $WorkingDirectory = $RepoRoot
    )
    Push-Location $WorkingDirectory
    try {
        # Native stderr must not stop the script; the exit code decides.
        $ErrorActionPreference = 'Continue'
        $lines = & $FilePath @ArgumentList 2>&1 | ForEach-Object {
            $line = "$_"
            Write-Host $line
            $line
        }
        $exitCode = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
    [pscustomobject]@{ ExitCode = $exitCode; Output = @($lines) }
}

# Runs one step, records its result, and skips it when a step it needs did not pass.
function Invoke-Step {
    param(
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [scriptblock] $Action,
        [string[]] $DependsOn = @()
    )

    $missing = @($DependsOn | Where-Object {
            $dependency = $_
            -not ($script:Results | Where-Object { $_.Step -eq $dependency -and $_.Status -eq 'Passed' })
        })

    if ($script:StopRemaining -or $missing.Count -gt 0) {
        $reason = if ($script:StopRemaining) { 'skipped: -FailFast' } else { "skipped: needs $($missing -join ', ')" }
        $script:Results.Add([pscustomobject]@{ Step = $Name; Status = 'Skipped'; Duration = '-'; Detail = $reason })
        return
    }

    Write-Host ''
    Write-Host "==> $Name" -ForegroundColor Cyan
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        $detail = & $Action
        $status = 'Passed'
    }
    catch {
        $detail = $_.Exception.Message
        $status = 'Failed'
        if ($FailFast) { $script:StopRemaining = $true }
    }
    $watch.Stop()

    $script:Results.Add([pscustomobject]@{
            Step     = $Name
            Status   = $status
            Duration = '{0:mm\:ss}' -f $watch.Elapsed
            Detail   = "$detail"
        })
}

# Files that differ from main: the branch's commits plus staged, unstaged and untracked changes.
# Returns $null when main cannot be found.
function Get-ChangedFile {
    Push-Location $RepoRoot
    try {
        $base = $null
        foreach ($ref in 'origin/main', 'main') {
            $base = git merge-base HEAD $ref 2>$null
            if ($LASTEXITCODE -eq 0 -and $base) { break }
            $base = $null
        }
        if (-not $base) { return $null }

        # --no-renames lists both the old and the new path of a moved file.
        $files = @(git -c core.quotepath=false -c core.safecrlf=false diff --name-only --no-renames $base 2>$null)
        if ($LASTEXITCODE -ne 0) { return $null }
        $files += @(git -c core.quotepath=false ls-files --others --exclude-standard)
        , @($files | Sort-Object -Unique)
    }
    finally {
        Pop-Location
    }
}

function Get-FileScope {
    param([Parameter(Mandatory)] [string] $Path)
    foreach ($rule in $ScopeRules) {
        if ($Path -match $rule.Pattern) { return , $rule.Scopes }
    }
    , $AllScopes
}

# Returns the scopes to run and prints which files caused each one.
function Resolve-ChangedScope {
    $files = Get-ChangedFile
    if ($null -eq $files) {
        Write-Warning 'Could not compare with main: running everything.'
        return , $AllScopes
    }

    $filesByScope = @{}
    foreach ($scope in $AllScopes) { $filesByScope[$scope] = [System.Collections.Generic.List[string]]::new() }
    foreach ($file in $files) {
        foreach ($scope in (Get-FileScope $file)) { $filesByScope[$scope].Add($file) }
    }

    Write-Host "$($files.Count) file(s) differ from main"
    foreach ($scope in $AllScopes) {
        $causes = $filesByScope[$scope]
        $reason = switch ($causes.Count) {
            0 { 'not affected' }
            1 { "run: $($causes[0])" }
            default { "run: $($causes[0]) and $($causes.Count - 1) more" }
        }
        Write-Host ('  {0,-13} {1}' -f $scope, $reason)
    }
    , @($AllScopes | Where-Object { $filesByScope[$_].Count -gt 0 })
}

function Build-Solution {
    param([Parameter(Mandatory)] [string] $Solution)
    $result = Invoke-Tool dotnet @('build', $Solution, '-c', $Configuration, '-nologo', '-v', 'minimal', '-tl:off')
    if ($result.ExitCode -ne 0) { throw "Build failed (exit code $($result.ExitCode))." }

    $warnings = ($result.Output | Select-String '(\d+) Warning\(s\)' | Select-Object -Last 1)
    if ($warnings) { "$($warnings.Matches[0].Groups[1].Value) warning(s)" } else { 'built' }
}

function Test-DotnetProject {
    param([Parameter(Mandatory)] [string] $Project)
    $result = Invoke-Tool dotnet @('test', $Project, '-c', $Configuration, '--no-build', '-nologo')

    # "Passed!  - Failed:     0, Passed:   164, Skipped:     0, Total:   164, Duration: ..."
    $summary = $result.Output |
        Select-String 'Failed:\s+(\d+),\s+Passed:\s+(\d+),\s+Skipped:\s+(\d+),\s+Total:\s+(\d+)' |
        Select-Object -Last 1

    if (-not $summary) {
        throw 'No tests ran. Check that the project references Microsoft.NET.Test.Sdk (dotnet test skips it silently otherwise).'
    }
    $failed, $passed, $skipped, $total = $summary.Matches[0].Groups[1..4] | ForEach-Object { [int]$_.Value }

    if ($result.ExitCode -ne 0 -or $failed -gt 0) { throw "$failed of $total test(s) failed." }
    if ($total -eq 0) { throw 'No tests ran.' }

    if ($skipped -gt 0) { "$passed passed, $skipped skipped" } else { "$passed passed" }
}

# Reverts files under the pathspec whose only change is line endings (CRLF vs LF).
function Restore-LineEndingOnlyChange {
    param([Parameter(Mandatory)] [string] $Pathspec)
    Push-Location $RepoRoot
    try {
        $changed = @(git -c core.safecrlf=false diff --name-only -- $Pathspec 2>$null)
        foreach ($file in $changed) {
            git -c core.safecrlf=false diff --ignore-cr-at-eol --quiet -- $file 2>$null
            if ($LASTEXITCODE -eq 0) {
                git checkout -- $file 2>$null
                Write-Host "Reverted line-ending-only change: $file" -ForegroundColor DarkGray
            }
        }
    }
    finally {
        Pop-Location
    }
}

# Fingerprint of a folder's text content, ignoring line endings.
function Get-FolderFingerprint {
    param([Parameter(Mandatory)] [string] $Path)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $builder = [System.Text.StringBuilder]::new()
        Get-ChildItem -Path $Path -Recurse -File | Sort-Object FullName | ForEach-Object {
            $text = [System.IO.File]::ReadAllText($_.FullName) -replace "`r`n", "`n"
            $hash = [Convert]::ToHexString($sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($text)))
            [void]$builder.AppendLine("$($_.FullName.Substring($RepoRoot.Length)):$hash")
        }
        $builder.ToString()
    }
    finally {
        $sha.Dispose()
    }
}

function Install-NodeModule {
    param([Parameter(Mandatory)] [string] $Directory)
    if (-not (Test-Path (Join-Path $Directory 'node_modules'))) {
        $result = Invoke-Tool npm @('ci') $Directory
        if ($result.ExitCode -ne 0) { throw "npm ci failed in $Directory." }
    }
}

#endregion

$totalWatch = [System.Diagnostics.Stopwatch]::StartNew()
Write-Host "Verifying $RepoRoot ($Configuration)" -ForegroundColor Cyan

$scopes = if ($Changed) { Resolve-ChangedScope } else { $AllScopes }
$runInventory = $scopes -contains 'Inventory'
$runProvisioning = $scopes -contains 'Provisioning'
$runUi = $scopes -contains 'Ui'

#region .NET

if ($runInventory) {
    Invoke-Step 'Build Inventory' { Build-Solution 'SmartInventoryManagement.slnx' }
}
# The UI needs this build too: it writes the OpenAPI JSON that the client is generated from.
if ($runProvisioning -or ($runUi -and -not $SkipUi)) {
    Invoke-Step 'Build Provisioning' {
        $detail = Build-Solution 'SmartInventory.Provisioning.slnx'
        # The build rewrites the OpenAPI JSON, sometimes with different line endings only.
        Restore-LineEndingOnlyChange $OpenApiJson
        $detail
    }
}
if ($runProvisioning) {
    Invoke-Step 'Build Provisioning worker' { Build-Solution 'SmartInventory.Provisioning.Worker.slnx' }
}

if ($runInventory) {
    Invoke-Step 'Unit tests: Inventory' -DependsOn 'Build Inventory' {
        Test-DotnetProject 'tests/SmartInventory.UnitTests'
    }
}
if ($runProvisioning) {
    Invoke-Step 'Unit tests: Provisioning' -DependsOn 'Build Provisioning' {
        Test-DotnetProject 'tests/SmartInventory.Provisioning.UnitTests'
    }
}

if (-not $SkipIntegration -and ($runInventory -or $runProvisioning)) {
    Invoke-Step 'Docker available' {
        $null = docker info 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw 'Docker is not running. The integration tests need it (Testcontainers); start Docker or use -SkipIntegration.'
        }
        'running'
    }
    if ($runInventory) {
        Invoke-Step 'Integration tests: Inventory' -DependsOn 'Build Inventory', 'Docker available' {
            Test-DotnetProject 'tests/SmartInventory.IntegrationTests'
        }
    }
    if ($runProvisioning) {
        Invoke-Step 'Integration tests: Provisioning' -DependsOn 'Build Provisioning', 'Docker available' {
            Test-DotnetProject 'tests/SmartInventory.Provisioning.IntegrationTests'
        }
    }
}

#endregion

#region Provisioning UI

# A Provisioning change can alter the contract, so it needs the contracts check but not the rest.
if (-not $SkipUi -and ($runUi -or $runProvisioning)) {
    Invoke-Step 'UI dependencies' { Install-NodeModule $UiDir; 'installed' }

    Invoke-Step 'UI contracts up to date' -DependsOn 'Build Provisioning', 'UI dependencies' {
        $before = Get-FolderFingerprint (Join-Path $RepoRoot $GeneratedClient)
        $result = Invoke-Tool npm @('run', 'generate:contracts') $UiDir
        if ($result.ExitCode -ne 0) { throw 'npm run generate:contracts failed.' }
        Restore-LineEndingOnlyChange $GeneratedClient
        $after = Get-FolderFingerprint (Join-Path $RepoRoot $GeneratedClient)

        if ($before -ne $after) {
            throw "The generated client did not match the OpenAPI JSON. It is regenerated now: review and commit $GeneratedClient together with the OpenAPI JSON."
        }

        Push-Location $RepoRoot
        try { $pending = @(git status --porcelain -- $OpenApiJson $GeneratedClient) } finally { Pop-Location }
        if ($pending.Count -gt 0) { 'up to date; uncommitted contract changes to commit' } else { 'up to date' }
    }
}

if (-not $SkipUi -and $runUi) {
    Invoke-Step 'UI lint' -DependsOn 'UI dependencies' {
        $result = Invoke-Tool npm @('run', 'lint') $UiDir
        # ESLint summary: "✖ 3 problems (1 error, 2 warnings)"
        $summary = $result.Output | Select-String '(\d+) errors?, (\d+) warnings?' | Select-Object -Last 1
        $errors = if ($summary) { [int]$summary.Matches[0].Groups[1].Value } else { 0 }
        $warnings = if ($summary) { [int]$summary.Matches[0].Groups[2].Value } else { 0 }

        if ($result.ExitCode -ne 0) {
            throw "$errors lint error(s), $warnings warning(s). Fix the errors; list the warnings for review."
        }
        if ($warnings -gt 0) { "$warnings warning(s): listed above, for review (do not fix)" } else { 'clean' }
    }

    Invoke-Step 'UI build' -DependsOn 'UI dependencies' {
        $result = Invoke-Tool npm @('run', 'build') $UiDir
        if ($result.ExitCode -ne 0) { throw 'npm run build failed.' }
        'built'
    }

    if (-not $SkipE2E) {
        Invoke-Step 'Playwright tests' -DependsOn 'UI dependencies' {
            Install-NodeModule $E2EDir
            if (Get-NetTCPConnection -LocalPort 5173 -State Listen -ErrorAction SilentlyContinue) {
                Write-Warning 'Port 5173 is in use: Playwright reuses that server. Stop it if it does not run with mocks.'
            }
            $result = Invoke-Tool npm @('run', 'test:e2e') $E2EDir
            $passed = $result.Output | Select-String '(\d+) passed' | Select-Object -Last 1
            if ($result.ExitCode -ne 0) {
                throw 'Playwright tests failed. If the browser is missing, run: npx playwright install chromium (in tests/provisioning-ui-tests).'
            }
            if ($passed) { "$($passed.Matches[0].Groups[1].Value) passed" } else { 'passed' }
        }
    }
}

#endregion

$totalWatch.Stop()
Write-Host ''
Write-Host ("Summary ({0:mm\:ss})" -f $totalWatch.Elapsed) -ForegroundColor Cyan
if ($script:Results.Count -gt 0) {
    $script:Results | Format-Table -AutoSize -Wrap | Out-String -Width 200 | Write-Host
}

$failedSteps = @($script:Results | Where-Object Status -eq 'Failed')
$skippedParts = @(
    if ($SkipIntegration) { 'integration tests' }
    if ($SkipUi) { 'UI' }
    elseif ($SkipE2E) { 'Playwright tests' }
)
if ($skippedParts.Count -gt 0) {
    Write-Host "Not run (switches): $($skippedParts -join ', ')" -ForegroundColor Yellow
}

$unaffected = @($AllScopes | Where-Object { $scopes -notcontains $_ })
if ($unaffected.Count -gt 0) {
    Write-Host "Not run (not affected by the changes): $($unaffected -join ', ')" -ForegroundColor Yellow
}

if ($failedSteps.Count -gt 0) {
    Write-Host "FAILED: $($failedSteps.Step -join ', ')" -ForegroundColor Red
    exit 1
}
if ($script:Results.Count -eq 0) {
    Write-Host 'Nothing to verify: the changes affect none of the requested steps.' -ForegroundColor Green
    exit 0
}
Write-Host 'All steps that ran passed.' -ForegroundColor Green
exit 0
