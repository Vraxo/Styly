param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$OutputDirectory
)

$ErrorActionPreference = "Stop"

# Styly ships framework-dependent only: it is a developer tool, so the target
# machine always has the .NET SDK/runtime installed (Styly locates MSBuild
# through it anyway), and skipping the self-contained runtime keeps the ZIP
# small and the publish fast.
dotnet publish "Styly/Styly.csproj" -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=embedded "-p:Version=$Version" `
    -o $OutputDirectory
if ($LASTEXITCODE -ne 0) {
    throw "framework-dependent publish failed for Styly/Styly.csproj"
}

$exePath = Join-Path $OutputDirectory "Styly.exe"
if (-not (Test-Path $exePath)) {
    throw "publish did not produce Styly.exe"
}

Get-ChildItem $OutputDirectory | Select-Object Name, Length | Format-Table
