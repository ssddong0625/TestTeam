param(
    [string]$DefaultSummary = "작업 종료 자동기록",
    [switch]$Open
)

$scriptPath = Join-Path $PSScriptRoot "Tools/Obsidian/Start-WorkSession.ps1"

if ($Open) {
    & $scriptPath -DefaultSummary $DefaultSummary -OpenInObsidian
} else {
    & $scriptPath -DefaultSummary $DefaultSummary
}
