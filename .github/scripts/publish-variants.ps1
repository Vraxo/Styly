param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$OutputDirectory
)

$ErrorActionPreference = "Stop"

function Invoke-StylyPublish {
    param(
        [string]$Project,
        [bool]$SelfContained,
        [string]$OutputPath
    )

    $selfContainedArgument = $SelfContained.ToString().ToLowerInvariant()
    $mode = if ($SelfContained) { "self-contained" } else { "framework-dependent" }

    dotnet publish $Project -c Release -r win-x64 --self-contained $selfContainedArgument `
        -p:PublishSingleFile=true -p:DebugType=embedded "-p:Version=$Version" `
        -o $OutputPath
    if ($LASTEXITCODE -ne 0) {
        throw "$mode publish failed for $Project"
    }
}

$standalone = Join-Path $OutputDirectory "self-contained"
$frameworkDependent = Join-Path $OutputDirectory "framework-dependent"

# Styly is a single CLI project; both variants publish it as a single-file exe.
Invoke-StylyPublish -Project "Styly/Styly.csproj" -SelfContained $true -OutputPath $standalone
Invoke-StylyPublish -Project "Styly/Styly.csproj" -SelfContained $false -OutputPath $frameworkDependent

$variants = @(
    [pscustomobject]@{ Name = "Self-contained"; Path = $standalone },
    [pscustomobject]@{ Name = "Framework-dependent"; Path = $frameworkDependent }
)
foreach ($variant in $variants) {
    $requiredPath = Join-Path $variant.Path "Styly.exe"
    if (-not (Test-Path $requiredPath)) {
        throw "$($variant.Name) publish did not produce Styly.exe"
    }
}

Get-ChildItem $OutputDirectory -Recurse | Select-Object FullName, Length | Format-Table
