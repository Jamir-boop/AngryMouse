[CmdletBinding()]
param([switch]$ValidateOnly)

$ErrorActionPreference = "Stop"
$site = Join-Path $PSScriptRoot "public-site"

$required = @(
    "index.html", "download\index.html", "go\shake\index.html",
    "privacy\index.html", "support\index.html",
    "404.html", "site.css",
    "meta-consent.js", "hero-demo.js", "angrymouse-mark.png", "og.png", "media\angrymouse-find-demo.mp4", "media\angrymouse-find-demo-poster.webp",
    "media\angrymouse-laser-settings.webp",
    "cursor-standard.png", "cursor-black.png", "cursor-adwaita.png",
    "cursor-yellow.png", "fonts\BarlowCondensed-ExtraBold.woff2",
    "fonts\OFL-BarlowCondensed.txt", "_headers"
)

foreach ($file in $required) {
    if (-not (Test-Path -LiteralPath (Join-Path $site $file) -PathType Leaf)) {
        throw "Required site file is missing: $file"
    }
}

$installerUrl = "https://github.com/Jamir-boop/AngryMouse/releases/latest/download/AngryMouse-setup.exe"
$homePage = Get-Content -LiteralPath (Join-Path $site "index.html") -Raw
$download = Get-Content -LiteralPath (Join-Path $site "download\index.html") -Raw
if (-not $homePage.Contains($installerUrl) -or -not $download.Contains($installerUrl)) {
    throw "The home or download page does not link to the GitHub release installer."
}
if (-not $download.Contains("https://github.com/Jamir-boop/AngryMouse/releases/latest/download/version.json")) {
    throw "The download page does not link to the release checksum."
}
if ($homePage -notmatch 'data-meta-pixel-id=""') {
    throw "Meta Pixel must remain disabled until a production ID exists."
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
    & npm exec wrangler -- pages deploy public-site --project-name angrymouse --branch production
    if ($LASTEXITCODE -ne 0) { throw "Cloudflare Pages deployment failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}
