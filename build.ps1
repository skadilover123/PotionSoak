param(
    [string]$GameDir = 'D:\SteamLibrary\steamapps\common\Slay the Spire 2',
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$projectRoot = $PSScriptRoot
$gameRoot = (Resolve-Path -LiteralPath $GameDir).Path
if (-not (Test-Path -LiteralPath (Join-Path $gameRoot 'data_sts2_windows_x86_64\sts2.dll'))) {
    throw 'GameDir must point to the Slay the Spire 2 installation.'
}
& dotnet build (Join-Path $projectRoot 'PotionSoak\PotionSoak.csproj') -c Release "-p:GameDir=$gameRoot"
if ($LASTEXITCODE -ne 0) { throw 'Mod build failed.' }
& dotnet run --project (Join-Path $projectRoot 'PotionSoak.Tests\PotionSoak.Tests.csproj') -c Release "-p:GameDir=$gameRoot" -- $gameRoot
if ($LASTEXITCODE -ne 0) { throw 'Mod checks failed.' }
$packageDir = Join-Path $projectRoot 'dist\PotionSoak'
New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'PotionSoak\bin\Release\net9.0\PotionSoak.dll') -Destination $packageDir -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'PotionSoak\PotionSoak.json') -Destination $packageDir -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $packageDir -Force
$modVersion = (Get-Content -LiteralPath (Join-Path $projectRoot 'PotionSoak\PotionSoak.json') -Raw | ConvertFrom-Json).version
$archive = Join-Path $projectRoot "dist\PotionSoak-$modVersion.zip"
Compress-Archive -LiteralPath $packageDir -DestinationPath $archive -Force
Write-Host "Package: $archive"

# Keep the official sts2-mod-uploader workspace in sync with the tested package.
# Only content/ is generated here; mod_id.txt, uploaded_content.txt and previews
# belong to the Workshop workspace and are never touched by a normal build.
$workshopDir = Join-Path $projectRoot 'workshop\PotionSoak'
$workshopContent = Join-Path $workshopDir 'content'
foreach ($required in @('workshop.json', 'description.txt')) {
    if (-not (Test-Path -LiteralPath (Join-Path $workshopDir $required) -PathType Leaf)) {
        throw "Workshop workspace is missing $required."
    }
}
$workshopMeta = Get-Content -LiteralPath (Join-Path $workshopDir 'workshop.json') -Raw -Encoding utf8 | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace([string]$workshopMeta.title)) { throw 'workshop.json requires a title.' }
if ([string]$workshopMeta.visibility -notin @('private', 'public', 'unlisted', 'friends_only')) {
    throw 'workshop.json visibility must be private, public, unlisted, or friends_only.'
}
$coverPath = Join-Path $workshopDir 'image.png'
if (Test-Path -LiteralPath $coverPath -PathType Leaf) {
    if ((Get-Item -LiteralPath $coverPath).Length -ge 1MB) { throw 'Workshop image.png must be smaller than 1 MB.' }
} else {
    Write-Warning 'Workshop image.png is not present yet. Add your game screenshot named image.png before uploading.'
}
if (Test-Path -LiteralPath $workshopContent) {
    Remove-Item -LiteralPath $workshopContent -Recurse -Force
}
New-Item -ItemType Directory -Path $workshopContent -Force | Out-Null
foreach ($file in @('PotionSoak.dll', 'PotionSoak.json', 'README.md')) {
    Copy-Item -LiteralPath (Join-Path $packageDir $file) -Destination $workshopContent -Force
    $packagedHash = (Get-FileHash -LiteralPath (Join-Path $packageDir $file) -Algorithm SHA256).Hash
    $stagedHash = (Get-FileHash -LiteralPath (Join-Path $workshopContent $file) -Algorithm SHA256).Hash
    if ($packagedHash -ne $stagedHash) { throw "Workshop content mismatch: $file" }
}
Write-Host "Workshop workspace: $workshopDir (visibility: $($workshopMeta.visibility))"

if ($Install) {
    $target = Join-Path $gameRoot 'mods\PotionSoak'
    New-Item -ItemType Directory -Path $target -Force | Out-Null
    foreach ($file in @('PotionSoak.dll', 'PotionSoak.json', 'README.md')) {
        Copy-Item -LiteralPath (Join-Path $packageDir $file) -Destination $target -Force
    }
    Write-Host "Installed: $target"
}
