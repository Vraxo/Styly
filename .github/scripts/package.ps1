param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$PublishDirectory,

    [Parameter(Mandatory = $true)]
    [string]$ArtifactDirectory
)

$ErrorActionPreference = "Stop"
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.\-]+)?$') {
    throw "Not a semver version: $Version"
}

$name = "styly-$Version-win-x64"
New-Item -ItemType Directory -Force -Path $ArtifactDirectory | Out-Null

if (-not (Test-Path $PublishDirectory)) {
    throw "Publish output not found: $PublishDirectory"
}

$zipPath = Join-Path $ArtifactDirectory "$name.zip"
Compress-Archive -Path (Join-Path $PublishDirectory "*") -DestinationPath $zipPath -Force
$hash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "${zipPath}.sha256" -Value $hash -NoNewline

Get-ChildItem $ArtifactDirectory -Filter "$name.zip" | Select-Object Name, Length | Format-Table

if ($env:GITHUB_OUTPUT) {
    "name=$name" >> $env:GITHUB_OUTPUT
}
