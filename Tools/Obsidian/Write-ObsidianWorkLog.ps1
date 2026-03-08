param(
    [Parameter(Mandatory = $true)]
    [string]$Summary,

    [string]$Title = "Codex Work Log",

    [string]$VaultPath,

    [string]$NotePath,

    [string]$ProjectPath = (Get-Location).Path,

    [datetime]$SessionStart,

    [datetime]$SessionEnd,

    [switch]$OpenInObsidian
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$configPath = Join-Path $scriptDir "obsidian-log.config.ps1"

if (Test-Path $configPath) {
    . $configPath
}

if (-not $VaultPath -and (Get-Variable -Name VaultPath -Scope Script -ErrorAction SilentlyContinue)) {
    $VaultPath = $script:VaultPath
}

if (-not $NotePath -and (Get-Variable -Name NotePath -Scope Script -ErrorAction SilentlyContinue)) {
    $NotePath = $script:NotePath
}

if (-not $VaultPath) {
    throw "VaultPath가 없습니다. -VaultPath 파라미터를 주거나 Tools/Obsidian/obsidian-log.config.ps1에 설정하세요."
}

if (-not $NotePath) {
    $NotePath = "00_Inbox/Codex-Worklog.md"
}

$noteAbsolutePath = Join-Path $VaultPath $NotePath
$noteDir = Split-Path -Parent $noteAbsolutePath

if (-not (Test-Path $noteDir)) {
    New-Item -ItemType Directory -Path $noteDir -Force | Out-Null
}

$now = Get-Date
$timestamp = $now.ToString("yyyy-MM-dd HH:mm:ss")
$today = $now.ToString("yyyy-MM-dd")
$durationText = $null

if ($SessionStart -and -not $SessionEnd) {
    $SessionEnd = $now
}

if ($SessionStart -and $SessionEnd) {
    $duration = New-TimeSpan -Start $SessionStart -End $SessionEnd
    if ($duration.TotalSeconds -lt 0) {
        $duration = $duration.Negate()
    }
    $durationText = "{0:00}:{1:00}:{2:00}" -f [math]::Floor($duration.TotalHours), $duration.Minutes, $duration.Seconds
}

$branch = "(unknown)"
$changedFiles = @()

try {
    $branchResult = git -C $ProjectPath branch --show-current 2>$null
    if ($LASTEXITCODE -eq 0 -and $branchResult) {
        $branch = $branchResult.Trim()
    }

    $changedFilesResult = git -C $ProjectPath status --short 2>$null
    if ($LASTEXITCODE -eq 0 -and $changedFilesResult) {
        $changedFiles = $changedFilesResult
    }
} catch {
    # git이 없거나 repo가 아니면 git 정보는 생략
}

$lines = @()
$lines += ""
$lines += "## $timestamp"
$lines += "- title: $Title"
$lines += "- project: $ProjectPath"
$lines += "- branch: $branch"
$lines += "- summary: $Summary"

if ($SessionStart) {
    $lines += "- session-start: $($SessionStart.ToString('yyyy-MM-dd HH:mm:ss'))"
}

if ($SessionEnd) {
    $lines += "- session-end: $($SessionEnd.ToString('yyyy-MM-dd HH:mm:ss'))"
}

if ($durationText) {
    $lines += "- duration: $durationText"
}

if ($changedFiles.Count -gt 0) {
    $lines += "- changed files:"
    foreach ($line in $changedFiles) {
        $lines += "  - $line"
    }
}

$lines += "- tags: #codex #worklog #$($today.Replace('-', ''))"

if (-not (Test-Path $noteAbsolutePath)) {
    $header = @(
        "# Codex Worklog",
        "",
        "Codex가 수행한 작업을 누적 기록합니다.",
        ""
    )
    Set-Content -Path $noteAbsolutePath -Value $header -Encoding UTF8
}

Add-Content -Path $noteAbsolutePath -Value $lines -Encoding UTF8

Write-Output "로그 기록 완료: $noteAbsolutePath"

if ($OpenInObsidian) {
    $vaultName = Split-Path -Leaf $VaultPath
    $uriFile = $NotePath.Replace('\\', '/')
    $encodedVault = [uri]::EscapeDataString($vaultName)
    $encodedFile = [uri]::EscapeDataString($uriFile)
    $uri = "obsidian://open?vault=$encodedVault&file=$encodedFile"
    Start-Process $uri | Out-Null
}
