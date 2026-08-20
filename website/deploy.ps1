[CmdletBinding()]
param([switch]$ValidateOnly)

$ErrorActionPreference = "Stop"
$site = Join-Path $PSScriptRoot "public-site"

function Get-Sha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    try {
        $sha256 = [Security.Cryptography.SHA256]::Create()
        try { return ([BitConverter]::ToString($sha256.ComputeHash($stream)) -replace '-', '').ToLowerInvariant() }
        finally { $sha256.Dispose() }
    }
    finally { $stream.Dispose() }
}
$required = @(
    "index.html", "download\index.html", "eula\index.html", "go\shake\index.html",
    "privacy\index.html", "refund\index.html", "support\index.html",
    "thanks\index.html", "404.html", "site.css", "version.json",
    "meta-consent.js", "rattlepop.png", "og.png", "media\rattlepop-find-demo.mp4", "media\rattlepop-find-demo-poster.webp",
    "media\rattlepop-laser-settings.webp",
    "cursor-standard.png", "cursor-black.png", "cursor-adwaita.png",
    "cursor-yellow.png", "fonts\BarlowCondensed-SemiBold.ttf", "fonts\BarlowCondensed-ExtraBold.ttf",
    "fonts\OFL-BarlowCondensed.txt", "_headers"
)

foreach ($file in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $site $file) -PathType Leaf)) {
        throw "Required site file is missing: $file"
    }
}

$manifest = Get-Content -LiteralPath (Join-Path $site "version.json") -Raw | ConvertFrom-Json
$releaseVersion = $null
if (-not [Version]::TryParse([string]$manifest.version, [ref]$releaseVersion)) {
    throw "version.json contains an invalid version."
}
$versionedInstaller = "download\rattlepop-setup-$releaseVersion.exe"
foreach ($file in @("download\rattlepop-setup.exe", $versionedInstaller, "$versionedInstaller.sha256")) {
    if (-not (Test-Path -LiteralPath (Join-Path $site $file) -PathType Leaf)) {
        throw "Required release file is missing: $file"
    }
}
$manifestHash = [string]$manifest.sha256
if ($manifestHash -notmatch '^[0-9a-f]{64}$') {
    throw "version.json contains an invalid SHA-256 checksum."
}
$stableHash = Get-Sha256 (Join-Path $site "download\rattlepop-setup.exe")
$versionedHash = Get-Sha256 (Join-Path $site $versionedInstaller)
if ($stableHash -ne $manifestHash -or $versionedHash -ne $manifestHash) {
    throw "Published installer checksums do not match version.json."
}

$homePage = Get-Content -LiteralPath (Join-Path $site "index.html") -Raw
$download = Get-Content -LiteralPath (Join-Path $site "download\index.html") -Raw
foreach ($value in @('$2', '$9.99', '$15', '$10', '$8', 'support@rattlepop.click', '/eula', '/privacy', '/refund', '/support')) {
    if (-not $homePage.Contains($value) -and -not (Get-Content -LiteralPath (Join-Path $site "support\index.html") -Raw).Contains($value)) {
        throw "Required public content is missing: $value"
    }
}
if ($download.Contains("almost ready") -or -not $download.Contains("/download/rattlepop-setup.exe") -or -not $download.Contains("rattlepop $releaseVersion")) {
    throw "The download page does not match the published release."
}
$checkoutUrl = "https://shop.rattlepop.click/checkout/buy/6cd71ba4-7dbe-4305-bc9e-3b5633788184"
if (-not $homePage.Contains($checkoutUrl) -or -not $homePage.Contains("LAUNCH10")) {
    throw "The live checkout or launch offer is missing from the home page."
}
if ($homePage -notmatch 'data-meta-pixel-id=""') {
    throw "Meta Pixel must remain disabled until a production ID exists."
}

$eula = Get-Content -LiteralPath (Join-Path $site "eula\index.html") -Raw
$privacy = Get-Content -LiteralPath (Join-Path $site "privacy\index.html") -Raw
$refund = Get-Content -LiteralPath (Join-Path $site "refund\index.html") -Raw
if ($privacy -notmatch 'random persistent installation identifier' -or $privacy -match '(?i)hashed installation identifier') {
    throw "Privacy wording does not match the app's installation identifier."
}
if ($eula -notmatch 'future rattlepop versions that Licensor actually releases') {
    throw "The EULA is missing the limited lifetime-updates definition."
}
if ($refund -notmatch '14 calendar days' -or $refund -notmatch 'subscription renewal charge') {
    throw "The refund page is missing the approved refund scope."
}

Get-ChildItem -LiteralPath $site -Recurse -Filter *.html | ForEach-Object {
    $html = Get-Content -LiteralPath $_.FullName -Raw
    if ($html -match '\{[a-z_]+\}') {
        throw "Unresolved public placeholder in $($_.FullName)"
    }
    foreach ($match in [regex]::Matches($html, '(?:href|src)="(/[^"#?]*)')) {
        $urlPath = $match.Groups[1].Value
        $candidate = if ($urlPath -eq "/") { Join-Path $site "index.html" } else { Join-Path $site $urlPath.TrimStart('/').Replace('/', '\') }
        if (-not (Test-Path -LiteralPath $candidate) -and -not (Test-Path -LiteralPath (Join-Path $candidate "index.html"))) {
            throw "Broken local link $urlPath in $($_.FullName)"
        }
    }
}

Push-Location $PSScriptRoot
try {
    & npm test
    if ($LASTEXITCODE -ne 0) { throw "Static site tests failed with exit code $LASTEXITCODE." }
    Write-Host "Static site validation passed." -ForegroundColor Green
    if ($ValidateOnly) { return }

    & npm ci
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed with exit code $LASTEXITCODE." }
    Remove-Item -LiteralPath (Join-Path $PSScriptRoot ".wrangler\deploy\config.json") -Force -ErrorAction SilentlyContinue
    & npm exec wrangler -- pages deploy public-site --project-name rattlepop --branch production
    if ($LASTEXITCODE -ne 0) { throw "Cloudflare Pages deployment failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}
