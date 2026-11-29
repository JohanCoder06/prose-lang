[CmdletBinding()]
param(
    [switch]$SkipRuntimeBuild,
    [switch]$SkipExtensionPackage
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot 'src\prose\Prose.csproj'
$extensionDirectory = Join-Path $repoRoot 'vscode-prose'
$manifestPath = Join-Path $extensionDirectory 'package.json'
$iconPng = Join-Path $repoRoot 'assets\prose-icon.png'
$iconIco = Join-Path $repoRoot 'assets\prose.ico'
$distDirectory = Join-Path $repoRoot 'dist'
$runtimeOutput = Join-Path $distDirectory 'prose-win-x64'
$package = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$version = [string]$package.version
$vsixName = "Prose-$version.vsix"
$vsixPath = Join-Path $distDirectory $vsixName
$zipPath = Join-Path $distDirectory "Prose-$version-windows-x64.zip"

if (-not (Test-Path -LiteralPath $projectPath -PathType Leaf)) {
    throw "Prose project file not found: $projectPath"
}
if (-not (Test-Path -LiteralPath $iconIco -PathType Leaf) -or
    -not (Test-Path -LiteralPath $iconPng -PathType Leaf)) {
    throw 'Prose icon assets are missing. Generate them with assets\generate-icon.ps1.'
}
$project = [xml](Get-Content -LiteralPath $projectPath -Raw)
$projectVersion = [string](@($project.Project.PropertyGroup | Where-Object { $_.Version } |
    Select-Object -First 1)[0].Version)
if ($projectVersion -ne $version) {
    throw "Project version ($projectVersion) and VS Code extension version ($version) must match."
}
if (-not (Test-Path -LiteralPath $distDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $distDirectory | Out-Null
}

if (-not $SkipRuntimeBuild) {
    Write-Progress -Activity 'Building Prose release' -Status 'Publishing the self-contained Windows x64 runtime' -PercentComplete 10
    & dotnet publish $projectPath -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o $runtimeOutput
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }
}
Get-ChildItem -LiteralPath $runtimeOutput -Filter '*.pdb' -File -Recurse -ErrorAction SilentlyContinue |
    Remove-Item -Force
if (-not (Test-Path -LiteralPath (Join-Path $runtimeOutput 'prose.exe') -PathType Leaf)) {
    throw "Published Prose executable not found: $(Join-Path $runtimeOutput 'prose.exe')"
}
$versionCheck = & (Join-Path $runtimeOutput 'prose.exe') --version 2>&1
if ($LASTEXITCODE -ne 0 -or ([string]$versionCheck).Trim() -notmatch "^Prose $([regex]::Escape($version))") {
    throw "Published executable failed its version check: $versionCheck"
}

Copy-Item -LiteralPath $iconPng -Destination (Join-Path $extensionDirectory 'icon.png') -Force
if (-not $SkipExtensionPackage) {
    Write-Progress -Activity 'Building Prose release' -Status 'Packaging the VS Code extension' -PercentComplete 35
    $vscePath = Join-Path $extensionDirectory 'node_modules\.bin\vsce.cmd'
    if (-not (Test-Path -LiteralPath $vscePath -PathType Leaf)) {
        $vsce = Get-Command 'vsce.cmd' -ErrorAction SilentlyContinue
        if (-not $vsce) { $vsce = Get-Command 'vsce' -ErrorAction SilentlyContinue }
        if ($vsce) { $vscePath = $vsce.Source }
    }
    if (-not (Test-Path -LiteralPath $vscePath -PathType Leaf)) {
        throw 'The VS Code Extension CLI (vsce) is not installed. Run npm install in vscode-prose or install @vscode/vsce.'
    }
    Push-Location $extensionDirectory
    try {
        & $vscePath package --allow-missing-repository --out $vsixPath
        if ($LASTEXITCODE -ne 0) { throw "vsce package failed with exit code $LASTEXITCODE." }
    } finally {
        Pop-Location
    }
}
if (-not (Test-Path -LiteralPath $vsixPath -PathType Leaf)) {
    throw "Packaged VS Code extension not found: $vsixPath"
}

$stageDirectory = Join-Path $env:TEMP ('Prose-release-' + [Guid]::NewGuid().ToString('N'))
try {
    Write-Progress -Activity 'Building Prose release' -Status 'Assembling installer and documentation' -PercentComplete 60
    $stageDirectories = @(
        'installer', 'assets', 'dist\prose-win-x64', 'docs', 'examples'
    )
    foreach ($directory in $stageDirectories) {
        New-Item -ItemType Directory -Path (Join-Path $stageDirectory $directory) -Force | Out-Null
    }
    Copy-Item -LiteralPath (Join-Path $repoRoot 'install.bat') -Destination $stageDirectory
    Copy-Item -LiteralPath (Join-Path $repoRoot 'uninstall.bat') -Destination $stageDirectory
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'install.ps1') -Destination (Join-Path $stageDirectory 'installer')
    Copy-Item -LiteralPath $iconIco -Destination (Join-Path $stageDirectory 'assets')
    Copy-Item -LiteralPath (Join-Path $repoRoot 'README.md') -Destination $stageDirectory
    Copy-Item -Path (Join-Path $repoRoot 'docs\*') -Destination (Join-Path $stageDirectory 'docs') -Recurse
    Copy-Item -LiteralPath (Join-Path $repoRoot 'src\prose\stand-alone\first_run.prose') `
        -Destination (Join-Path $stageDirectory 'examples')
    Copy-Item -LiteralPath $vsixPath -Destination (Join-Path $stageDirectory 'dist')

    $runtimeFiles = @(Get-ChildItem -LiteralPath $runtimeOutput -File -Recurse |
        Where-Object { $_.Extension -ne '.pdb' })
    if ($runtimeFiles.Count -eq 0) { throw 'The runtime payload is empty.' }
    foreach ($file in $runtimeFiles) {
        $relative = $file.FullName.Substring($runtimeOutput.TrimEnd('\').Length).TrimStart('\')
        $destination = Join-Path (Join-Path $stageDirectory 'dist\prose-win-x64') $relative
        $parent = Split-Path -Parent $destination
        if (-not (Test-Path -LiteralPath $parent -PathType Container)) {
            New-Item -ItemType Directory -Path $parent -Force | Out-Null
        }
        Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
    }

    Write-Progress -Activity 'Building Prose release' -Status 'Creating the distributable archive' -PercentComplete 85
    Compress-Archive -Path (Join-Path $stageDirectory '*') -DestinationPath $zipPath `
        -CompressionLevel Optimal -Force
} finally {
    if (Test-Path -LiteralPath $stageDirectory -PathType Container) {
        Remove-Item -LiteralPath $stageDirectory -Recurse -Force
    }
    Write-Progress -Activity 'Building Prose release' -Completed
}

Write-Host "Release package: $zipPath" -ForegroundColor Green
Write-Host "VS Code extension: $vsixPath" -ForegroundColor Green
