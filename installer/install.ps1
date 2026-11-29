[CmdletBinding()]
param(
    [switch]$Interactive,
    [switch]$Uninstall,
    [switch]$NonInteractive,
    [string]$InstallDir,
    [ValidateSet('Auto', 'User', 'Machine')]
    [string]$Scope = 'Auto'
)

$ErrorActionPreference = 'Stop'
$script:ProductName = 'Prose-lang'
$script:ProductId = 'ProseLang'
$script:ProgIdPrefix = 'ProseLang.Script.'
$script:MetadataName = '.prose-install.json'
$script:RuntimeName = 'runtime'
$script:RuntimeMarkerName = '.prose-owned.json'
$script:RepoRoot = Split-Path -Parent $PSScriptRoot
$script:PayloadDirectory = Join-Path $script:RepoRoot 'dist\prose-win-x64'
$script:IconSource = Join-Path $script:RepoRoot 'assets\prose.ico'
$script:ExtensionVersion = '0.1.0'
$extensionManifestPath = Join-Path $script:RepoRoot 'vscode-prose\package.json'
if (Test-Path -LiteralPath $extensionManifestPath -PathType Leaf) {
    $script:ExtensionVersion = [string]((Get-Content -LiteralPath $extensionManifestPath -Raw | ConvertFrom-Json).version)
}
$script:VsixPath = Join-Path $script:RepoRoot ("dist\Prose-" + $script:ExtensionVersion + '.vsix')
if (-not (Test-Path -LiteralPath $script:VsixPath -PathType Leaf)) {
    $packagedExtensions = @(Get-ChildItem -LiteralPath (Join-Path $script:RepoRoot 'dist') `
        -Filter 'Prose-*.vsix' -File -ErrorAction SilentlyContinue)
    if ($packagedExtensions.Count -eq 1) { $script:VsixPath = $packagedExtensions[0].FullName }
}
$script:Esc = [char]27

function Write-ProseBanner {
    Write-Host ''
    Write-Host '  ____                        ' -ForegroundColor Cyan
    Write-Host ' |  _ \ _ __ ___  ___  ___    ' -ForegroundColor Cyan
    Write-Host " | |_) | '__/ _ \/ __|/ _ \   " -ForegroundColor Cyan
    Write-Host ' |  __/| | | (_) \__ \  __/   ' -ForegroundColor Cyan
    Write-Host ' |_|   |_|  \___/|___/\___|   ' -ForegroundColor Cyan
    Write-Host '       Windows Setup          ' -ForegroundColor DarkCyan
    Write-Host ''
}

function Write-Status {
    param(
        [Parameter(Mandatory = $true)][string]$Message,
        [ValidateSet('Info', 'Success', 'Warning', 'Error')][string]$Kind = 'Info'
    )
    $color = switch ($Kind) {
        Success { 'Green' }
        Warning { 'Yellow' }
        Error { 'Red' }
        default { 'Cyan' }
    }
    $ansi = switch ($Kind) {
        Success { '92' }
        Warning { '93' }
        Error { '91' }
        default { '96' }
    }
    $supportsAnsi = $false
    try { $supportsAnsi = [bool]$Host.UI.SupportsVirtualTerminal } catch { }
    if ($supportsAnsi -or $env:WT_SESSION -or $env:ANSICON) {
        Write-Host "$script:Esc[$($ansi)m$Message$script:Esc[0m"
    } else {
        Write-Host $Message -ForegroundColor $color
    }
}

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Get-DefaultInstallDirectory {
    return Join-Path $env:ProgramFiles 'Prose-lang'
}

function Get-FullInstallPath {
    param([Parameter(Mandatory = $true)][string]$Path)
    $fullPath = [System.IO.Path]::GetFullPath($Path.Trim())
    $root = [System.IO.Path]::GetPathRoot($fullPath)
    if ($fullPath.TrimEnd('\') -eq $root.TrimEnd('\')) {
        throw "The installation directory cannot be a drive root: $fullPath"
    }
    return $fullPath.TrimEnd('\')
}

function Assert-NotReparsePoint {
    param([string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return }
    $item = Get-Item -LiteralPath $Path -Force
    if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "Refusing to follow a symbolic link or junction in an installation path: $Path"
    }
}

function Assert-NoReparsePointInAncestors {
    param([string]$Path)
    $currentPath = [System.IO.Path]::GetFullPath($Path)
    while ($currentPath) {
        Assert-NotReparsePoint $currentPath
        $parent = [System.IO.Directory]::GetParent($currentPath)
        if ($null -eq $parent) { break }
        $currentPath = $parent.FullName
    }
}

function Assert-NoReparsePointsInTree {
    param([string]$Path)
    Assert-NotReparsePoint $Path
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { return }
    $linkedItem = Get-ChildItem -LiteralPath $Path -Force -Recurse |
        Where-Object { ($_.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0 } |
        Select-Object -First 1
    if ($linkedItem) {
        throw "Refusing to copy or remove a runtime containing a symbolic link or junction: $($linkedItem.FullName)"
    }
}

function Assert-InstallationMetadata {
    param([object]$Metadata, [string]$InstallPath)
    if ($Metadata.Product -ne $script:ProductId -or
        -not ([System.IO.Path]::GetFullPath([string]$Metadata.InstallDirectory).TrimEnd('\').Equals(
            $InstallPath, [StringComparison]::OrdinalIgnoreCase
        ))) {
        throw "Installation ownership could not be verified. No files were changed: $InstallPath"
    }
    if ($Metadata.Schema -ne 1 -or $Metadata.Scope -notin @('User', 'Machine') -or
        [string]$Metadata.InstallId -notmatch '^[0-9a-fA-F]{32}$') {
        throw "The installation metadata is invalid or unsupported. No files were changed: $InstallPath"
    }
    $expectedRuntime = Join-Path $InstallPath $script:RuntimeName
    if (-not [System.IO.Path]::GetFullPath([string]$Metadata.RuntimeDirectory).TrimEnd('\').Equals(
        $expectedRuntime, [StringComparison]::OrdinalIgnoreCase
    )) {
        throw "The metadata points outside the installation's runtime directory. No files were changed: $InstallPath"
    }
    if ([string]$Metadata.ProgId -ne ($script:ProgIdPrefix + [string]$Metadata.InstallId)) {
        throw "The registered file type does not match this installation. No files were changed: $InstallPath"
    }
    if ($null -eq $Metadata.RuntimeFiles) {
        throw "The installation file manifest is missing. No files were changed: $InstallPath"
    }
    foreach ($relative in @($Metadata.RuntimeFiles)) {
        $null = Resolve-RuntimeFile ([string]$Metadata.RuntimeDirectory) ([string]$relative)
    }
}

function Test-SameRuntimeManifest {
    param([object[]]$First, [object[]]$Second)
    $firstPaths = @($First | ForEach-Object { [string]$_ } | Sort-Object -Unique)
    $secondPaths = @($Second | ForEach-Object { [string]$_ } | Sort-Object -Unique)
    return [string]::Join("`n", $firstPaths).Equals(
        [string]::Join("`n", $secondPaths), [StringComparison]::OrdinalIgnoreCase
    )
}

