<#
.SYNOPSIS
    Builds the Stream Studio installer (Setup.exe) and a portable zip.

.DESCRIPTION
    1. Publishes StreamStudio.App self-contained for win-x64, so the PC it's installed on doesn't need .NET.
       The built-in video engine host (StreamStudio.Engine.exe) is published as one self-contained file into its
       engine\ folder. The OBS runtime it drives isn't bundled: the setup wizard downloads it (pinned SHA-256).
       THIRD-PARTY-NOTICES.md is copied in, with the licence files of ONNX Runtime (the face models' engine) in
       licences\onnxruntime.
    2. Packs the output with Velopack (vpk, pinned in .config/dotnet-tools.json):
         - StreamStudio-win-Setup.exe   per-user install (no admin), Start menu + desktop shortcuts,
                                        installs the Microsoft Edge WebView2 runtime if it's missing
         - StreamStudio-win-Portable.zip  unzip-and-run copy
         - *.nupkg + releases.*.json      packages for the app's built-in release update feed
    3. Prints the SHA-256 of every file it produced.

    Unless you sign it, the installer isn't code-signed, so Windows SmartScreen shows "Windows protected your PC"
    the first time; click "More info" > "Run anyway". To sign, pass -AzureSigningFile (Azure Artifact Signing) or
    -SignParams (signtool); see `dotnet vpk pack -h`.

.PARAMETER Version
    SemVer version for the package. Defaults to <Version> in Directory.Build.props.

.PARAMETER OutputDir
    Where the installer and zip go. Defaults to artifacts/releases (git-ignored).

.PARAMETER UpdateFeedUrl
    Public HTTPS GitHub repository URL embedded in the app for its Velopack update feed.

.PARAMETER AzureSigningFile
    Path to the Azure Artifact Signing metadata JSON file (Endpoint, CodeSigningAccountName, CertificateProfileName).
    Signs the app, the installer and the update packages. You need to be signed in to Azure first (`az login`; the
    release workflow does it for you).

.EXAMPLE
    pwsh build/package.ps1

.EXAMPLE
    pwsh build/package.ps1 -Version 0.9.0 -OutputDir C:\temp\ss
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$OutputDir,
    [string]$UpdateFeedUrl = 'https://github.com/ghuumi/StreamStudio',
    [switch]$NoReadyToRun,
    [string]$SignParams,
    [string]$AzureSigningFile
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Invoke-Checked {
    param([string]$What, [scriptblock]$Command)
    Write-Host "==> $What" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)." }
}

$desktop = Split-Path -Parent $PSScriptRoot
$appProject = Join-Path $desktop 'src\StreamStudio.App\StreamStudio.App.csproj'
$artifacts = Join-Path $desktop 'artifacts'
$publishDir = Join-Path $artifacts "publish\$Runtime"
if (-not $OutputDir) { $OutputDir = Join-Path $artifacts 'releases' }
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

if (-not $Version) {
    [xml]$props = Get-Content -Raw (Join-Path $desktop 'Directory.Build.props')
    $versionNode = $props.SelectSingleNode('/Project/PropertyGroup/Version')
    if ($versionNode) { $Version = $versionNode.InnerText.Trim() }
    if (-not $Version) { throw 'No <Version> in Directory.Build.props; pass -Version.' }
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "Version '$Version' isn't SemVer (e.g. 1.2.3 or 1.2.3-beta.1)."
}
if ($UpdateFeedUrl -notmatch '^https://github\.com/[0-9A-Za-z_.-]+/[0-9A-Za-z_.-]+/?$') {
    throw "Update feed '$UpdateFeedUrl' isn't a public HTTPS GitHub repository URL."
}

