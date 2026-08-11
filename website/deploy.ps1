[CmdletBinding()]
param([switch]$ValidateOnly)

$ErrorActionPreference = "Stop"
$site = Join-Path $PSScriptRoot "public-site"
$required = @(
    "index.html", "download\index.html", "eula\index.html", "go\shake\index.html",
    "privacy\index.html", "refund\index.html", "support\index.html",
    "thanks\index.html", "404.html", "site.css",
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

$allFiles = Get-ChildItem -LiteralPath $site -Recurse -File
if ($allFiles | Where-Object { $_.Extension -ieq ".exe" -or $_.Name -ieq "version.json" }) {
    throw "Release-gated installer or version.json found in public-site. Remove it before deployment."
}

$homePage = Get-Content -LiteralPath (Join-Path $site "index.html") -Raw
$download = Get-Content -LiteralPath (Join-Path $site "download\index.html") -Raw
foreach ($value in @('$2', '$9.99', '$15', '$10', '$8', 'support@rattlepop.click', '/eula', '/privacy', '/refund', '/support')) {
    if (-not $homePage.Contains($value) -and -not (Get-Content -LiteralPath (Join-Path $site "support\index.html") -Raw).Contains($value)) {
        throw "Required public content is missing: $value"
    }
}
if (-not $download.Contains("almost ready") -or $download -match '(?i)href="[^"]+\.exe') {
    throw "The download page is not safely release-gated."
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
