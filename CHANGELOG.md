# Changelog

## 1.7.1 (2026-12-25) — 창 크기와 업데이트 고침 · Window size and update fixes
- 게임을 하러 창을 내렸다가 다시 열거나 최대화를 풀 때마다 창이 길어지던 문제를 고쳤습니다
- 앱 안에서 업데이트하면 지금 쓰는 GameSup 이 그 자리에서 바뀝니다. 모든 사용자용으로 폴더를 직접 골라 설치했을 때 사용자 폴더에 하나 더 깔리고 쓰던 것은 옛 버전으로 남던 문제를 고쳤습니다

---
- The window no longer gets taller each time you minimise it for a game and reopen it, or leave the maximised view
- Updating from inside the app now replaces the GameSup you use. If it was installed for all users in a folder of your choice, a second copy went into your user folder and the one in use stayed old

## 1.7.0 (2026-12-25) — 새 이름 GameSup (옛 이름 GOptiNow) · New name: GameSup (formerly GOptiNow)
- **이름이 GameSup 으로 바뀌었습니다** (옛 이름 GOptiNow). 설정과 기록은 그대로 이어집니다. 업데이트하면 바로 가기 이름도 함께 바뀝니다. 명령줄 이름은 `gamesup` 이고, `goptinow` 도 계속 됩니다
- 새 아이콘과 새 시작 애니메이션, 새 포인트 색
- **업데이트한 뒤 다시 켜기** (설정 › 업데이트): 끄면 새 버전으로 바꾸기만 하고 앱을 다시 열지 않습니다

---
- **The app is now called GameSup** (formerly GOptiNow). Your settings and records carry over, and the shortcuts are renamed when you update. The command is now `gamesup`; `goptinow` keeps working
- New icon, new startup animation and a new accent colour
- **Reopen after updating** (Settings › Updates): when off, it only installs the new version and does not open the app again

## 1.6.0 (2026-12-24) — 새 테마 네 가지 · Four new themes
- **라이트 플러스 · 다크 플러스**: 미리 만든 색 묶음을 고르거나 색 · 모서리 · 간격을 바꿔 나만의 팔레트로 저장하고, 코드로 주고받을 수 있습니다 (설정 › 화면)
- **클로드 에디션 라이트 · 다크**: 최적화 항목을 구역마다 선으로 나누고, 권장 적용 · 되돌리기 버튼은 아래에 고정합니다
- 비어 있던 왼쪽 메뉴 아이콘을 채웠습니다
- 키보드로 버튼 · 목록 상자 · 슬라이더를 모두 다룰 수 있습니다
- 기본 테마는 그대로 자동(심플 라이트 · 심플 다크)입니다

---
- **Light Plus and Dark Plus**: pick a ready-made palette, or change colours, corners and spacing, save your own and share it as a code (Settings › Display)
- **Claude Edition light and dark**: tweaks are divided by thin rules, with Apply recommended and Undo fixed at the bottom
- The side menu now has its icons, which were missing
- Buttons, drop-down lists and sliders all work from the keyboard
- The default stays Auto (Simple light / Simple dark)

## 1.5.0 (2026-12-22) — 부팅 애니메이션 · Startup animation
- **앱을 켤 때 짧은 부팅 애니메이션**: 계기판이 켜지고 바늘이 끝까지 갔다가 자리로 돌아옵니다. 이어서 로고 자리에서 원이 열리며 바로 앱 화면이 나옵니다 (약 1.5초)
- **끄기**: 설정 › 화면 의 부팅 애니메이션 항목. 클릭하거나 키를 누르면 그때만 건너뜁니다. Windows 의 애니메이션 효과를 꺼 두었으면 나오지 않습니다

---
- **A short startup animation**: the gauge lights up and its needle sweeps to the end and back, then a circle opens from the logo onto the app (about 1.5 s)
- **Turn it off** with the startup animation switch in Settings › Display. Click or press a key to skip it once. It does not play when animation effects are off in Windows

