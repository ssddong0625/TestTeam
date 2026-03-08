param(
    [Parameter(Mandatory = $true)]
    [string]$Summary,
    [switch]$Open
)

$scriptPath = Join-Path $PSScriptRoot "Tools/Obsidian/Write-ObsidianWorkLog.ps1"

if ($Open) {
    & $scriptPath -Summary $Summary -OpenInObsidian
} else {
    & $scriptPath -Summary $Summary
}
