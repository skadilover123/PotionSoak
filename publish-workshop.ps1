[CmdletBinding()]
param(
    [ValidateSet('Check', 'Upload', 'Status')]
    [string]$Action = 'Check',
    [string]$UploaderPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$projectRoot = $PSScriptRoot
$workshopDir = Join-Path $projectRoot 'workshop\PotionSoak'

if ($Action -in @('Check', 'Upload')) {
    & (Join-Path $projectRoot 'build.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Build or managed checks failed.' }
}
if ($Action -eq 'Check') {
    Write-Host "Workshop workspace is ready: $workshopDir"
    if (-not (Test-Path -LiteralPath (Join-Path $workshopDir 'image.png') -PathType Leaf)) {
        Write-Host 'Cover pending: save your game screenshot as workshop\PotionSoak\image.png before uploading.'
    }
    Write-Host 'No files were uploaded. Use -Action Upload when you are ready to submit.'
    return
}

if ([string]::IsNullOrWhiteSpace($UploaderPath)) {
    $candidates = @(
        (Join-Path $projectRoot '.reference\mod-uploader\v0.4.0\ModUploader.exe'),
        (Join-Path $projectRoot 'tools\ModUploader\ModUploader.exe')
    )
    $UploaderPath = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
}
if ([string]::IsNullOrWhiteSpace($UploaderPath) -or -not (Test-Path -LiteralPath $UploaderPath -PathType Leaf)) {
    throw 'Official ModUploader.exe was not found. Download the win-x64 release from https://github.com/megacrit/sts2-mod-uploader/releases and pass -UploaderPath.'
}
$uploader = (Resolve-Path -LiteralPath $UploaderPath).Path
Write-Host "Official uploader: $uploader"

if ($Action -eq 'Status') {
    & $uploader status -w $workshopDir
    exit $LASTEXITCODE
}

if (-not (Test-Path -LiteralPath (Join-Path $workshopDir 'image.png') -PathType Leaf)) {
    throw 'The official uploader requires workshop\PotionSoak\image.png. Save your game screenshot there before uploading.'
}
Write-Host 'Submitting the staged workspace to Steam Workshop...'
& $uploader upload -w $workshopDir
exit $LASTEXITCODE
