# Obsidian 연동 가이드

Codex 작업 내용을 Obsidian 노트에 누적 기록하는 스크립트입니다.

## 1) 설정

1. `Tools/Obsidian/obsidian-log.config.example.ps1` 파일을 복사해서 `Tools/Obsidian/obsidian-log.config.ps1` 로 만듭니다.
2. `VaultPath`, `NotePath` 값을 본인 환경에 맞게 수정합니다.

예시:

```powershell
$script:VaultPath = "C:/Users/<USER>/Documents/MyVault"
$script:NotePath = "00_Inbox/Codex-Worklog.md"
```

## 2) 수동 기록

```powershell
powershell -ExecutionPolicy Bypass -File .\log-work.ps1 -Summary "플레이어 이동 버그 수정"
```

옵시디언에서 즉시 열려면:

```powershell
powershell -ExecutionPolicy Bypass -File .\log-work.ps1 -Summary "네트워크 동기화 수정" -Open
```

## 3) 작업 종료 자동 기록 (추천)

작업 시작할 때 아래 명령으로 세션을 시작합니다.

```powershell
powershell -ExecutionPolicy Bypass -File .\start-work.ps1
```

동작 방식:
- 새 PowerShell 세션이 열립니다.
- 그 세션에서 작업합니다.
- 작업이 끝나면 `exit` 입력으로 세션 종료합니다.
- 종료하면 별도 입력 없이 기본 요약으로 자동 기록됩니다.

옵시디언까지 바로 열려면:

```powershell
powershell -ExecutionPolicy Bypass -File .\start-work.ps1 -Open
```

## 4) 자동 로그에 기록되는 항목

- 타임스탬프
- 작업 요약
- 프로젝트 경로
- Git 브랜치(가능한 경우)
- Git 변경 파일 목록(가능한 경우)
- 세션 시작/종료 시각
- 세션 소요시간

## 5) 핵심 스크립트

- `Tools/Obsidian/Write-ObsidianWorkLog.ps1`: 로그 실제 기록
- `Tools/Obsidian/Start-WorkSession.ps1`: 종료 자동 기록 세션
- `log-work.ps1`: 수동 기록용 래퍼
- `start-work.ps1`: 자동 세션용 래퍼