function Assert-RuntimeOwnershipMarker {
    param([string]$RuntimeDirectory, [object]$Metadata)
    $markerPath = Join-Path $RuntimeDirectory $script:RuntimeMarkerName
    Assert-NotReparsePoint $markerPath
    if (-not (Test-Path -LiteralPath $markerPath -PathType Leaf)) {
        throw "The runtime ownership marker is missing. No files were changed: $RuntimeDirectory"
    }
    try { $marker = Get-Content -LiteralPath $markerPath -Raw | ConvertFrom-Json }
    catch { throw "The runtime ownership marker is unreadable. No files were changed: $RuntimeDirectory" }
    if ($marker.Product -ne $script:ProductId -or
        $marker.InstallId -ne $Metadata.InstallId -or
        -not (Test-SameRuntimeManifest @($marker.RuntimeFiles) @($Metadata.RuntimeFiles))) {
        throw "The runtime ownership marker does not match the installation manifest. No files were changed: $RuntimeDirectory"
    }
}

function Test-PathUnder {
    param([string]$Path, [string]$Parent)
    if ([string]::IsNullOrWhiteSpace($Path) -or [string]::IsNullOrWhiteSpace($Parent)) { return $false }
    $fullPath = [System.IO.Path]::GetFullPath($Path).TrimEnd('\')
    $fullParent = [System.IO.Path]::GetFullPath($Parent).TrimEnd('\')
    return $fullPath.Equals($fullParent, [StringComparison]::OrdinalIgnoreCase) -or
        $fullPath.StartsWith($fullParent + '\', [StringComparison]::OrdinalIgnoreCase)
}

function Resolve-InstallScope {
    param([string]$RequestedScope, [string]$Path)
    if ($RequestedScope -ne 'Auto') { return $RequestedScope }
    if ((Test-PathUnder $Path $env:ProgramFiles) -or
        (Test-PathUnder $Path ${env:ProgramFiles(x86)})) {
        return 'Machine'
    }
    return 'User'
}

function Get-EnvironmentTarget {
    param([string]$SelectedScope)
    if ($SelectedScope -eq 'Machine') {
        return [EnvironmentVariableTarget]::Machine
    }
    return [EnvironmentVariableTarget]::User
}

function Normalize-PathEntry {
    param([string]$Entry)
    $value = $Entry.Trim().Trim('"')
    if ([string]::IsNullOrWhiteSpace($value)) { return '' }
    try {
        return [System.IO.Path]::GetFullPath($value).TrimEnd('\')
    } catch {
        return $value.TrimEnd('\')
    }
}

function Test-PathEntryPresent {
    param([string]$CurrentPath, [string]$Entry)
    $normalized = Normalize-PathEntry $Entry
    if ([string]::IsNullOrWhiteSpace($CurrentPath)) { return $false }
    foreach ($item in ($CurrentPath -split ';')) {
        if ((Normalize-PathEntry $item).Equals($normalized, [StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    return $false
}

function Set-PathEntry {
    param(
        [string]$Entry,
        [string]$SelectedScope,
        [bool]$Remove
    )
    $target = Get-EnvironmentTarget $SelectedScope
    $current = [Environment]::GetEnvironmentVariable('Path', $target)
    $items = @()
    if (-not [string]::IsNullOrWhiteSpace($current)) {
        $items = @($current -split ';' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }
    $normalized = Normalize-PathEntry $Entry
    $present = Test-PathEntryPresent $current $Entry
    if ($Remove) {
        $items = @($items | Where-Object {
            -not ( (Normalize-PathEntry $_).Equals($normalized, [StringComparison]::OrdinalIgnoreCase) )
        })
    } elseif (-not $present) {
        $items += $Entry
    }
    $updated = if ($items.Count -gt 0) { $items -join ';' } else { $null }
    [Environment]::SetEnvironmentVariable('Path', $updated, $target)
}

function Notify-WindowsEnvironmentChanged {
    try {
        if (-not ('ProseInstallerShellNotify' -as [type])) {
            Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ProseInstallerShellNotify {
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessageTimeout(
        IntPtr hWnd, uint msg, IntPtr wParam, string lParam,
        uint flags, uint timeout, out IntPtr result);
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
}
'@ -ErrorAction Stop | Out-Null
        }
        $result = [IntPtr]::Zero
        [ProseInstallerShellNotify]::SendMessageTimeout(
            [IntPtr]0xffff, 0x001A, [IntPtr]::Zero, 'Environment', 0x0002, 5000, [ref]$result
        ) | Out-Null
        [ProseInstallerShellNotify]::SHChangeNotify(0x08000000, 0x0000, [IntPtr]::Zero, [IntPtr]::Zero)
    } catch {
        Write-Status "Windows could not broadcast the environment refresh: $($_.Exception.Message)" Warning
    }
}

function Get-RegistryClassesRoot {
    param([string]$SelectedScope, [bool]$Writable)
    $hive = if ($SelectedScope -eq 'Machine') {
        [Microsoft.Win32.Registry]::LocalMachine
    } else {
        [Microsoft.Win32.Registry]::CurrentUser
    }
    if ($Writable) {
        return $hive.CreateSubKey('Software\Classes', $true)
    }
    return $hive.OpenSubKey('Software\Classes', $false)
}

function Get-RegistryDefaultSnapshot {
    param([Microsoft.Win32.RegistryKey]$ClassesRoot, [string]$SubKeyPath)
    $key = $ClassesRoot.OpenSubKey($SubKeyPath, $false)
    if ($null -eq $key) {
        return [ordered]@{ KeyExisted = $false; ValueExisted = $false; Kind = ''; Value = $null }
    }
    try {
        $valueNames = @($key.GetValueNames())
        if ($valueNames -notcontains '') {
            return [ordered]@{ KeyExisted = $true; ValueExisted = $false; Kind = ''; Value = $null }
        }
        $kind = $key.GetValueKind('').ToString()
        $value = $key.GetValue('', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if ($kind -eq 'Binary' -or $kind -eq 'None') {
            $value = [Convert]::ToBase64String([byte[]]$value)
        }
        return [ordered]@{ KeyExisted = $true; ValueExisted = $true; Kind = $kind; Value = $value }
    } finally {
        $key.Dispose()
    }
}

function Set-RegistryDefaultFromSnapshot {
    param(
        [Microsoft.Win32.RegistryKey]$ClassesRoot,
        [string]$SubKeyPath,
        [object]$Snapshot
    )
    if ($Snapshot.KeyExisted) {
        $key = $ClassesRoot.CreateSubKey($SubKeyPath, $true)
        try {
            if ($Snapshot.ValueExisted) {
                $kind = [Enum]::Parse([Microsoft.Win32.RegistryValueKind], [string]$Snapshot.Kind)
                $value = $Snapshot.Value
                if ($Snapshot.Kind -eq 'Binary' -or $Snapshot.Kind -eq 'None') {
                    $value = [Convert]::FromBase64String([string]$Snapshot.Value)
                }
                $key.SetValue('', $value, $kind)
            } else {
                $key.DeleteValue('', $false)
            }
        } finally {
            $key.Dispose()
        }
    } else {
        $key = $ClassesRoot.OpenSubKey($SubKeyPath, $true)
        if ($null -ne $key) {
            try {
                $key.DeleteValue('', $false)
                $empty = $key.GetValueNames().Count -eq 0 -and $key.GetSubKeyNames().Count -eq 0
            } finally {
                $key.Dispose()
            }
            if ($empty) { $ClassesRoot.DeleteSubKey($SubKeyPath, $false) }
        }
    }
}

function Set-ProseFileAssociation {
    param(
        [Microsoft.Win32.RegistryKey]$ClassesRoot,
        [string]$ProgramId,
        [string]$OwnerId,
        [string]$Executable,
        [string]$Icon,
        [bool]$SetExtension
    )
    $programKey = $ClassesRoot.CreateSubKey($ProgramId, $true)
    try {
        $programKey.SetValue('', 'Prose script', [Microsoft.Win32.RegistryValueKind]::String)
        $programKey.SetValue('ProseOwner', $OwnerId, [Microsoft.Win32.RegistryValueKind]::String)
        $iconKey = $programKey.CreateSubKey('DefaultIcon', $true)
        try { $iconKey.SetValue('', "`"$Icon`",0", [Microsoft.Win32.RegistryValueKind]::String) }
        finally { $iconKey.Dispose() }
        $shellKey = $programKey.CreateSubKey('shell', $true)
        try { $shellKey.SetValue('', 'open', [Microsoft.Win32.RegistryValueKind]::String) }
        finally { $shellKey.Dispose() }
        $commandKey = $programKey.CreateSubKey('shell\open\command', $true)
        try { $commandKey.SetValue('', "`"$Executable`" `"%1`"", [Microsoft.Win32.RegistryValueKind]::String) }
        finally { $commandKey.Dispose() }
    } finally {
        $programKey.Dispose()
    }
    if ($SetExtension) {
        $extensionKey = $ClassesRoot.CreateSubKey('.prose', $true)
        try { $extensionKey.SetValue('', $ProgramId, [Microsoft.Win32.RegistryValueKind]::String) }
        finally { $extensionKey.Dispose() }
    }
}

function Get-RegistryDefaultValue {
    param([Microsoft.Win32.RegistryKey]$ClassesRoot, [string]$SubKeyPath)
    $key = $ClassesRoot.OpenSubKey($SubKeyPath, $false)
    if ($null -eq $key) { return $null }
    try { return $key.GetValue('', $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames) }
    finally { $key.Dispose() }
}

function Get-CodeCommand {
    $command = Get-Command 'code.cmd' -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $command = Get-Command 'code' -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Microsoft VS Code\bin\code.cmd'),
        (Join-Path $env:ProgramFiles 'Microsoft VS Code\bin\code.cmd'),
        (Join-Path ${env:ProgramFiles(x86)} 'Microsoft VS Code\bin\code.cmd')
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    return $null
}

function Offer-VSCodeExtensionInstall {
    param([bool]$NonInteractive)
    if ($NonInteractive) { return }
    $codeCommand = Get-CodeCommand
    if (-not $codeCommand) {
        $vscodePath = Join-Path $env:LOCALAPPDATA 'Programs\Microsoft VS Code\Code.exe'
        if (Test-Path -LiteralPath $vscodePath) {
            Write-Status 'VS Code was detected, but its code command is not available.' Warning
            Write-Host 'Enable the "code" command in PATH or install the VSIX manually.'
        } else {
            Write-Host 'VS Code was not detected. It is optional; install the extension later from its VSIX.'
        }
        return
    }
    if (-not (Test-Path -LiteralPath $script:VsixPath -PathType Leaf)) {
        Write-Status "VS Code CLI found, but the extension package is missing: $script:VsixPath" Warning
        Write-Host 'Build it with installer\build-release.ps1 or install it manually after packaging.'
        return
    }
    Write-Host ''
    $answer = Read-Host 'Install the Prose VS Code extension now? [Y/n]'
    if ($answer -and $answer -notmatch '^(y|yes)$') { return }
    Write-Progress -Activity 'Installing Prose VS Code extension' -Status 'Running VS Code CLI' -PercentComplete 40
    & $codeCommand --install-extension $script:VsixPath --force
    $codeExit = $LASTEXITCODE
    Write-Progress -Activity 'Installing Prose VS Code extension' -Completed
    if ($codeExit -eq 0) {
        Write-Status 'VS Code extension installed.' Success
    } else {
        Write-Status "VS Code CLI returned exit code $codeExit. Install the VSIX manually if needed." Warning
    }
}

function Offer-VSCodeExtensionRemoval {
    param([bool]$NonInteractive)
    if ($NonInteractive) { return }
    $codeCommand = Get-CodeCommand
    if (-not $codeCommand) { return }
    $extensions = @(& $codeCommand --list-extensions 2>$null)
    if ($LASTEXITCODE -ne 0 -or $extensions -notcontains 'prose-lang.prose-language') { return }
    $answer = Read-Host 'Remove the Prose VS Code extension too? [y/N]'
    if ($answer -notmatch '^(y|yes)$') { return }
    & $codeCommand --uninstall-extension 'prose-lang.prose-language'
    if ($LASTEXITCODE -eq 0) {
        Write-Status 'Prose VS Code extension removed.' Success
    } else {
        Write-Status 'VS Code could not remove the extension. Remove it from the Extensions view.' Warning
    }
}

function Invoke-ElevatedRestart {
    param(
        [string]$Path,
        [string]$SelectedScope,
        [bool]$ForUninstall
    )
    $quotedScript = '"' + $PSCommandPath.Replace('"', '""') + '"'
    $quotedPath = '"' + $Path.Replace('"', '""') + '"'
    $arguments = "-NoProfile -ExecutionPolicy Bypass -File $quotedScript"
    if ($ForUninstall) {
        $arguments += " -Uninstall -InstallDir $quotedPath -NonInteractive"
    } else {
        $arguments += " -InstallDir $quotedPath -Scope $SelectedScope -NonInteractive"
    }
    try {
        $powershellName = if ($PSVersionTable.PSVersion.Major -ge 6) { 'pwsh.exe' } else { 'powershell.exe' }
        $powershellExe = Join-Path $PSHOME $powershellName
        if (-not (Test-Path -LiteralPath $powershellExe -PathType Leaf)) {
            throw "Could not find the PowerShell executable to request elevation: $powershellExe"
        }
        $process = Start-Process -FilePath $powershellExe -ArgumentList $arguments -Verb RunAs -Wait -PassThru
        return $process.ExitCode
    } catch {
        Write-Status 'Elevation was cancelled or could not be started. No privileged changes were made.' Warning
        return 2
    }
}

function Get-SafeRelativePath {
    param([string]$BaseDirectory, [string]$FullPath)
    $base = [System.IO.Path]::GetFullPath($BaseDirectory).TrimEnd('\') + '\'
    $full = [System.IO.Path]::GetFullPath($FullPath)
    if (-not $full.StartsWith($base, [StringComparison]::OrdinalIgnoreCase)) {
        throw "A payload file is outside the expected directory: $FullPath"
    }
    $relative = $full.Substring($base.Length)
    if ($relative -match '(^|[\\/])\.\.([\\/]|$)' -or [System.IO.Path]::IsPathRooted($relative)) {
        throw "Unsafe relative payload path: $relative"
    }
    return $relative
}

function Resolve-RuntimeFile {
    param([string]$RuntimeDirectory, [string]$RelativePath)
    if ([System.IO.Path]::IsPathRooted($RelativePath) -or
        $RelativePath -match '(^|[\\/])\.\.([\\/]|$)') {
        throw "Invalid installed-file manifest entry: $RelativePath"
    }
    $resolved = [System.IO.Path]::GetFullPath((Join-Path $RuntimeDirectory $RelativePath))
    $base = [System.IO.Path]::GetFullPath($RuntimeDirectory).TrimEnd('\') + '\'
    if (-not $resolved.StartsWith($base, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Installed-file manifest path escapes the runtime directory: $RelativePath"
    }
    return $resolved
}

function Invoke-Install {
    param(
        [Parameter(Mandatory = $true)][string]$RequestedPath,
        [string]$RequestedScope = 'Auto',
        [bool]$NonInteractive = $false
    )

    $installPath = Get-FullInstallPath $RequestedPath
    $selectedScope = Resolve-InstallScope $RequestedScope $installPath
    if ($selectedScope -eq 'Machine' -and -not (Test-IsAdministrator)) {
        Write-Status 'A machine-wide installation requires administrator permission.' Info
        $exitCode = Invoke-ElevatedRestart $installPath $selectedScope $false
        if ($exitCode -eq 0) { Offer-VSCodeExtensionInstall $false }
        return $exitCode
    }

    $metadataPath = Join-Path $installPath $script:MetadataName
    $runtimePath = Join-Path $installPath $script:RuntimeName
    $metadata = $null
    Assert-NoReparsePointInAncestors $installPath
    Assert-NotReparsePoint $metadataPath
    if (Test-Path -LiteralPath $metadataPath -PathType Leaf) {
        try { $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json }
        catch { throw "The existing installation metadata is unreadable. It was left untouched: $metadataPath" }
        Assert-InstallationMetadata $metadata $installPath
        if ($metadata.Scope -ne $selectedScope) {
            throw "This installation uses $($metadata.Scope) scope. Uninstall it before changing to $selectedScope scope."
        }
        Write-Status "Existing Prose installation found. Upgrading in place: $installPath" Info
    } elseif (Test-Path -LiteralPath $installPath) {
        if (-not (Test-Path -LiteralPath $installPath -PathType Container)) {
            throw "The selected installation path exists but is not a directory: $installPath"
        }
        $existingItems = @(Get-ChildItem -LiteralPath $installPath -Force)
        if ($existingItems.Count -gt 0) {
            throw "The selected directory is not an existing Prose installation and is not empty. Choose another directory: $installPath"
        }
    }

    if (-not (Test-Path -LiteralPath $script:PayloadDirectory -PathType Container)) {
        throw "The self-contained Prose runtime is missing: $script:PayloadDirectory`nRun installer\build-release.ps1 first."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $script:PayloadDirectory 'prose.exe') -PathType Leaf)) {
        throw "The published executable is missing from: $script:PayloadDirectory"
    }
    if (-not (Test-Path -LiteralPath $script:IconSource -PathType Leaf)) {
        throw "The Prose file icon is missing: $script:IconSource"
    }

    $ownerId = if ($metadata) { [string]$metadata.InstallId } else { [Guid]::NewGuid().ToString('N') }
    $programId = if ($metadata) {
        [string]$metadata.ProgId
    } else {
        $script:ProgIdPrefix + $ownerId
    }
    $previousAssociation = if ($metadata) {
        $metadata.AssociationPrevious
    } else {
        $null
    }
    $ownedBefore = @()
    if ($metadata) { $ownedBefore = @($metadata.RuntimeFiles | ForEach-Object { [string]$_ }) }

    Assert-NotReparsePoint $runtimePath
    if ((Test-Path -LiteralPath $runtimePath) -and
        -not (Test-Path -LiteralPath $runtimePath -PathType Container)) {
        throw "The runtime path exists but is not a directory. It was left untouched: $runtimePath"
    }
    if (Test-Path -LiteralPath $runtimePath -PathType Container) {
        Assert-NoReparsePointsInTree $runtimePath
        if (-not $metadata) {
            throw "The runtime directory exists but is not owned by this Prose installation. It was left untouched: $runtimePath"
        }
        Assert-RuntimeOwnershipMarker $runtimePath $metadata
    }

    $createdInstallDirectory = $false
    if (-not (Test-Path -LiteralPath $installPath)) {
        New-Item -ItemType Directory -Path $installPath | Out-Null
        $createdInstallDirectory = $true
    }

    $guid = [Guid]::NewGuid().ToString('N')
    $stageRuntime = Join-Path $installPath ('.prose-stage-' + $guid)
    $runtimeBackup = Join-Path $installPath ('.prose-backup-' + $guid)
    $runtimeMovedToBackup = $false
    $newRuntimeInstalled = $false
    $pathBefore = [Environment]::GetEnvironmentVariable('Path', (Get-EnvironmentTarget $selectedScope))
    $classesRoot = $null
    $associationBefore = $null
    $associationWritten = $false
    $programKeyCreated = $false
    $registryApplied = $false
    $metadataWritten = $false
    $tempMetadataPath = $null

    try {
        Write-Progress -Activity 'Installing Prose' -Status 'Preparing isolated runtime' -PercentComplete 10
        if (Test-Path -LiteralPath $runtimePath -PathType Container) {
            Copy-Item -LiteralPath $runtimePath -Destination $stageRuntime -Recurse
        } else {
            New-Item -ItemType Directory -Path $stageRuntime | Out-Null
        }

        $payloadFiles = @(Get-ChildItem -LiteralPath $script:PayloadDirectory -File -Recurse |
            Where-Object { $_.Extension -ne '.pdb' })
        if ($payloadFiles.Count -eq 0) { throw 'The published runtime folder contains no distributable files.' }
        $newOwnedFiles = [System.Collections.Generic.List[string]]::new()
        foreach ($file in $payloadFiles) {
            $relative = Get-SafeRelativePath $script:PayloadDirectory $file.FullName
            $destination = Resolve-RuntimeFile $stageRuntime $relative
            if ((Test-Path -LiteralPath $destination) -and $ownedBefore -notcontains $relative) {
                throw "A file in the runtime directory is not owned by Prose and would be overwritten. Choose another installation folder or move it first: $destination"
            }
            $parent = Split-Path -Parent $destination
            if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
            Copy-Item -LiteralPath $file.FullName -Destination $destination -Force
            $newOwnedFiles.Add($relative)
        }

        $iconRelative = 'prose.ico'
        $iconDestination = Resolve-RuntimeFile $stageRuntime $iconRelative
        if ((Test-Path -LiteralPath $iconDestination) -and $ownedBefore -notcontains $iconRelative) {
            throw "An unrelated file already uses the Prose icon path. It was left untouched: $iconDestination"
        }
        Copy-Item -LiteralPath $script:IconSource -Destination $iconDestination -Force
        $newOwnedFiles.Add($iconRelative)

        foreach ($oldFile in $ownedBefore) {
            if ($oldFile -eq $script:RuntimeMarkerName -or $newOwnedFiles.Contains($oldFile)) { continue }
            $oldPath = Resolve-RuntimeFile $stageRuntime $oldFile
            if (Test-Path -LiteralPath $oldPath -PathType Leaf) {
                Remove-Item -LiteralPath $oldPath -Force
            }
        }
        $newOwnedFiles.Add($script:RuntimeMarkerName)
        $marker = [ordered]@{
            Product = $script:ProductId
            InstallId = $ownerId
            RuntimeFiles = @($newOwnedFiles.ToArray())
        }
        [System.IO.File]::WriteAllText(
            (Join-Path $stageRuntime $script:RuntimeMarkerName),
            ($marker | ConvertTo-Json),
            [System.Text.UTF8Encoding]::new($false)
        )

        Write-Progress -Activity 'Installing Prose' -Status 'Staging executable and icon' -PercentComplete 45
        if (Test-Path -LiteralPath $runtimePath -PathType Container) {
            Move-Item -LiteralPath $runtimePath -Destination $runtimeBackup
            $runtimeMovedToBackup = $true
        }
        Move-Item -LiteralPath $stageRuntime -Destination $runtimePath
        $newRuntimeInstalled = $true

        $executablePath = Join-Path $runtimePath 'prose.exe'
        $iconPath = Join-Path $runtimePath 'prose.ico'
        $versionOutput = & $executablePath --version 2>&1
        if ($LASTEXITCODE -ne 0) { throw "The installed executable failed its version check: $versionOutput" }
        $version = ([string]$versionOutput).Trim()

        Write-Progress -Activity 'Installing Prose' -Status 'Registering PATH and .prose file type' -PercentComplete 70
        $classesRoot = Get-RegistryClassesRoot $selectedScope $true
        if ($null -eq $classesRoot) { throw "Could not open the $selectedScope file-association registry hive." }
        $associationBefore = Get-RegistryDefaultSnapshot $classesRoot '.prose'
        if (-not $metadata) { $previousAssociation = $associationBefore }
        $currentAssociation = Get-RegistryDefaultValue $classesRoot '.prose'
        $setExtension = (-not $metadata) -or ([string]$currentAssociation -eq $programId)
        if (-not $setExtension) {
            Write-Status 'The .prose association was changed after the previous install; preserving the current choice.' Warning
        }
        $programKeyCreated = $true
        $associationWritten = $setExtension
        Set-ProseFileAssociation $classesRoot $programId $ownerId $executablePath $iconPath $setExtension

        $pathAlreadyPresent = Test-PathEntryPresent $pathBefore $runtimePath
        $pathAdded = if ($metadata) { [bool]$metadata.PathAdded } else { -not $pathAlreadyPresent }
        if (-not $pathAlreadyPresent) {
            Set-PathEntry $runtimePath $selectedScope $false
            $pathAdded = $true
        }
        $registryApplied = $true

        $state = [ordered]@{
            Product = $script:ProductId
            Schema = 1
            InstallId = $ownerId
            InstallDirectory = $installPath
            RuntimeDirectory = $runtimePath
            Scope = $selectedScope
            PathAdded = $pathAdded
            ProgId = $programId
            AssociationPrevious = $previousAssociation
            RuntimeFiles = @($newOwnedFiles.ToArray())
            Version = $version
            UpdatedUtc = [DateTime]::UtcNow.ToString('o')
        }
        $tempMetadataPath = Join-Path $installPath ($script:MetadataName + '.' + $guid + '.tmp')
        [System.IO.File]::WriteAllText(
            $tempMetadataPath,
            ($state | ConvertTo-Json -Depth 10),
            [System.Text.UTF8Encoding]::new($false)
        )
        Move-Item -LiteralPath $tempMetadataPath -Destination $metadataPath -Force
        $metadataWritten = $true
        $registryApplied = $false
        $associationWritten = $false
        $programKeyCreated = $false
        Write-Progress -Activity 'Installing Prose' -Completed

        if ($runtimeMovedToBackup -and (Test-Path -LiteralPath $runtimeBackup)) {
            try { Remove-Item -LiteralPath $runtimeBackup -Recurse -Force }
            catch { Write-Status "Previous runtime backup could not be removed: $runtimeBackup" Warning }
        }
        Notify-WindowsEnvironmentChanged
        Write-Status "$version installed to $installPath" Success
        Write-Status "PATH scope: $selectedScope. Executable: $executablePath" Success
        Write-Host 'Open a new terminal to use the updated PATH. Restart Explorer to refresh .prose icons and associations.'
        return 0
    } catch {
        Write-Progress -Activity 'Installing Prose' -Completed
        if ($tempMetadataPath -and (Test-Path -LiteralPath $tempMetadataPath)) {
            Remove-Item -LiteralPath $tempMetadataPath -Force -ErrorAction SilentlyContinue
        }
        if (-not $metadataWritten) {
            if ($registryApplied -or $associationWritten -or $programKeyCreated) {
                try {
                    if ($null -ne $classesRoot) {
                        if ($associationWritten -and $null -ne $associationBefore -and
                            [string](Get-RegistryDefaultValue $classesRoot '.prose') -eq $programId) {
                            Set-RegistryDefaultFromSnapshot $classesRoot '.prose' $associationBefore
                        }
                        if ($programKeyCreated) {
                            $programKey = $classesRoot.OpenSubKey($programId, $true)
                            if ($null -ne $programKey) {
                                $isOwnedProgram = $false
                                try {
                                    $isOwnedProgram = [string]$programKey.GetValue('ProseOwner', '') -eq $ownerId
                                } finally { $programKey.Dispose() }
                                if ($isOwnedProgram) { $classesRoot.DeleteSubKeyTree($programId, $false) }
                            }
                        }
                    }
                    if (-not (Test-PathEntryPresent $pathBefore $runtimePath)) {
                        Set-PathEntry $runtimePath $selectedScope $true
                    }
                } catch {
                    Write-Status "Rollback of system integration needs attention: $($_.Exception.Message)" Error
                }
            }
            if ($newRuntimeInstalled -and (Test-Path -LiteralPath $runtimePath)) {
                if (Test-Path -LiteralPath $stageRuntime) {
                    Remove-Item -LiteralPath $stageRuntime -Recurse -Force -ErrorAction SilentlyContinue
                }
                if ($createdInstallDirectory -and (Test-Path -LiteralPath $installPath) -and
                    @(Get-ChildItem -LiteralPath $installPath -Force).Count -eq 0) {
                    Remove-Item -LiteralPath $installPath -Force -ErrorAction SilentlyContinue
                }
                Move-Item -LiteralPath $runtimePath -Destination $stageRuntime -ErrorAction SilentlyContinue
            }
            if ($runtimeMovedToBackup -and (Test-Path -LiteralPath $runtimeBackup)) {
                if (Test-Path -LiteralPath $runtimePath) {
                    Remove-Item -LiteralPath $runtimePath -Recurse -Force -ErrorAction SilentlyContinue
                }
                Move-Item -LiteralPath $runtimeBackup -Destination $runtimePath -ErrorAction SilentlyContinue
            }
            if (Test-Path -LiteralPath $stageRuntime) {
                Remove-Item -LiteralPath $stageRuntime -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
        throw
    } finally {
        if ($null -ne $classesRoot) { $classesRoot.Dispose() }
    }
}

function Invoke-Uninstall {
    param(
        [Parameter(Mandatory = $true)][string]$RequestedPath,
        [bool]$NonInteractive = $false
    )

    $installPath = Get-FullInstallPath $RequestedPath
    $metadataPath = Join-Path $installPath $script:MetadataName
    Assert-NoReparsePointInAncestors $installPath
    Assert-NotReparsePoint $metadataPath
    if (-not (Test-Path -LiteralPath $metadataPath -PathType Leaf)) {
        throw "No Prose-managed installation was found at: $installPath"
    }
    try { $metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json }
    catch { throw "Installation metadata is unreadable; files were left untouched: $metadataPath" }
    Assert-InstallationMetadata $metadata $installPath
    if ((Test-Path -LiteralPath $metadata.RuntimeDirectory) -and
        -not (Test-Path -LiteralPath $metadata.RuntimeDirectory -PathType Container)) {
        throw "The recorded runtime path is not a directory. No files were changed: $($metadata.RuntimeDirectory)"
    }
    Assert-NoReparsePointsInTree ([string]$metadata.RuntimeDirectory)
    if (Test-Path -LiteralPath $metadata.RuntimeDirectory -PathType Container) {
        Assert-RuntimeOwnershipMarker ([string]$metadata.RuntimeDirectory) $metadata
    }
    if ($metadata.Scope -eq 'Machine' -and -not (Test-IsAdministrator)) {
        Write-Status 'Removing a machine-wide installation requires administrator permission.' Info
        $exitCode = Invoke-ElevatedRestart $installPath 'Machine' $true
        if ($exitCode -eq 0) { Offer-VSCodeExtensionRemoval $false }
        return $exitCode
    }

    $classesRoot = $null
    try {
        Write-Progress -Activity 'Uninstalling Prose' -Status 'Removing registered file type and PATH entry' -PercentComplete 20
        $classesRoot = Get-RegistryClassesRoot ([string]$metadata.Scope) $true
        if ($null -ne $classesRoot) {
            $currentAssociation = Get-RegistryDefaultValue $classesRoot '.prose'
            if ([string]$currentAssociation -eq [string]$metadata.ProgId) {
                Set-RegistryDefaultFromSnapshot $classesRoot '.prose' $metadata.AssociationPrevious
            } else {
                Write-Status 'The current .prose association is not Prose-owned; preserving it.' Warning
            }
            $programKey = $classesRoot.OpenSubKey([string]$metadata.ProgId, $true)
            if ($null -ne $programKey) {
                $isOwnedProgram = $false
                try {
                    $isOwnedProgram = [string]$programKey.GetValue('ProseOwner', '') -eq [string]$metadata.InstallId
                } finally { $programKey.Dispose() }
                if ($isOwnedProgram) { $classesRoot.DeleteSubKeyTree([string]$metadata.ProgId, $false) }
            }
        }

        if ([bool]$metadata.PathAdded) {
            Set-PathEntry ([string]$metadata.RuntimeDirectory) ([string]$metadata.Scope) $true
        }
        Notify-WindowsEnvironmentChanged

        Write-Progress -Activity 'Uninstalling Prose' -Status 'Removing only manifest-owned runtime files' -PercentComplete 55
        $runtimePath = [string]$metadata.RuntimeDirectory
        if (Test-Path -LiteralPath $runtimePath -PathType Container) {
            foreach ($relative in @($metadata.RuntimeFiles)) {
                $ownedPath = Resolve-RuntimeFile $runtimePath ([string]$relative)
                if (Test-Path -LiteralPath $ownedPath -PathType Leaf) {
                    Remove-Item -LiteralPath $ownedPath -Force
                }
            }
            $directories = @(Get-ChildItem -LiteralPath $runtimePath -Directory -Recurse -Force |
                Sort-Object { $_.FullName.Length } -Descending)
            foreach ($directory in $directories) {
                if (@(Get-ChildItem -LiteralPath $directory.FullName -Force).Count -eq 0) {
                    Remove-Item -LiteralPath $directory.FullName -Force
                }
            }
            if (@(Get-ChildItem -LiteralPath $runtimePath -Force).Count -eq 0) {
                Remove-Item -LiteralPath $runtimePath -Force
            } else {
                Write-Status "Unowned files remain in the runtime directory and were preserved: $runtimePath" Warning
            }
        }

        Remove-Item -LiteralPath $metadataPath -Force
        $remaining = @(Get-ChildItem -LiteralPath $installPath -Force)
        if ($remaining.Count -eq 0) {
            Remove-Item -LiteralPath $installPath -Force
        } else {
            Write-Status "Unrelated files remain and were preserved: $installPath" Warning
        }
        Write-Progress -Activity 'Uninstalling Prose' -Completed
        Write-Status 'Prose-owned files and system integration have been removed.' Success
        Write-Host 'Open a new terminal for the updated PATH. Restart Explorer if the old file icon remains visible.'
        Offer-VSCodeExtensionRemoval $NonInteractive
        return 0
    } finally {
        if ($null -ne $classesRoot) { $classesRoot.Dispose() }
    }
}

function Invoke-InteractiveMenu {
    Write-ProseBanner
    Write-Host '  1. Install or upgrade Prose'
    Write-Host '  2. Uninstall Prose'
    Write-Host '  3. Exit'
    $choice = Read-Host '  Choose an option'
    switch ($choice) {
        '1' {
            $defaultPath = Get-DefaultInstallDirectory
            $answer = Read-Host "  Install directory [$defaultPath]"
            if ([string]::IsNullOrWhiteSpace($answer)) { $answer = $defaultPath }
            $selectedScope = Resolve-InstallScope $Scope (Get-FullInstallPath $answer)
            $code = Invoke-Install $answer $selectedScope $false
            if ($code -eq 0 -and $selectedScope -ne 'Machine') {
                Offer-VSCodeExtensionInstall $false
            }
            return $code
        }
        '2' {
            $defaultPath = Get-DefaultInstallDirectory
            $metadataPath = Join-Path $defaultPath $script:MetadataName
            $answer = $defaultPath
            if (-not (Test-Path -LiteralPath $metadataPath)) {
                $answer = Read-Host '  Enter the Prose installation directory to remove'
            }
            if ([string]::IsNullOrWhiteSpace($answer)) { return 2 }
            return Invoke-Uninstall $answer $false
        }
        default {
            Write-Status 'Cancelled. No changes were made.' Info
            return 0
        }
    }
}

try {
    if ($Interactive) {
        $result = Invoke-InteractiveMenu
        exit $result
    }
    if ($Uninstall) {
        if ([string]::IsNullOrWhiteSpace($InstallDir)) {
            $defaultPath = Get-DefaultInstallDirectory
            if (Test-Path -LiteralPath (Join-Path $defaultPath $script:MetadataName)) {
                $InstallDir = $defaultPath
            } else {
                $InstallDir = Read-Host 'Enter the Prose installation directory to remove'
            }
        }
        if ([string]::IsNullOrWhiteSpace($InstallDir)) {
            Write-Status 'Uninstall cancelled. No changes were made.' Warning
            exit 2
        }
        $result = Invoke-Uninstall $InstallDir $NonInteractive
        exit $result
    }
    if ([string]::IsNullOrWhiteSpace($InstallDir)) {
        $InstallDir = Get-DefaultInstallDirectory
    }
    $selectedScope = Resolve-InstallScope $Scope (Get-FullInstallPath $InstallDir)
    $result = Invoke-Install $InstallDir $selectedScope $NonInteractive
    if ($result -eq 0 -and $selectedScope -ne 'Machine') {
        Offer-VSCodeExtensionInstall $NonInteractive
    }
    exit $result
} catch {
    Write-Status $_.Exception.Message Error
    Write-Host 'No unrelated files are removed by this installer. Check the directory and permissions, then try again.'
    exit 1
}