## 1.4.0 (2026-12-22) — 앱 안에서 업데이트 · In-app updates
- **GOptiNow 업데이트 창**: 새 버전 확인 → 달라진 점 → 받기 → 설치 → 다시 열기까지 브라우저를 열지 않고 앱 안에서 끝납니다. GOptiNow 에 맞는 안내가 나오고, '끝낼 때 설치' 와 '이 버전 건너뛰기' 를 고를 수 있습니다
- 설치 권한 요청을 취소하면 앱을 끄지 않고 지금 버전을 그대로 씁니다

---
- **GOptiNow update window**: check, read what changed, download, install and reopen without leaving the app or opening a browser. It shows guidance written for GOptiNow, plus "Install on exit" and "Skip this version"
- Cancelling the administrator prompt now leaves the app running on the current version

## 1.3.1 (2026-12-22) — 깜빡임 · 끊김 고침 · Flicker fixes
- **페이지를 바꿀 때 깜빡이던 것 고침**: 예전에는 덜 그려진 화면이 최대 0.1초 동안 조각조각 보였습니다. 이제 다 그린 뒤 한 번에 바뀝니다
- **창이 사라졌다 나타나지 않음**: 테마 · 언어 · 모니터 배율이 바뀔 때 새 창을 다 그린 뒤 바꿔 끼웁니다. 알림 영역에 있거나 최소화한 창은 저절로 튀어나오지 않고, 다른 프로그램(게임)을 쓰는 중이면 포커스를 가져오지 않으며, 최대화한 창은 그대로 최대화됩니다
- 게임 전체 화면 전환처럼 배율이 잠깐 바뀔 때 여러 번 다시 그리지 않음 · 같은 페이지를 다시 그려도 보던 자리 유지
- **알림 영역 아이콘이 없어졌다 생기지 않음**: 탐색기가 다시 시작되거나 화면 배율이 바뀌어도 아이콘을 다시 넣고 (관리자 권한으로 켠 경우 포함), 끝낼 때 남는 유령 아이콘을 지웁니다
- 창을 열고 닫을 때마다 알림 영역 아이콘을 껐다 켜던 것을 없앰 — '알림 영역에서 계속' 이 켜져 있으면 늘 보입니다

---
- **No more flicker when switching pages**: half-drawn pages used to show for up to 0.1 s; the new page now appears all at once
- **The window no longer vanishes and comes back** when the theme, language or monitor scale changes. Hidden or minimized windows stay put, focus is not taken from the app or game you are using, and maximized windows stay maximized
- Brief scale changes (a game going full screen) no longer redraw the window several times; refreshing a page keeps your scroll position
- **The notification area icon stays**: it is put back when Explorer restarts or the scale changes (also when running as administrator), and no ghost icon is left after exit
- The icon is no longer toggled each time the window opens or closes; it stays visible while 'keep running in the notification area' is on

## 1.3.0 (2026-12-18) — 처음 설정 · Initial setup
- 새 기능: **처음 설정** — 처음 켤 때 한 번 뜨는 5단계 안내: ① 모양(테마 자동 · 심플 라이트 · 심플 다크, 언어 자동 · 한국어 · English) → ② 시작(Windows 로그인 때 알림 영역에서 시작 · 창을 닫으면 알림 영역에서 계속 · 업데이트 자동 확인 · 자동 설치) → ③ 게임 · 메모리(첫 게임 프로필 · 자동 정리 프리셋 · 메모리 경고 · 권장 최적화 한 번에 적용) → ④ 실험실(켜고 끄는 즉시, ⚠ 시스템 설정은 원래의 경고 창을 거침) → ⑤ 끝(이번에 바꾼 것 요약)
  - 모든 단계 '건너뛰기', '나중에 하기' · Esc 로 바로 닫기. 보이는 값이 지금 설정이라 그대로 넘기면 아무것도 바뀌지 않음 (권장 최적화는 기본 꺼짐, 고르면 목록을 한 번 더 보여 줌)
  - 열리는 순간 '본 것' 으로 저장 (중간에 닫아도 다시 안 뜸). 이전 버전에서 업데이트한 경우에는 뜨지 않음
  - 설정 › 처음 설정 › **'처음 설정 다시'** 로 언제든 다시 열기
  - 키보드: Tab · Space · Enter(다음) · Esc(닫기) · Alt+← / Alt+→
