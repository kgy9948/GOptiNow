# GameSup

(옛 이름: GOptiNow · Formerly GOptiNow)

**게임 최적화 설정 · 메모리 관리 · 프로세스 우선순위** + CLI.
**Game optimization settings, memory management and process priority for Windows** + a CLI.

**[🌐 웹사이트 · Website](https://kgy9948.github.io/GameSup/)** · [다운로드 · Download](../../releases/latest)

## 기능
- 게임 최적화 34개 항목을 세 영역으로: **일반**(내 계정: 게임 모드 · Game DVR · 창 모드 게임 최적화 · 마우스 가속 · 고정 키 · Game Bar · 애니메이션 · 투명 효과 · 알림 배너 · 백그라운드 앱 · 전체 화면 최적화), **시스템**(관리자: HAGS · 고성능/최고 성능 전원 · USB 선택적 절전 · SystemResponsiveness · MMCSS Games · HPET(useplatformclock) · 업데이트 P2P · DiagTrack · Search · SysMain · 코어 파킹 · 최소 프로세서 상태 · 네트워크 조절 · Nagle · Win32PrioritySeparation · Power Throttling · 동적 틱 · MPO), **보안 · UAC**(UAC 단계 · UAC 화면 어둡게 · 메모리 무결성 · VBS)
- 항목마다 지금 값 · 권장 값 · 위험도(낮음 · 보통 · 높음) · 다시 시작 필요 여부, Windows 설정 바로 열기
- **효과 논란** 항목은 표시만 하고 기본은 꺼 둠 (바꾸려면 경고 확인), '권장 모두 적용' 에는 효과가 확인되고 위험이 낮은 항목만
- 바꾸기 전 원래 값을 백업 → 항목별 · 영역별 · **전부 되돌리기** (레지스트리 값 · 전원 관리 옵션 · 전원 설정 · 부팅 설정 · 서비스 시작 유형 모두 정확히 복원)
- 프로세스: CPU 우선순위 · 쓸 코어(선호도) · 메모리, 창이 있는 앱만 보기
- 게임 프로필: 게임이 실행되면 우선순위 · 코어 · 게임 중 고성능 전원(끝나면 원래대로) · 대기 메모리 비우기 자동 적용, IFEO 로 Windows 에 우선순위 저장(GameSup 이 꺼져 있어도)
- 게임 중 뒤에 있는 앱 우선순위 낮추기(끝나면 원래대로) · 게임별 Windows 그래픽 설정(고성능 GPU · 전체 화면 최적화 끄기) · 프로필 고치기
- 게임 기록(언제 · 얼마나 · 최대 메모리), 설정 내보내기 · 가져오기(프로필 · 규칙 · 프리셋 · 경고)
- **실험실**(기본 꺼짐): 🧪 게임 중 타이머 0.5ms · 🧪 게임 중 고른 앱 일시 정지 · 🧪 전체 화면 게임 자동 감지 · 🧪 게임 중 대기 메모리 자동 관리 · 🧪 게임을 효율 모드(EcoQoS)에서 빼기
- **실험실 시스템 튜닝**(⚠, 켤 때 경고 · 원래 값 백업 · 끄면 정확히 복원 · '실험실 › 모두 되돌리기'): 🧪 게임 중 CPU 에너지 성능 최고(EPP) · 🧪 타이머 해상도 요청을 시스템 전체에(GlobalTimerResolutionRequests) · 🧪 GPU 응답 대기 8초(TdrDelay)
- **처음 설정**: 처음 켤 때 모양(테마 · 언어) → 시작(Windows 로그인 때 알림 영역에서 시작 · 알림 영역 · 업데이트) → 게임 · 메모리(첫 게임 프로필 · 자동 정리 프리셋 · 메모리 경고 · 권장 최적화) → 실험실 → 끝(요약). 모든 단계 건너뛰기, 설정 › '처음 설정 다시'
- Windows 로그인 때 알림 영역에서 시작 (작업 스케줄러, 관리자 권한 요청 창 없이 · 기본 꺼짐)
- 메모리(MemUp 기능): 사용량 구성 · 그래프, 정리 3단계, 자동 정리 프리셋(끔 · 최적 · 효율 · 극한), 제한 규칙(작업 집합 · 하드 상한 · 메모리 우선순위), 메모리 경고
- 심플 다크 / 심플 라이트(시스템 따름), 한국어 / English, 자체 자동 업데이트
- 설정 › 정보: 버그 리포트 · 이메일 · X(@daenamu_Labs) · 후원

## CLI
```
gamesup status
gamesup list [--cat user|system|security] [--json]
gamesup apply <id…> | --recommended
gamesup revert <id…> | --all
gamesup mem | clean [--light|--standby|--all] | top [--n 20]
gamesup priority <이름|PID> <high|abovenormal|normal|belownormal|idle>
gamesup affinity <이름|PID> <all|no0|0-7,10|0xFF>
gamesup profile list | add <exe> [--priority high] [--affinity no0] [--no-power] [--no-clean] [--ifeo] [--calm] [--gpu] [--fso-off] [--path <경로>] | remove <exe>
gamesup limit list | add <exe> <MB> [--hard|--low] | remove <exe>
gamesup alert status|on|off|90|check
gamesup sessions [--n 20] [--clear]
gamesup export <파일> | import <파일>
gamesup lab list | on <id> | off <id> | revert   (timer · suspend · autogame · islc · ecoqos · epp · globaltimer · tdr)
gamesup selftest [--all]      바꾸고 되돌려 원래 값이 돌아오는지 이 PC 에서 시험
공통: --json  -q  -y
```

## 앱 성격
| 항목 | GameSup |
|---|---|
| 관리자 권한 | O (필수) |
| 자동 실행 | O (선택, 기본 꺼짐 — 작업 스케줄러 · 알림 영역) |
| NowDock 실행 버튼 | O |
| NowDock 관리 · 업데이트 | O · O |
| 앱 자체 자동 업데이트 | O |
| 추가 테마 · 클로드 에디션 | O · O |
| CLI | O |

## 빌드
.NET SDK 6 이상: `dotnet build -c Release` → `bin\Release\GameSup.exe` (.NET Framework 4.8, 런타임 설치 불필요).
공용 코드 `src\Kit` 는 NowKit(NAMU.LABS 공용 UI · 업데이트 · CLI)에서 옵니다.

## English
GameSup puts the Windows settings that matter for games in one place — General (your account), System (admin) and Security · UAC — with the current value, the recommended value, a risk level and a restart flag for each. Disputed tweaks are shown but stay off unless you choose them; "Apply all recommended" only uses proven, low-risk items. Every original value is backed up and can be reverted per item, per area or all at once. It also sets CPU priority and cores per process, applies game profiles automatically (priority, cores, high-performance power while playing, standby cleanup, optional IFEO), lowers background apps while you play, sets per-game Windows graphics options (high-performance GPU, full-screen optimizations), keeps a game history, exports and imports your settings, starts in the notification area at Windows sign-in if you want (Task Scheduler, off by default), walks you through an initial setup on first start (appearance, startup, games and memory, Labs — every step skippable, re-open it from Settings), has a Labs page of opt-in experiments (including system tuning with a warning, exact backup and 'Revert all'), and includes MemUp's memory tools: composition, cleanup, auto-cleanup presets, limit rules and alerts. Windows 10/11.

Themes: Auto, Simple light/dark, Light Plus / Dark Plus with palettes you can make and share, and Claude Edition light/dark with its own layout.

MIT License · NAMU.LABS