Push-Location $desktop
try {
    Invoke-Checked 'Restoring the vpk tool' { dotnet tool restore }

    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    $readyToRun = if ($NoReadyToRun) { 'false' } else { 'true' }
    Invoke-Checked "Publishing Stream Studio $Version ($Runtime, self-contained)" {
        dotnet publish $appProject -c $Configuration -r $Runtime --self-contained true `
            "-p:Version=$Version" "-p:PublishReadyToRun=$readyToRun" `
            "-p:StreamStudioUpdateFeedUrl=$UpdateFeedUrl" -o $publishDir --nologo
    }

    $mainExe = Join-Path $publishDir 'StreamStudio.exe'
    if (-not (Test-Path $mainExe)) { throw "Publish didn't produce $mainExe." }

    $engineProject = Join-Path $desktop 'src\StreamStudio.Engine\StreamStudio.Engine.csproj'
    $engineDir = Join-Path $publishDir 'engine'
    Invoke-Checked "Publishing the video engine host ($Runtime, one self-contained file)" {
        dotnet publish $engineProject -c $Configuration -r $Runtime "-p:Version=$Version" -o $engineDir --nologo
    }
    $engineExe = Join-Path $engineDir 'StreamStudio.Engine.exe'
    if (-not (Test-Path $engineExe)) { throw "Publish didn't produce $engineExe." }
    Copy-Item (Join-Path $desktop 'THIRD-PARTY-NOTICES.md') $publishDir -Force
    Copy-Item (Join-Path $desktop 'LICENSE') $publishDir -Force

    # The face models run on ONNX Runtime, whose licence asks that it and the notices for the libraries built into it
    # travel with every copy. They sit in its NuGet package, not in the publish output; THIRD-PARTY-NOTICES.md says where.
    [xml]$packageProps = Get-Content -Raw (Join-Path $desktop 'Directory.Packages.props')
    $ortPin = $packageProps.SelectSingleNode("//PackageVersion[@Include='Microsoft.ML.OnnxRuntime']")
    if (-not $ortPin) { throw 'Directory.Packages.props has no Microsoft.ML.OnnxRuntime version.' }
    $packagesRoot = ((dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', '').Trim()
    if ($LASTEXITCODE -ne 0 -or -not $packagesRoot) { throw "Couldn't find the NuGet packages folder." }
    $ortPackage = Join-Path $packagesRoot "microsoft.ml.onnxruntime\$($ortPin.GetAttribute('Version'))"
    $ortNotices = Join-Path $publishDir 'licences\onnxruntime'
    New-Item -ItemType Directory -Force -Path $ortNotices | Out-Null
    foreach ($name in 'LICENSE', 'ThirdPartyNotices.txt') {
        $source = Join-Path $ortPackage $name
        if (-not (Test-Path $source)) { throw "ONNX Runtime's $name isn't in $ortPackage, and it has to ship with the installer." }
        Copy-Item $source $ortNotices -Force
    }

    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    $packArgs = @(
        'vpk', 'pack',
        '--packId', 'StreamStudio',
        '--packVersion', $Version,
        '--packDir', $publishDir,
        '--mainExe', 'StreamStudio.exe',
        '--packTitle', 'Stream Studio',
        '--packAuthors', 'Stream Studio',
        '--runtime', $Runtime,
        '--framework', 'webview2',
        '--outputDir', $OutputDir
    )
    $icon = Join-Path $desktop 'src\StreamStudio.App\Assets\StreamStudio.ico'
    if (Test-Path $icon) { $packArgs += @('--icon', $icon) }
    if ($SignParams) { $packArgs += @('--signParams', $SignParams) }
    if ($AzureSigningFile) {
        if (-not (Test-Path $AzureSigningFile)) { throw "Signing file '$AzureSigningFile' doesn't exist." }
        $packArgs += @('--azureTrustedSignFile', (Resolve-Path $AzureSigningFile).Path)
    }
    Invoke-Checked 'Packing with Velopack' { dotnet @packArgs }
}
finally {
    Pop-Location
}

Write-Host ''
Write-Host "Stream Studio $Version is ready in $OutputDir" -ForegroundColor Green
Get-ChildItem $OutputDir -File | Sort-Object Name | ForEach-Object {
    [pscustomobject]@{
        File    = $_.Name
        SizeMB  = [math]::Round($_.Length / 1MB, 1)
        SHA256  = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
} | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