- 새 기능: **Windows 로그인 때 알림 영역에서 시작** (설정 › 알림 영역, 기본 꺼짐) — 작업 스케줄러 'GOptiNow' 작업(가장 높은 권한)이라 로그인마다 권한 요청 창이 뜨지 않고, 창 없이 알림 영역 아이콘만 둠 (`--tray`). 끄면 작업을 지우고, GOptiNow 를 지울 때도 지워짐
- 고침: 알림 영역에서 실행 중일 때 테마 · 언어를 바꾸면 창을 다시 만들면서 옛 창이 알림 영역으로 숨으려 하던 문제, 알림 영역에 숨어 있는 동안 Windows 테마가 바뀌면 창이 저절로 뜨던 문제

---
- New: **Initial setup** — a 5-step guide shown once on first start: ① Appearance (theme auto · simple light · simple dark, language auto · Korean · English) → ② Start (start in the notification area at Windows sign-in, keep running in the notification area when closed, automatic update check and install) → ③ Games · Memory (first game profile, auto-cleanup preset, memory alert, apply the recommended optimizations at once) → ④ Labs (applied as you toggle; ⚠ system tuning still goes through its usual warning) → ⑤ Done (summary of what changed)
  - Every step can be skipped; 'Later' or Esc closes it right away. It shows your current settings, so moving on without changes changes nothing (recommended optimizations are off by default and show the list once more if chosen)
  - Marked as seen as soon as it opens (closing it midway doesn't bring it back). Not shown after updating from an earlier version
  - Re-open it any time from Settings › Initial setup › **'Run initial setup again'**
  - Keyboard: Tab · Space · Enter (next) · Esc (close) · Alt+← / Alt+→
- New: **Start in the notification area at Windows sign-in** (Settings › Notification area, off by default) — a 'GOptiNow' Task Scheduler task (highest privileges), so there is no permission prompt at sign-in and only the notification area icon appears (`--tray`). Turning it off deletes the task, and uninstalling GOptiNow deletes it too
- Fixed: changing the theme or language while running in the notification area made the old window try to hide in the notification area while being rebuilt, and a window hidden in the notification area popped up by itself when the Windows theme changed

## 1.2.1 (2026-12-18) — 업데이트 확인 · Update check
- 업데이트 확인이 사이트의 releases.json 을 먼저 읽어 GitHub 요청 한도(403)에 덜 걸립니다 (3시간 이내 정보는 그대로 쓰고, 아니면 GitHub 에 물어봄).
---
- Update checks read the site's releases.json first, so they hit GitHub's rate limit (403) less often (data under 3 hours old is used as is, otherwise GitHub is asked).

## 1.2.0 — 2026-12-18
- **실험실 2차** (모두 기본 꺼짐, 불안정할 수 있음)
  - 🧪 게임을 효율 모드에서 빼기 (EcoQoS) — 게임 프로세스만 Windows 효율 모드(클럭 낮춤 · 효율 코어)와 '창이 가려지면 타이머 요청 무시' 에서 뺌. 시스템 설정은 바꾸지 않고, 게임이 끝나면 사라짐
  - 🧪 ⚠ 게임 중 CPU 에너지 성능 '최고 성능' (EPP) — 게임이 실행되는 동안만 지금 전원 관리 옵션의 '프로세서 에너지 성능 기본 설정'(PERFEPP · 효율 코어용 PERFEPP1, 전원 연결 시)을 0 으로, 끝나면 원래 값으로 (갑자기 꺼졌으면 다음 실행 때 되돌림)
  - 🧪 ⚠ 타이머 해상도 요청을 시스템 전체에 (Windows 11) — `HKLM\…\Session Manager\kernel › GlobalTimerResolutionRequests = 1`. '게임 중 타이머 해상도 0.5ms' 가 Windows 11 에서도 게임에 효과를 냄 (다시 시작 필요)
  - 🧪 ⚠ GPU 응답 대기 2초 → 8초 — `HKLM\…\GraphicsDrivers › TdrDelay = 8`. 무거운 셰이더 컴파일 중 드라이버 재시작으로 게임이 튕기는 일을 줄임 (다시 시작 필요)
- ⚠ 시스템 튜닝은 켤 때 **경고 창**(바꾸는 키 · 값, 생길 수 있는 문제, 되돌리는 법 → '이해했고 켭니다'), 바꾸기 전 **원래 값 백업**(없던 값 · DWORD · 문자열 · QWORD 형식까지), 끄면 **정확히 복원**. 관리자 권한이 필요하고, 보안 설정은 건드리지 않음
- **실험실 › 모두 되돌리기** 버튼 (실험실 페이지 · 설정) · `goptinow lab revert`. 설치 프로그램의 '전부 삭제' 도 되돌릴 것이 있으면 먼저 실행
- `selftest --labs`: 시험용 레지스트리 키(HKCU\Software\NowTest)와 시험용 프로세스로만 새 실험 기능을 시험 (이 PC 의 시스템 값은 바꾸지 않음)

---
- **Labs, round 2** (all off by default, may be unstable)
  - 🧪 Keep games out of efficiency mode (EcoQoS) — only game processes are kept out of Windows efficiency mode (lower clocks, efficiency cores) and out of 'ignore timer requests when hidden'. No system settings change; it is gone when the game ends
  - 🧪 ⚠ CPU energy performance 'maximum performance' while gaming (EPP) — only while a game runs, the current power plan's 'processor energy performance preference' (PERFEPP, PERFEPP1 for efficiency cores, plugged in) is set to 0 and restored afterwards (restored on the next start if GOptiNow quit unexpectedly)
  - 🧪 ⚠ Make timer resolution requests system-wide (Windows 11) — `HKLM\…\Session Manager\kernel › GlobalTimerResolutionRequests = 1`, so '0.5 ms timer resolution while gaming' affects games on Windows 11 too (restart needed)
  - 🧪 ⚠ GPU timeout 2 s → 8 s — `HKLM\…\GraphicsDrivers › TdrDelay = 8`, fewer game crashes from a driver reset during heavy shader compiling (restart needed)
- ⚠ System tuning shows a **warning** when turned on (keys and values, possible problems, how to undo → 'I understand, turn it on'), **backs up the original value** (missing value, DWORD, string, QWORD — type included) and **restores it exactly** when turned off. Needs admin; security settings are never touched
- **Labs › Revert all** button (Labs page and Settings) and `goptinow lab revert`. The installer's 'remove everything' runs it first when there is something to revert
- `selftest --labs`: tests the new lab features only on a test registry key (HKCU\Software\NowTest) and a test process (no system values on this PC are changed)

## 1.1.0 — 2026-12-18
- 새 기능: **게임 중 뒤에 있는 앱 우선순위 낮추기** — 프로필 게임이 실행되는 동안 '보통' 인 다른 앱을 '보통 미만' 으로, 끝나면 GOptiNow 가 낮춘 것만 원래대로 (Windows 핵심 · 디스코드 · 녹화 · 오버레이는 빼고). 새 프로필은 기본 켜짐
- 새 기능: **게임별 Windows 그래픽 설정** — 프로필마다 '고성능 GPU 로 실행' · '전체 화면 최적화 끄기' (내 계정 레지스트리, 바꾸기 전 값 백업 · 프로필을 지우면 정확히 되돌림). 실행 파일을 '찾아보기' 로 고르거나, 게임이 한 번 실행되면 경로를 찾아 적용
- 새 기능: **게임 기록** — 프로필 게임이 언제 · 얼마나 실행됐고 메모리를 최대 얼마나 썼는지 (게임 프로필 페이지 · 한눈에 '최근 7일' · `goptinow sessions`)
- 새 기능: **설정 내보내기 · 가져오기** — 게임 프로필 · 메모리 제한 규칙 · 자동 정리 프리셋 · 경고 설정을 파일로 옮김 (설정 › 백업 · 옮기기, `goptinow export|import`)
- 게임 프로필 **고치기** 버튼 (지우고 다시 만들 필요 없음), 실행 파일 찾아보기
- **실험실** 페이지 (모두 기본 꺼짐, 불안정할 수 있음): 🧪 게임 중 타이머 해상도 0.5ms · 🧪 게임 중 고른 앱 일시 정지(켤 때 확인, 갑자기 꺼져도 다음 실행 때 다시 움직임) · 🧪 전체 화면 게임 자동 감지 · 🧪 게임 중 대기 메모리 자동 관리. CLI `goptinow lab list|on|off`
- 영어 번역 빠져 있던 메뉴 몇 개 (시스템 · 메모리 · 저장 등)
- 자가 시험(`selftest`)에 새 기능 시험 추가

---
- New: **lower background apps while gaming** — while a profiled game runs, other apps at 'Normal' go to 'Below normal', and only those GOptiNow lowered are restored afterwards (Windows core, Discord, recording and overlays are skipped). On by default for new profiles
- New: **per-game Windows graphics settings** — 'Run on the high-performance GPU' and 'Turn off full-screen optimizations' per profile (your account's registry; the previous value is backed up and restored exactly when the profile is deleted). Pick the executable with Browse, or the path is found the first time the game runs
- New: **game history** — when and how long each profiled game ran and its peak memory (Game profiles page, 'Last 7 days' on Overview, `goptinow sessions`)
- New: **export · import settings** — game profiles, memory limit rules, auto-cleanup preset and alert settings in one file (Settings › Backup · transfer, `goptinow export|import`)
- Game profiles now have an **Edit** button, and a Browse button for the executable
- **Labs** page (all off by default, may be unstable): 🧪 0.5 ms timer resolution while gaming · 🧪 suspend chosen apps while gaming (asks before turning on; resumed on the next start if GOptiNow quits unexpectedly) · 🧪 detect full-screen games automatically · 🧪 manage standby memory while gaming. CLI `goptinow lab list|on|off`
- Added a few missing English menu labels (System, Memory, Save …)
- `selftest` covers the new features

## 1.0.3 — 2026-12-18
- 고침: 다른 프로세스(명령 줄 · 관리자로 다시 실행 등)가 바꾼 설정을 켜져 있는 앱이 몰랐고, 나중에 저장하면서 그 값을 덮어쓰던 문제 (설정 파일이 바뀌면 다시 읽고, 저장 직전에도 다시 읽음)

## 1.0.2 — 2026-12-16
- 고침: 창을 열거나 페이지를 바꿀 때 잠깐 검은 화면 · 반쯤 그린 회색 칸으로 깨져 보이던 문제 (다 그린 뒤 한 번에 보이도록)

## 1.0.1 — 2026-12-15
- 서비스 항목 되돌리기: 서비스가 아직 멈추는 중이면 다 멈출 때까지 기다린 뒤 다시 시작 (Windows Search 처럼 멈추는 데 20초 넘게 걸리는 서비스가 '자동' 으로만 돌아가고 꺼진 채 남던 문제), 시작하지 못하면 알림
- `selftest --only <id,…>` 로 고른 항목만 시험
- 실제 PC 자가 시험 (관리자): 일반 · 시스템 항목 바꾸고 되돌리기 28 PASS, 서비스 3개 고친 뒤 다시 시험 PASS. 부팅 설정(HPET · 동적 틱)과 보안 · UAC(UAC 어둡게 · 메모리 무결성 · VBS)는 기본 시험에서 빼 두어 **미시험** (`selftest --all` 로 시험 가능)

## 1.0.0 — 2026-12-15
- 첫 출시: 게임 최적화 34개 항목(일반 · 시스템 · 보안 · UAC) — 지금 값 · 권장 값 · 위험도 · 효과 논란 표시, 원래 값 백업 · 항목별 / 영역별 / 전부 되돌리기
- 프로세스 CPU 우선순위 · 선호도, 게임 프로필(자동 적용 · 게임 중 고성능 전원 · 대기 메모리 비우기 · IFEO)
- MemNow 메모리 기능: 사용량 구성 · 정리 · 자동 정리 프리셋 · 제한 규칙 · 경고
- CLI: status · list · apply · revert · mem · clean · top · priority · affinity · profile · limit · alert · selftest (`--json`)
- 심플 다크 / 라이트(자동), 한국어 / English, 자체 자동 업데이트, 버그 리포트 · 후원
