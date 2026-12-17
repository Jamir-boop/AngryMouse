[CmdletBinding()]
param(
    [string]$Inkscape = "inkscape"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$source = Join-Path $root "art\cursors"
$roles = @(
    "arrow", "ibeam", "wait", "appstarting", "crosshair", "uparrow", "sizens",
    "sizewe", "sizenwse", "sizenesw", "sizeall", "no", "hand", "help"
)
$palettes = @(
    @{ Name = "Standard"; Standard = "inline"; Black = "none" },
    @{ Name = "Standard Black"; Standard = "none"; Black = "inline" }
)

$inkscapeCommand = Get-Command $Inkscape -ErrorAction Stop
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ("AngryMouse-cursors-" + [Guid]::NewGuid())
[IO.Directory]::CreateDirectory($tempRoot) | Out-Null

try {
    foreach ($palette in $palettes) {
        $output = Join-Path $root ("AngryMouse\Resources\CursorCollections\" + $palette.Name)
        [IO.Directory]::CreateDirectory($output) | Out-Null

        foreach ($role in $roles) {
            $sourceFile = Join-Path $source ($role + ".svg")
            if (-not [IO.File]::Exists($sourceFile)) {
                throw "Missing cursor source: $sourceFile"
            }

            $svg = [IO.File]::ReadAllText($sourceFile)
            $svg = $svg.Replace('id="standard" display="inline"', ('id="standard" display="' + $palette.Standard + '"'))
            $svg = $svg.Replace('id="standard-black" display="none"', ('id="standard-black" display="' + $palette.Black + '"'))
            $tempFile = Join-Path $tempRoot ($palette.Name.Replace(" ", "-") + "-" + $role + ".svg")
            [IO.File]::WriteAllText($tempFile, $svg, [Text.UTF8Encoding]::new($false))

            $png = Join-Path $output ($role + ".png")
            & $inkscapeCommand $tempFile --export-filename=$png --export-width=254 --export-height=254 --export-background-opacity=0
            if ($LASTEXITCODE -ne 0 -or -not [IO.File]::Exists($png)) {
                throw "Inkscape failed to render $role for $($palette.Name)."
            }

            $image = [Drawing.Image]::FromFile($png)
            try {
                if ($image.Width -ne 254 -or $image.Height -ne 254) {
                    throw "Unexpected PNG size for $role in $($palette.Name): $($image.Width)x$($image.Height)."
                }
            }
            finally {
                $image.Dispose()
            }
        }
    }
}
finally {
    Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
}
