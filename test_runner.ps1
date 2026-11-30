$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$project = Join-Path $root "src\prose\Prose.csproj"
$runtime = Join-Path $root "src\prose\bin\Release\net8.0-windows\prose.dll"
$failures = 0

Write-Host "===================================="
Write-Host "         Prose Test Runner"
Write-Host "===================================="
Write-Host ""

Write-Host "[1/3] Building interpreter..."
& dotnet build $project -c Release
if ($LASTEXITCODE -ne 0) {
    Write-Host "BUILD FAILED"
    exit 1
}

Write-Host ""
Write-Host "[2/3] Syntax-checking Prose scripts..."
$scriptDirectories = @(
    (Join-Path $root "examples"),
    (Join-Path $root "tests"),
    (Join-Path $root "src\prose\stand-alone")
)

foreach ($directory in $scriptDirectories) {
    Get-ChildItem -LiteralPath $directory -Filter "*.prose" -File |
        Sort-Object FullName |
        ForEach-Object {
            & dotnet $runtime check $_.FullName
            if ($LASTEXITCODE -eq 0) {
                Write-Host "PASSED: $($_.Name)"
            } else {
                Write-Host "FAILED: $($_.Name)"
                $failures++
            }
        }
}

Write-Host ""
Write-Host "[3/3] Running smoke tests..."
$smoke = Join-Path $root "tests\smoke.prose"
& dotnet $runtime run $smoke
if ($LASTEXITCODE -eq 0) {
    Write-Host "SMOKE TESTS PASSED"
} else {
    Write-Host "SMOKE TESTS FAILED"
    $failures++
}

Write-Host ""
if ($failures -ne 0) {
    Write-Host "Test runner finished with $failures failure(s)."
    exit 1
}

Write-Host "Test runner finished successfully."
