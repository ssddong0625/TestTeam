param(
    [string]$ProjectPath = (Get-Location).Path,
    [string]$DefaultSummary = "작업 종료 자동기록",
    [switch]$OpenInObsidian
)

$ErrorActionPreference = "Stop"

$sessionStart = Get-Date
Write-Host "작업 세션 시작: $($sessionStart.ToString('yyyy-MM-dd HH:mm:ss'))"
Write-Host "이 세션을 종료하려면 새로 열린 PowerShell에서 exit 입력"

$hostExe = (Get-Process -Id $PID).Path
$escapedProjectPath = $ProjectPath.Replace("'", "''")

& $hostExe -NoLogo -NoExit -Command "Set-Location -LiteralPath '$escapedProjectPath'"

$sessionEnd = Get-Date
$summary = $DefaultSummary

$logScript = Join-Path $PSScriptRoot "Write-ObsidianWorkLog.ps1"

$args = @{
    Summary = $summary
    ProjectPath = $ProjectPath
    SessionStart = $sessionStart
    SessionEnd = $sessionEnd
}

if ($OpenInObsidian) {
    $args.OpenInObsidian = $true
}

& $logScript @args
