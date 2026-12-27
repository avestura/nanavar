[CmdletBinding()]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')] [string] $Version = '0.1.1',
    [ValidatePattern('^[\w.-]+/[\w.-]+$')] [string] $Repository = 'avestura/nanavar'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'desktop/Nanavar/Nanavar.csproj'
$release = Join-Path $root 'artifacts/release'
New-Item -ItemType Directory -Path $release -Force | Out-Null
$buildRoot = Join-Path $root ('artifacts/staging/' + [guid]::NewGuid().ToString('N'))

function Write-NanavarChecksum([string] $File) {
    $hash = (Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $(Split-Path -Leaf $File)" | Set-Content -LiteralPath "$File.sha256" -Encoding ascii
}

foreach ($mode in @('desktop', 'portable')) {
    $portable = ($mode -eq 'portable').ToString().ToLowerInvariant()
    $staging = Join-Path $buildRoot $mode
    dotnet publish $project -c Release -r win-x64 --self-contained true --output $staging `
        "-p:PublishSingleFile=$portable" -p:NanavarHost=true -p:DebugType=None -p:DebugSymbols=false -p:ContinuousIntegrationBuild=true `
        "-p:Portable=$portable" "-p:ReleaseRepository=$Repository" "-p:Version=$Version"
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $mode" }

    $binary = Join-Path $staging 'Nanavar.exe'
    $null = Get-FileHash -LiteralPath $binary -Algorithm SHA256
    if ($mode -eq 'desktop') {
        $asset = Join-Path $release 'Nanavar-win-x64.zip'
        Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $staging -Force
        $temporary = Join-Path $buildRoot 'desktop.zip'
        $archive = [IO.Compression.ZipFile]::Open($temporary, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in Get-ChildItem -LiteralPath $staging -File -Recurse) {
                if ($file.Extension -in '.pdb', '.so', '.dylib' -or
                    $file.Name -in 'FastDownload.exe', 'FastDownload.runtimeconfig.json', 'FastDownload.deps.json') { continue }
                $entry = [IO.Path]::GetRelativePath($staging, $file.FullName).Replace('\', '/')
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry)
            }
        }
        finally { $archive.Dispose() }
        Move-Item -LiteralPath $temporary -Destination $asset -Force

        # Build the installer from the exact contents of the desktop ZIP.
        $tools = Join-Path $buildRoot 'tools'
        dotnet tool install wix --version 5.0.2 --tool-path $tools --allow-roll-forward
        if ($LASTEXITCODE -ne 0) { throw 'WiX tool restore failed' }
        $payload = Join-Path $buildRoot 'payload'
        [IO.Compression.ZipFile]::ExtractToDirectory($asset, $payload)
        $installer = Join-Path $release 'Nanavar-Setup-win-x64.msi'
        $icon = Join-Path $root 'desktop/Nanavar/Nanavar.ico'
        & (Join-Path $tools 'wix.exe') build (Join-Path $PSScriptRoot 'Nanavar.wxs') -arch x64 `
            -d "Version=$Version" -d "Icon=$icon" -d "Payload=$payload" -pdbtype none -o $installer
        if ($LASTEXITCODE -ne 0) { throw 'Windows Installer creation failed' }
        Write-NanavarChecksum $installer
        Get-Item -LiteralPath $installer
    }
    else {
        # Ignore symbols and non-Windows content contributed by BuildXL.
        $asset = Join-Path $release 'Nanavar-portable-win-x64.exe'
        Copy-Item -LiteralPath $binary -Destination $asset -Force
    }
    Write-NanavarChecksum $asset
    Get-Item -LiteralPath $asset
}

# Only remove the unique staging directory created by this invocation.
$stagingRoot = [IO.Path]::GetFullPath((Join-Path $root 'artifacts/staging'))
$resolved = (Resolve-Path -LiteralPath $buildRoot).Path
if ([IO.Path]::GetDirectoryName($resolved) -eq $stagingRoot -and [IO.Path]::GetFileName($resolved) -match '^[0-9a-f]{32}$') {
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
