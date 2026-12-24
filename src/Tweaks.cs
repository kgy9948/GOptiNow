// 게임 최적화 설정: 항목마다 현재 값 · 권장 값 · 위험도 · 효과 논란 여부.
// 바꾸기 전에 원래 값을 처음 한 번만 백업(backup.json)하고, 항목별 · 전부 되돌리기로 정확히 복원한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;
using NowKit;

namespace GOptiNow
{
    public enum Risk { Low, Mid, High }

    public sealed class RegVal
    {
        public RegistryHive Hive; public string Key, Name; public object Value; public RegistryValueKind Kind;   // Value == null → 값 지우기
        public RegVal(RegistryHive h, string key, string name, object v, RegistryValueKind k = RegistryValueKind.DWord) { Hive = h; Key = key; Name = name; Value = v; Kind = k; }
    }

    public sealed class Tweak
    {
        public string Id, Cat, Name, Desc, Note, Want;
        public Risk Risk = Risk.Low;
        public bool Rec, Unsure, Reboot, SignOut, Admin;
        public Func<RegVal[]> Vals;            // 레지스트리 항목
        public Func<bool> On;                  // 사용자 정의 항목
        public Func<string> Now, Do, Undo;     // Do/Undo: null = 성공, 아니면 오류
        public Func<bool> Has;                 // 이 PC 에서 쓸 수 있는지
        public string OpenTarget;              // '설정 열기'
        public bool Info => Do == null && Vals == null;
        public bool Available { get { try { return Has == null || Has(); } catch { return false; } } }
        public bool IsOn { get { try { return On != null ? On() : Vals != null && Vals().All(Reg.Matches); } catch { return false; } } }
        public bool HasBackup => Tweaks.Backup.ContainsKey(Id);
        public string NowText { get { try { return Now != null ? Now() : Vals != null ? string.Join(" · ", Vals().Select(v => v.Name + " = " + Reg.Show(Reg.Read(v)))) : ""; } catch (Exception ex) { return ex.Message; } } }
        public string WantText => Want != null ? I18n.T(Want) : Vals != null ? string.Join(" · ", Vals().Select(v => v.Name + " = " + Reg.Show(v.Value))) : "";
        /// <summary>'권장 모두 적용' 에 들어가는지</summary>
        public bool InRecommended => Rec && !Unsure && Risk != Risk.High && !Info && Available;
        public string CatName => Tweaks.CatName(Cat);
    }

    /// <summary>레지스트리 읽기 · 쓰기</summary>
    public static class Reg
    {
        static RegistryKey Base(RegistryHive h) => RegistryKey.OpenBaseKey(h, RegistryView.Registry64);
        public static object Read(RegistryHive h, string key, string name) { try { using (var b = Base(h)) using (var k = b.OpenSubKey(key)) return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames); } catch { return null; } }
        public static object Read(RegVal v) => Read(v.Hive, v.Key, v.Name);
        public static RegistryValueKind KindOf(RegistryHive h, string key, string name) { try { using (var b = Base(h)) using (var k = b.OpenSubKey(key)) return k?.GetValueKind(name) ?? RegistryValueKind.Unknown; } catch { return RegistryValueKind.Unknown; } }
        public static bool Matches(RegVal v)
        {
            var cur = Read(v);
            if (v.Value == null) return cur == null;
            if (cur == null) return false;
            if (v.Kind == RegistryValueKind.DWord) { try { return unchecked((uint)Convert.ToInt64(cur)) == unchecked((uint)Convert.ToInt64(v.Value)); } catch { return false; } }
            return string.Equals(Str(cur), Str(v.Value), StringComparison.Ordinal);
        }
        public static void Write(RegistryHive h, string key, string name, object value, RegistryValueKind kind)
        {
            using (var b = Base(h))
            {
                if (value == null) { using (var k = b.OpenSubKey(key, true)) k?.DeleteValue(name, false); return; }
                using (var k = b.CreateSubKey(key, true)) k.SetValue(name, value, kind);
            }
        }
        public static string Str(object o) => o is string[] a ? string.Join("\n", a) : Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>보여 주기: 없음 · 10진수 (큰 값은 16진수)</summary>
        public static string Show(object o)
        {
            if (o == null) return I18n.T("(없음)");
            if (o is int i) return i < 0 || i > 0xFFFF ? "0x" + unchecked((uint)i).ToString("X8") : i.ToString();
            if (o is string[] a) return string.Join(", ", a);
            return Str(o);
        }
    }

    public static class Tweaks
    {
        const RegistryHive CU = RegistryHive.CurrentUser, LM = RegistryHive.LocalMachine;
        const string GameBar = @"Software\Microsoft\GameBar", GCS = @"System\GameConfigStore";
        const string SysProf = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        const string PolSys = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        const string DG = @"SYSTEM\CurrentControlSet\Control\DeviceGuard";
        const string DxKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        static RegVal R(RegistryHive h, string k, string n, object v, RegistryValueKind kind = RegistryValueKind.DWord) => new RegVal(h, k, n, v, kind);
        static Func<RegVal[]> V(params RegVal[] v) => () => v;

        public static readonly string[] Cats = { "user", "system", "security" };
        public static string CatName(string c) => c == "user" ? "일반" : c == "system" ? "시스템" : "보안 · UAC";
        public static string RiskName(Risk r) => r == Risk.Low ? "낮음" : r == Risk.Mid ? "보통" : "높음";

        public static bool HasBattery { get { try { return (SystemInformation.PowerStatus.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.Unknown; } catch { return false; } } }
        static readonly bool Laptop = HasBattery;
        static int Build { get { try { return int.Parse(Reg.Read(LM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber") as string ?? "0"); } catch { return 0; } } }

        public static readonly List<Tweak> All = new List<Tweak>
        {
            // ═══════════ 일반 (내 계정 · 관리자 필요 없음) ═══════════
            new Tweak { Id = "gamemode", Cat = "user", Rec = true, Name = "게임 모드 켜기", OpenTarget = "ms-settings:gaming-gamemode",
                Desc = "게임을 하는 동안 Windows 업데이트 설치 · 드라이버 설치 · 일부 백그라운드 작업을 미루고 게임에 CPU 를 먼저 줍니다.",
                Vals = V(R(CU, GameBar, "AutoGameModeEnabled", 1), R(CU, GameBar, "AllowAutoGameMode", 1)) },
            new Tweak { Id = "gamedvr", Cat = "user", Rec = true, Name = "백그라운드 게임 녹화(Game DVR) 끄기",
                Desc = "Xbox Game Bar 가 게임 화면을 뒤에서 계속 녹화해 두는 기능을 꺼 프레임 손실을 막습니다. Rewynd 같은 다른 녹화 프로그램과는 상관없습니다.",
                Vals = V(R(CU, GCS, "GameDVR_Enabled", 0), R(CU, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0)) },
            new Tweak { Id = "winopt", Cat = "user", Rec = true, Name = "창 모드 게임 최적화 (Windows 11)", OpenTarget = "ms-settings:display-advancedgraphics",
                Desc = "창 · 테두리 없는 창 모드로 실행한 DirectX 10/11 게임도 전체 화면처럼 '플립' 방식으로 그려 지연을 줄이고 VRR · 자동 HDR 을 쓸 수 있게 합니다.",
                Has = () => Build >= 22000, Want = "SwapEffectUpgradeEnable=1",
                Vals = () => new[] { R(CU, DxKey, "DirectXUserGlobalSettings", DxMerge(Reg.Read(CU, DxKey, "DirectXUserGlobalSettings") as string, "SwapEffectUpgradeEnable", "1"), RegistryValueKind.String) } },
            new Tweak { Id = "mouseaccel", Cat = "user", Rec = true, Name = "마우스 가속 끄기",
                Desc = "'포인터 정확도 향상' 을 꺼서 손 움직임과 커서 이동을 1:1 로 맞춥니다 (에임이 일정해짐).",
                Vals = V(R(CU, @"Control Panel\Mouse", "MouseSpeed", "0", RegistryValueKind.String), R(CU, @"Control Panel\Mouse", "MouseThreshold1", "0", RegistryValueKind.String), R(CU, @"Control Panel\Mouse", "MouseThreshold2", "0", RegistryValueKind.String)) },
            new Tweak { Id = "stickykeys", Cat = "user", Rec = true, Name = "고정 키 · 토글 키 · 필터 키 단축키 끄기",
                Desc = "게임 중 Shift 를 다섯 번 누르거나 Num Lock 을 오래 눌러도 접근성 창이 튀어나와 게임이 최소화되지 않게 합니다.",
                Vals = V(R(CU, @"Control Panel\Accessibility\StickyKeys", "Flags", "506", RegistryValueKind.String), R(CU, @"Control Panel\Accessibility\ToggleKeys", "Flags", "58", RegistryValueKind.String), R(CU, @"Control Panel\Accessibility\Keyboard Response", "Flags", "122", RegistryValueKind.String)) },
            new Tweak { Id = "gamebar", Cat = "user", Name = "Game Bar 단축키 · 컨트롤러 버튼 끄기", OpenTarget = "ms-settings:gaming-gamebar",
                Desc = "Win + G 나 컨트롤러의 Xbox 버튼으로 Game Bar 가 뜨지 않게 합니다. 게임 모드는 그대로 동작합니다.",
                Vals = V(R(CU, GameBar, "UseNexusForGameBarEnabled", 0)) },
            new Tweak { Id = "anim", Cat = "user", Name = "창 애니메이션 끄기",
                Desc = "창을 열고 닫거나 최소화할 때의 애니메이션을 끕니다. 조금 더 빠르게 느껴지지만 게임 프레임에는 거의 영향이 없습니다.",
                Vals = V(R(CU, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", RegistryValueKind.String)) },
            new Tweak { Id = "transparency", Cat = "user", Name = "투명 효과 끄기", OpenTarget = "ms-settings:colors",
                Desc = "작업 표시줄 · 시작 메뉴 · 창의 반투명 효과를 꺼서 GPU 를 아주 조금 덜 씁니다.",
                Vals = V(R(CU, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0)) },
            new Tweak { Id = "toasts", Cat = "user", SignOut = true, Name = "알림 배너 끄기 (방해 금지)", OpenTarget = "ms-settings:notifications",
                Desc = "모든 앱의 알림 배너가 화면에 뜨지 않습니다 (알림 센터에는 남음). Windows 11 은 전체 화면 게임 중 자동으로 방해 금지가 켜지므로 대부분 필요 없습니다.",
                Vals = V(R(CU, @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 0)) },
            new Tweak { Id = "bgapps", Cat = "user", Risk = Risk.Mid, Name = "백그라운드 앱 끄기",
                Desc = "Store 앱(메일 · 날씨 · Xbox 등)이 뒤에서 실행되지 않게 합니다. 그 앱들의 알림 · 동기화가 멈춥니다.",
                Vals = V(R(CU, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1), R(CU, @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0)) },
            new Tweak { Id = "fso", Cat = "user", Unsure = true, Name = "전체 화면 최적화 끄기 (모든 게임)",
                Desc = "Windows 가 전체 화면 게임을 창 모드처럼 다루는 '전체 화면 최적화' 를 모든 게임에서 끕니다.",
                Note = "Windows 10 초기에는 입력 지연이 준다는 보고가 있었지만, Windows 11 에서는 켜 두는 편이 대체로 낫고 끄면 Alt+Tab · 오버레이 · HDR 에 문제가 생길 수 있습니다. 게임마다 다르니 직접 비교해 보고 정하세요.",
                Vals = V(R(CU, GCS, "GameDVR_FSEBehaviorMode", 2), R(CU, GCS, "GameDVR_HonorUserFSEBehaviorMode", 1), R(CU, GCS, "GameDVR_FSEBehavior", 2), R(CU, GCS, "GameDVR_DXGIHonorFSEWindowsCompatible", 1)) },

            // ═══════════ 시스템 (관리자) ═══════════
            new Tweak { Id = "hags", Cat = "system", Admin = true, Rec = true, Reboot = true, Name = "하드웨어 가속 GPU 예약 (HAGS)", OpenTarget = "ms-settings:display-advancedgraphics",
                Desc = "GPU 가 직접 그리기 작업 순서를 관리해 CPU 부담과 지연을 줄입니다. DLSS 프레임 생성에 필요합니다 (지원 GPU · 최신 드라이버).",
                Vals = V(R(LM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2)) },
            new Tweak { Id = "power", Cat = "system", Admin = true, Rec = !Laptop, Name = "고성능 전원 관리 옵션", Want = "고성능", OpenTarget = "powercfg.cpl",
                Desc = "CPU 가 절전 상태로 덜 내려가 반응이 빨라집니다.", Note = Laptop ? "이 PC 는 배터리가 있어 권장에서 뺐습니다 (배터리가 빨리 닳고 뜨거워짐)." : null,
                On = () => { var a = Pw.Active(out _); return a == Pw.High || a == Pw.Ultimate || a != null && (a == Pw.Created("power") || a == Pw.Created("ultimate")); },
                Now = () => { Pw.Active(out var n); return n ?? "?"; }, Do = () => Pw.PlanDo("power", Pw.High), Undo = () => Pw.PlanUndo("power") },
            new Tweak { Id = "ultimate", Cat = "system", Admin = true, Name = "최고 성능 전원 관리 옵션", Want = "최고 성능", OpenTarget = "powercfg.cpl",
                Desc = "고성능보다 한 단계 더 — 장치 절전까지 줄여 지연을 최소화합니다. 데스크톱용이며 전력을 더 씁니다.",
                On = () => { var a = Pw.Active(out _); return a == Pw.Ultimate || a != null && a == Pw.Created("ultimate"); },
                Now = () => { Pw.Active(out var n); return n ?? "?"; }, Do = () => Pw.PlanDo("ultimate", Pw.Ultimate), Undo = () => Pw.PlanUndo("ultimate") },
            Pw.Setting("usbsuspend", Pw.SubUsb, Pw.UsbSuspend, 0, "USB 선택적 절전 끄기 (전원 연결 시)", "마우스 · 키보드 · 헤드셋이 잠깐 끊기거나 늦게 깨어나는 문제를 막습니다.", true, false, Risk.Low, "사용 안 함"),
            new Tweak { Id = "sysresp", Cat = "system", Admin = true, Rec = true, Name = "백그라운드 몫 줄이기 (SystemResponsiveness)",
                Desc = "멀티미디어 스케줄러(MMCSS)가 백그라운드 작업에 남겨 두는 CPU 몫을 20% 에서 10% 로 줄입니다 (10 미만은 Windows 가 20 으로 처리).",
                Vals = V(R(LM, SysProf, "SystemResponsiveness", 10)) },
            new Tweak { Id = "gamestask", Cat = "system", Admin = true, Rec = true, Name = "게임 작업 우선순위 (MMCSS Games)",
                Desc = "MMCSS 에 'Games' 로 등록하는 게임의 CPU · GPU · 디스크 우선순위를 높입니다. 등록하지 않는 게임에는 영향이 없습니다.",
                Vals = V(R(LM, SysProf + @"\Tasks\Games", "GPU Priority", 8), R(LM, SysProf + @"\Tasks\Games", "Priority", 6), R(LM, SysProf + @"\Tasks\Games", "Scheduling Category", "High", RegistryValueKind.String), R(LM, SysProf + @"\Tasks\Games", "SFIO Priority", "High", RegistryValueKind.String)) },
            Bcd.Tweak("hpet", "useplatformclock", null, "HPET 강제 사용 해제 (useplatformclock)", "누군가 부팅 설정에 useplatformclock 을 켜 두었다면 지우고 Windows 기본 타이머(TSC)로 돌려 지연을 줄입니다. 설정이 없으면 이미 권장 상태입니다.", true, false, Risk.Low),
            new Tweak { Id = "dop2p", Cat = "system", Admin = true, Rec = true, Name = "업데이트 P2P 업로드 끄기",
                Desc = "배달 최적화가 다른 PC 에 Windows 업데이트를 올려 주느라 업로드 대역폭을 쓰지 않게 합니다.",
                Vals = V(R(LM, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0)) },
            Svc.Tweak("svc.diagtrack", new[] { "DiagTrack" }, "진단 데이터 전송 서비스 끄기 (DiagTrack)", "Microsoft 로 사용 기록을 보내는 서비스를 멈춥니다. 디스크 · 네트워크 사용이 조금 줄고 Windows 기능에는 영향이 없습니다.", true, false, Risk.Low),
            Svc.Tweak("svc.wsearch", new[] { "WSearch" }, "Windows Search 색인 끄기", "파일 색인을 멈춰 디스크 · CPU 사용을 줄입니다. 시작 메뉴 · 탐색기의 파일 검색이 느려지고 Outlook 검색이 안 될 수 있습니다.", false, false, Risk.Mid),
            Svc.Tweak("svc.sysmain", new[] { "SysMain" }, "SysMain(Superfetch) 끄기", "자주 쓰는 앱을 미리 메모리에 올려 두는 서비스를 멈춥니다.", false, true, Risk.Mid,
                "SSD 에선 효과가 작고 HDD 에선 오히려 앱 시작이 느려질 수 있습니다. 디스크 사용률이 계속 100% 일 때만 시험해 보세요."),
            Pw.Setting("coreparking", Pw.SubProc, Pw.CpMinCores, 100, "코어 파킹 끄기 (전원 연결 시)", "쉬는 CPU 코어를 재우지 않고 모두 깨어 있게 합니다.", false, true, Risk.Low, "100% (모든 코어)",
                "최신 Windows 와 CPU(Intel 12세대 이후 · AMD X3D 등)는 코어 파킹으로 게임을 알맞은 코어에 보내므로, 끄면 오히려 느려질 수 있습니다."),
            Pw.Setting("procmin", Pw.SubProc, Pw.ThrottleMin, 100, "최소 프로세서 상태 100% (전원 연결 시)", "CPU 클럭이 쉬는 동안에도 내려가지 않게 합니다.", false, true, Risk.Mid, "100%",
                "최신 CPU 는 클럭을 매우 빨리 올리므로 체감 차이가 작고, 쉴 때도 전력 · 발열 · 팬 소음이 늘어납니다."),
            new Tweak { Id = "netthrottle", Cat = "system", Admin = true, Unsure = true, Name = "네트워크 조절 끄기 (NetworkThrottlingIndex)",
                Desc = "멀티미디어를 재생하는 동안 네트워크 패킷 처리량을 제한하는 기능을 끕니다.",
                Note = "게임 지연에 효과가 있다는 측정 근거가 약하고, 고속 네트워크에서 오히려 처리량이 떨어졌다는 보고도 있습니다.",
                Vals = V(R(LM, SysProf, "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF))) },
            new Tweak { Id = "nagle", Cat = "system", Admin = true, Unsure = true, Name = "Nagle 알고리즘 끄기 (TcpAckFrequency · TCPNoDelay)",
                Desc = "연결된 모든 네트워크 어댑터에서 작은 TCP 패킷을 모아 보내지 않고 바로 보냅니다.",
                Note = "TCP 를 쓰는 일부 오래된 게임(MMO 등)에서만 효과가 있습니다. 요즘 게임은 대부분 UDP 를 쓰거나 스스로 Nagle 을 끕니다.",
                Has = () => Net.Interfaces().Count > 0, Vals = () => Net.Interfaces().SelectMany(k => new[] { R(LM, k, "TcpAckFrequency", 1), R(LM, k, "TCPNoDelay", 1) }).ToArray(),
                Now = () => { var v = Net.Interfaces().SelectMany(k => new[] { Reg.Read(LM, k, "TcpAckFrequency"), Reg.Read(LM, k, "TCPNoDelay") }).ToList(); return I18n.F("어댑터 {0}개 · 꺼진 값 {1}/{2}", v.Count / 2, v.Count(x => x is int i && i == 1), v.Count); } },
            new Tweak { Id = "prisep", Cat = "system", Admin = true, Unsure = true, Name = "전경 앱 우선 (Win32PrioritySeparation)",
                Desc = "앞에 있는 창(게임)의 스레드에 더 짧고 잦은 실행 시간을 줍니다. Windows 기본값은 2 입니다.",
                Note = "인터넷에 많이 퍼진 설정이지만 체감 효과가 측정으로 확인되지 않았습니다.",
                Vals = V(R(LM, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26)) },
            new Tweak { Id = "pthrottle", Cat = "system", Admin = true, Unsure = true, Name = "전원 조절(Power Throttling) 끄기",
                Desc = "백그라운드 앱을 저전력 · 효율 코어로 보내는 Windows 기능을 끕니다.",
                Note = "게임은 앞에 있어서 원래 영향을 받지 않습니다. 끄면 백그라운드 앱도 전력을 많이 써서 노트북 배터리 · 발열이 늘어납니다.",
                Vals = V(R(LM, @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1)) },
            Bcd.Tweak("dyntick", "disabledynamictick", "Yes", "동적 틱 끄기 (disabledynamictick)", "쉬는 동안 타이머 인터럽트를 줄이는 기능을 끄고 항상 일정한 간격으로 둡니다.", false, true, Risk.Mid,
                "효과 측정이 엇갈리고 전력 소비가 늘어납니다. 마이크로 끊김이 있을 때만 시험해 보세요."),
            new Tweak { Id = "mpo", Cat = "system", Admin = true, Unsure = true, Risk = Risk.Mid, Reboot = true, Name = "다중 평면 오버레이(MPO) 끄기",
                Desc = "DWM 의 다중 평면 오버레이를 끕니다. 일부 NVIDIA · AMD 환경의 화면 깜박임 · 검은 화면 · 끊김을 고칠 때 쓰는 설정입니다.",
                Note = "문제가 없으면 켜 두는 편이 GPU 를 덜 쓰고 효율적입니다. 증상이 있을 때만 쓰세요.",
                Vals = V(R(LM, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5)) },

            // ═══════════ 보안 · UAC (관리자) ═══════════
            new Tweak { Id = "uac", Cat = "security", Admin = true, Name = "UAC 알림 수준", OpenTarget = "UserAccountControlSettings.exe",
                Desc = "앱이 관리자 권한을 요청할 때 어떻게 묻는지입니다. 게임 성능에는 영향이 없고, 끄는 것은 권장하지 않습니다.",
                Now = () => I18n.T(Uac.Names[Uac.Level]), Want = "앱이 바꿀 때만 알림 (기본)" },
            new Tweak { Id = "uacdim", Cat = "security", Admin = true, Risk = Risk.Mid, Name = "UAC 창에서 화면 어둡게 하지 않기",
                Desc = "UAC 확인 창이 보안 데스크톱으로 바뀌지 않아 전체 화면 게임이 최소화되거나 튕기지 않습니다. 대신 다른 프로그램이 확인 창을 흉내 내기 쉬워집니다.",
                Vals = V(R(LM, PolSys, "PromptOnSecureDesktop", 0)) },
            new Tweak { Id = "hvci", Cat = "security", Admin = true, Risk = Risk.High, Reboot = true, Name = "메모리 무결성(HVCI) 끄기", OpenTarget = "windowsdefender://coreisolation",
                Desc = "코어 격리의 메모리 무결성을 끕니다. 일부 게임에서 프레임이 몇 % 오를 수 있습니다.",
                Note = "커널 드라이버 공격에 대한 보호가 꺼집니다. 일부 안티치트 · 회사 정책은 켜져 있어야 합니다. 끄고 다시 시작한 뒤 차이가 없으면 다시 켜 두세요.",
                Vals = V(R(LM, DG + @"\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0)),
                Now = () => Reg.Show(Reg.Read(LM, DG + @"\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled")) + " · " + I18n.T(DevGuard.HvciRunning ? "지금 실행 중" : "지금 꺼짐") },
            new Tweak { Id = "vbs", Cat = "security", Admin = true, Risk = Risk.High, Reboot = true, Name = "가상화 기반 보안(VBS) 끄기", OpenTarget = "windowsdefender://coreisolation",
                Desc = "메모리 무결성 · Credential Guard 가 올라가는 가상화 기반 보안을 끕니다.",
                Note = "UEFI 잠금으로 켜진 경우 레지스트리로는 꺼지지 않습니다. Hyper-V · WSL2 · Windows 샌드박스를 쓰면 VBS 가 계속 켜질 수 있습니다. 보안이 크게 낮아집니다.",
                Vals = V(R(LM, DG, "EnableVirtualizationBasedSecurity", 0)),
                Now = () => Reg.Show(Reg.Read(LM, DG, "EnableVirtualizationBasedSecurity")) + " · " + I18n.T(DevGuard.VbsRunning ? "지금 실행 중" : "지금 꺼짐") },
        };

        public static Tweak Find(string id) => All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>DirectXUserGlobalSettings ("a=1;b=0;") 안의 한 값을 바꾼 문자열</summary>
        static string DxMerge(string s, string key, string val)
        {
            var parts = (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(p => !p.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)).ToList();
            parts.Add(key + "=" + val);
            return string.Join(";", parts) + ";";
        }

        // ── 백업 (원래 값) ──
        public static string BackupFile = Path.Combine(Kit.DataDir, "backup.json");
        static Dictionary<string, object> _b;
        public static Dictionary<string, object> Backup { get { if (_b == null) _b = LoadBackup(); return _b; } }
        static Dictionary<string, object> LoadBackup() { try { return File.Exists(BackupFile) ? MiniJson.Obj(MiniJson.Parse(File.ReadAllText(BackupFile))) ?? new Dictionary<string, object>() : new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
        public static void SaveBackup() { try { Directory.CreateDirectory(Path.GetDirectoryName(BackupFile)); File.WriteAllText(BackupFile, MiniJson.Write(Backup)); } catch (Exception ex) { Kit.Log("백업 저장 실패: " + ex.Message); } }
        /// <summary>(자가 시험) 다른 백업 파일 쓰기</summary>
        public static void UseBackupFile(string path) { BackupFile = path; _b = null; }

        /// <summary>적용 (원래 값을 처음 한 번만 백업). null = 성공</summary>
        public static string Apply(Tweak t)
        {
            if (t.Info) return I18n.T("정보 항목이라 바꿀 수 없습니다");
            if (!t.Available) return I18n.T("이 PC 에서는 쓸 수 없습니다");
            if (t.Admin && !Kit.IsAdmin) return I18n.T("관리자 권한이 필요합니다");
            try
            {
                Cmd.Clear();
                if (t.Do != null) return t.Do();
                var vals = t.Vals();
                if (!Backup.ContainsKey(t.Id))
                {
                    Backup[t.Id] = vals.Select(v => { var cur = Reg.Read(v); return (object)MiniJson.O("hive", v.Hive.ToString(), "key", v.Key, "name", v.Name, "exists", cur != null, "kind", cur != null ? Reg.KindOf(v.Hive, v.Key, v.Name).ToString() : "", "value", cur == null ? null : Reg.Str(cur)); }).ToList();
                    SaveBackup();
                }
                foreach (var v in vals) Reg.Write(v.Hive, v.Key, v.Name, v.Value, v.Kind);
                Broadcast();
                Kit.Log("적용: " + t.Id);
                return null;
            }
            catch (Exception ex) { return ex.GetBaseException().Message; }
            finally { Cmd.Clear(); }
        }

        /// <summary>되돌리기 (백업이 있을 때만). null = 성공</summary>
        public static string Revert(Tweak t)
        {
            if (!t.HasBackup) return I18n.T("백업이 없어 되돌릴 수 없습니다");
            if (t.Admin && !Kit.IsAdmin) return I18n.T("관리자 권한이 필요합니다");
            try
            {
                Cmd.Clear();
                if (t.Undo != null) return t.Undo();
                if (!(Backup[t.Id] is List<object> list)) return I18n.T("백업이 없어 되돌릴 수 없습니다");
                foreach (var e in list.Select(MiniJson.Obj).Where(x => x != null))
                {
                    var hive = (RegistryHive)Enum.Parse(typeof(RegistryHive), MiniJson.Str(e, "hive"));
                    string key = MiniJson.Str(e, "key"), name = MiniJson.Str(e, "name");
                    if (!(MiniJson.Bool(e, false, "exists"))) { Reg.Write(hive, key, name, null, RegistryValueKind.Unknown); continue; }
                    var kind = Enum.TryParse<RegistryValueKind>(MiniJson.Str(e, "kind"), out var k) ? k : RegistryValueKind.String;
                    string s = MiniJson.Str(e, "value") ?? "";
                    object val = kind == RegistryValueKind.DWord ? (object)unchecked((int)long.Parse(s)) : kind == RegistryValueKind.QWord ? (object)long.Parse(s) : kind == RegistryValueKind.MultiString ? (object)s.Split('\n') : s;
                    Reg.Write(hive, key, name, val, kind);
                }
                Backup.Remove(t.Id); SaveBackup();
                Broadcast();
                Kit.Log("되돌림: " + t.Id);
                return null;
            }
            catch (Exception ex) { return ex.GetBaseException().Message; }
            finally { Cmd.Clear(); }
        }

        /// <summary>백업이 있는 항목을 목록 반대 순서로 전부 되돌리기 → (성공, 실패 목록)</summary>
        public static (int ok, List<string> fails) RevertAll()
        {
            int ok = 0; var fails = new List<string>();
            foreach (var t in All.AsEnumerable().Reverse().Where(x => x.HasBackup))
            {
                var e = Revert(t);
                if (e == null) ok++; else fails.Add(I18n.T(t.Name) + ": " + e);
            }
            return (ok, fails);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, string l, int flags, int timeout, out IntPtr res);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int a, int b, int[] c, int d);
        [StructLayout(LayoutKind.Sequential)] struct ANIMATIONINFO { public int cbSize, iMinAnimate; }
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int a, int b, ref ANIMATIONINFO c, int d);
        /// <summary>바뀐 설정을 앱에 알리고, 마우스 가속 · 창 애니메이션은 바로 반영</summary>
        static void Broadcast()
        {
            try
            {
                SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "Policy", 2, 1000, out _);
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse"))
                {
                    int G(string n, int d) => int.TryParse(k?.GetValue(n) as string, out var v) ? v : d;
                    SystemParametersInfo(0x0004 /*SPI_SETMOUSE*/, 0, new[] { G("MouseThreshold1", 6), G("MouseThreshold2", 10), G("MouseSpeed", 1) }, 2);
                }
                var ma = Reg.Read(CU, @"Control Panel\Desktop\WindowMetrics", "MinAnimate") as string;
                var ai = new ANIMATIONINFO { cbSize = 8, iMinAnimate = ma == "0" ? 0 : 1 };
                SystemParametersInfo(0x0049 /*SPI_SETANIMATION*/, 8, ref ai, 2);
            }
            catch { }
        }
    }

    /// <summary>명령 실행 결과 캐시 (화면 한 번 그릴 때 같은 powercfg · bcdedit 를 여러 번 부르지 않게)</summary>
    static class Cmd
    {
        static readonly Dictionary<string, (DateTime at, int code, string o)> _c = new Dictionary<string, (DateTime, int, string)>();
        static readonly System.Text.Encoding Oem = GetOem();
        static System.Text.Encoding GetOem() { try { return System.Text.Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage); } catch { return System.Text.Encoding.Default; } }
        public static void Clear() { lock (_c) _c.Clear(); }
        public static int Run(string file, string args, out string o, bool cache = true)
        {
            string k = file + " " + args;
            lock (_c) if (cache && _c.TryGetValue(k, out var v) && (DateTime.Now - v.at).TotalSeconds < 5) { o = v.o; return v.code; }
            int code = Kit.Run(file, args, out o, 20000, Oem);
            o = o ?? "";
            lock (_c) { if (cache) _c[k] = (DateTime.Now, code, o); else _c.Clear(); }
            return code;
        }
    }

    /// <summary>전원 관리 옵션 (powercfg)</summary>
    public static class Pw
    {
        public const string High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        public const string SubProc = "54533251-82be-4824-96c1-47b60b740d00", CpMinCores = "0cc5b647-c1df-4637-891a-dec35c318583", ThrottleMin = "893dee8e-2bef-41e0-89c6-b55d0929964c";
        public const string SubUsb = "2a737441-1930-4402-8d77-b2bebba308a3", UsbSuspend = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";
        static readonly Regex G = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");

        public static string Active(out string name)
        {
            name = null;
            Cmd.Run("powercfg.exe", "/getactivescheme", out var o);
            var m = G.Match(o); if (!m.Success) return null;
            var n = Regex.Match(o, @"\(([^)]*)\)\s*$"); name = n.Success ? n.Groups[1].Value.Trim() : m.Value;
            return m.Value.ToLowerInvariant();
        }
        public static bool Exists(string guid) { Cmd.Run("powercfg.exe", "/list", out var o); return o.IndexOf(guid, StringComparison.OrdinalIgnoreCase) >= 0; }
        public static bool SetActive(string guid) { bool ok = Cmd.Run("powercfg.exe", "/setactive " + guid, out _, false) == 0; return ok; }
        /// <summary>숨겨진 기본 구성표(고성능 · 최고 성능) 사본 만들기 → 새 GUID</summary>
        public static string Duplicate(string guid) { Cmd.Run("powercfg.exe", "/duplicatescheme " + guid, out var o, false); var m = G.Match(o); return m.Success ? m.Value.ToLowerInvariant() : null; }
        public static string Created(string id) => Tweaks.Backup.TryGetValue(id, out var v) && MiniJson.Obj(v) is Dictionary<string, object> d ? MiniJson.Str(d, "created") : null;

        /// <summary>그 구성표로 바꾸기 (없으면 사본을 만들어 씀). 원래 구성표 · 만든 사본을 백업</summary>
        public static string PlanDo(string id, string guid)
        {
            var prev = Active(out _);
            if (prev == null) return I18n.T("전원 관리 옵션을 읽지 못했습니다");
            string created = null;
            if (!SetActive(guid))
            {
                created = Duplicate(guid);
                if (created == null || !SetActive(created)) { if (created != null) Cmd.Run("powercfg.exe", "/delete " + created, out _, false); return I18n.T("이 PC 는 이 전원 관리 옵션을 쓸 수 없습니다 (모던 스탠바이 기기)"); }
            }
            if (!Tweaks.Backup.ContainsKey(id)) Tweaks.Backup[id] = MiniJson.O("prev", prev, "created", created);
            Tweaks.SaveBackup();
            return null;
        }
        public static string PlanUndo(string id)
        {
            if (!(Tweaks.Backup.TryGetValue(id, out var v) && MiniJson.Obj(v) is Dictionary<string, object> d)) return I18n.T("백업이 없어 되돌릴 수 없습니다");
            var prev = MiniJson.Str(d, "prev"); var created = MiniJson.Str(d, "created");
            if (prev != null && !SetActive(prev)) return I18n.F("원래 전원 관리 옵션({0})으로 돌리지 못했습니다", prev);
            if (created != null && Active(out _) != created) Cmd.Run("powercfg.exe", "/delete " + created, out _, false);
            Tweaks.Backup.Remove(id); Tweaks.SaveBackup();
            return null;
        }

        /// <summary>지금 구성표의 전원 연결(AC) 값</summary>
        public static int? Ac(string scheme, string sub, string setting)
        {
            if (scheme == null) return null;
            if (Cmd.Run("powercfg.exe", "/qh " + scheme + " " + sub + " " + setting, out var o) != 0) return null;
            var ms = Regex.Matches(o, @"0x([0-9a-fA-F]{8})");
            if (ms.Count < 2) return null;
            return Convert.ToInt32(ms[ms.Count - 2].Groups[1].Value, 16);
        }
        public static bool SetAc(string scheme, string sub, string setting, int v)
        {
            bool ok = Cmd.Run("powercfg.exe", "/setacvalueindex " + scheme + " " + sub + " " + setting + " " + v, out _, false) == 0;
            if (ok && scheme == Active(out _)) Cmd.Run("powercfg.exe", "/setactive " + scheme, out _, false);
            return ok;
        }

        /// <summary>전원 설정 하나(지금 구성표 · 전원 연결 시)를 바꾸는 항목</summary>
        public static Tweak Setting(string id, string sub, string setting, int want, string name, string desc, bool rec, bool unsure, Risk risk, string wantText, string note = null) => new Tweak
        {
            Id = id, Cat = "system", Admin = true, Rec = rec, Unsure = unsure, Risk = risk, Name = name, Desc = desc, Note = note, Want = wantText, OpenTarget = "powercfg.cpl",
            Has = () => Ac(Active(out _), sub, setting) != null,
            On = () => Ac(Active(out _), sub, setting) == want,
            Now = () => { var v = Ac(Active(out _), sub, setting); return v == null ? "?" : sub == SubUsb ? I18n.T(v == 0 ? "사용 안 함" : "사용") : v + "%"; },
            Do = () =>
            {
                var sch = Active(out _); var cur = Ac(sch, sub, setting);
                if (cur == null) return I18n.T("이 설정을 읽지 못했습니다");
                if (!Tweaks.Backup.ContainsKey(id)) { Tweaks.Backup[id] = MiniJson.O("scheme", sch, "value", (double)cur.Value); Tweaks.SaveBackup(); }
                return SetAc(sch, sub, setting, want) ? null : I18n.T("powercfg 가 실패했습니다");
            },
            Undo = () =>
            {
                var d = MiniJson.Obj(Tweaks.Backup[id]);
                if (!SetAc(MiniJson.Str(d, "scheme"), sub, setting, (int)MiniJson.Num(d, 0, "value"))) return I18n.T("powercfg 가 실패했습니다");
                Tweaks.Backup.Remove(id); Tweaks.SaveBackup(); return null;
            },
        };
    }

    /// <summary>부팅 설정 (bcdedit, 관리자)</summary>
    static class Bcd
    {
        /// <summary>{current} 의 값. null = 설정 없음, "?" = 읽을 수 없음(관리자 아님)</summary>
        public static string Read(string name)
        {
            if (!Kit.IsAdmin) return "?";
            if (Cmd.Run("bcdedit.exe", "/enum {current}", out var o) != 0) return "?";
            foreach (var l in o.Split('\n'))
            {
                var m = Regex.Match(l.Trim(), "^" + name + @"\s+(\S+)", RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value;
            }
            return null;
        }
        static string Set(string name, string val) => Cmd.Run("bcdedit.exe", val == null ? "/deletevalue {current} " + name : "/set {current} " + name + " " + val.ToLowerInvariant(), out var o, false) == 0 ? null : o.Trim();

        /// <summary>want == null → 값이 없어야 권장</summary>
        public static Tweak Tweak(string id, string name, string want, string title, string desc, bool rec, bool unsure, Risk risk, string note = null) => new Tweak
        {
            Id = id, Cat = "system", Admin = true, Rec = rec, Unsure = unsure, Risk = risk, Reboot = true, Name = title, Desc = desc, Note = note,
            Want = want == null ? "설정 없음 (Windows 기본)" : name + " = " + want,
            On = () => { var v = Read(name); return v != "?" && (want == null ? v == null : string.Equals(v, want, StringComparison.OrdinalIgnoreCase)); },
            Now = () => { var v = Read(name); return v == "?" ? I18n.T("관리자 권한 필요") : v == null ? I18n.T("설정 없음 (Windows 기본)") : name + " = " + v; },
            Do = () =>
            {
                var cur = Read(name); if (cur == "?") return I18n.T("부팅 설정을 읽지 못했습니다");
                if (!Tweaks.Backup.ContainsKey(id)) { Tweaks.Backup[id] = MiniJson.O("value", cur); Tweaks.SaveBackup(); }
                return Set(name, want);
            },
            Undo = () =>
            {
                var prev = MiniJson.Str(Tweaks.Backup[id], "value");
                var e = Set(name, prev); if (e != null) return e;
                Tweaks.Backup.Remove(id); Tweaks.SaveBackup(); return null;
            },
        };
    }

    /// <summary>서비스 시작 유형 (2 자동 · 3 수동 · 4 사용 안 함)</summary>
    public static class Svc
    {
        static string Key(string n) => @"SYSTEM\CurrentControlSet\Services\" + n;
        public static int Start(string n) { try { using (var k = Registry.LocalMachine.OpenSubKey(Key(n))) return k == null ? -1 : Convert.ToInt32(k.GetValue("Start") ?? -1); } catch { return -1; } }
        public static bool Running(string n) { try { using (var s = new ServiceController(n)) return s.Status == ServiceControllerStatus.Running; } catch { return false; } }
        public static string StartName(int s) => s == 2 ? "자동" : s == 3 ? "수동" : s == 4 ? "사용 안 함" : s < 0 ? "없음" : s.ToString();
        public static string SetStart(string n, int start)
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(Key(n), true)) { if (k == null) return null; k.SetValue("Start", start, RegistryValueKind.DWord); } return null; }
            catch (Exception ex)
            {
                string mode = start == 2 ? "auto" : start == 3 ? "demand" : "disabled";
                return Kit.Run("sc.exe", "config \"" + n + "\" start= " + mode, out _, 20000) == 0 ? null : ex.Message;
            }
        }
        public static void Stop(string n) { try { using (var s = new ServiceController(n)) if (s.Status != ServiceControllerStatus.Stopped && s.CanStop) { s.Stop(); s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60)); } } catch (Exception ex) { Kit.Log("서비스 멈춤 실패 " + n + ": " + ex.Message); } }
        /// <summary>서비스 시작 (멈추는 중이면 다 멈출 때까지 기다린 뒤). null = 성공</summary>
        public static string Run(string n)
        {
            try
            {
                using (var s = new ServiceController(n))
                {
                    if (s.Status == ServiceControllerStatus.StopPending) s.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60));
                    s.Refresh();
                    if (s.Status == ServiceControllerStatus.Running) return null;
                    if (s.Status != ServiceControllerStatus.StartPending) s.Start();
                    s.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(60));
                    return null;
                }
            }
            catch (Exception ex) { Kit.Log("서비스 시작 실패 " + n + ": " + ex.GetBaseException().Message); return ex.GetBaseException().Message; }
        }

        public static Tweak Tweak(string id, string[] names, string title, string desc, bool rec, bool unsure, Risk risk, string note = null) => new Tweak
        {
            Id = id, Cat = "system", Admin = true, Rec = rec, Unsure = unsure, Risk = risk, Name = title, Desc = desc, Note = note, Want = "사용 안 함 · 멈춤", OpenTarget = "services.msc",
            Has = () => names.Any(n => Start(n) >= 0),
            On = () => names.Where(n => Start(n) >= 0).All(n => Start(n) == 4),
            Now = () => string.Join(" · ", names.Where(n => Start(n) >= 0).Select(n => n + ": " + I18n.T(StartName(Start(n))) + (Running(n) ? I18n.T(" (실행 중)") : ""))),
            Do = () =>
            {
                if (!Tweaks.Backup.ContainsKey(id)) { Tweaks.Backup[id] = MiniJson.O(names.Where(n => Start(n) >= 0).SelectMany(n => new object[] { n, (double)Start(n) }).ToArray()); Tweaks.SaveBackup(); }
                foreach (var n in names.Where(n => Start(n) >= 0)) { var e = SetStart(n, 4); if (e != null) return n + ": " + e; Stop(n); }
                return null;
            },
            Undo = () =>
            {
                var d = MiniJson.Obj(Tweaks.Backup[id]);
                var warn = new List<string>();
                foreach (var kv in d) { var e = SetStart(kv.Key, (int)(double)kv.Value); if (e != null) return kv.Key + ": " + e; if ((int)(double)kv.Value == 2 && Run(kv.Key) is string re) warn.Add(kv.Key + ": " + re); }
                Tweaks.Backup.Remove(id); Tweaks.SaveBackup();
                return warn.Count == 0 ? null : I18n.T("시작 유형은 되돌렸지만 서비스를 시작하지 못했습니다 (다시 시작하면 자동으로 켜짐)") + " — " + string.Join("; ", warn);
            },
        };
    }

    /// <summary>IP 가 있는 네트워크 어댑터의 Tcpip 인터페이스 키</summary>
    static class Net
    {
        const string Root = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        public static List<string> Interfaces()
        {
            var res = new List<string>();
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var root = b.OpenSubKey(Root))
                    foreach (var n in root?.GetSubKeyNames() ?? new string[0])
                        using (var k = root.OpenSubKey(n))
                        {
                            string dhcp = k?.GetValue("DhcpIPAddress") as string;
                            var ips = k?.GetValue("IPAddress") as string[];
                            bool has = !string.IsNullOrEmpty(dhcp) && dhcp != "0.0.0.0" || ips != null && ips.Any(x => !string.IsNullOrEmpty(x) && x != "0.0.0.0");
                            if (has) res.Add(Root + "\\" + n);
                        }
            }
            catch { }
            return res;
        }
    }

    /// <summary>UAC 단계 (읽기 전용 표시)</summary>
    static class Uac
    {
        public static readonly string[] Names = { "항상 알림", "앱이 바꿀 때만 알림 (기본)", "앱이 바꿀 때만 알림 (화면 어둡게 안 함)", "알리지 않음", "UAC 꺼짐" };
        public static int Level
        {
            get
            {
                int G(string n, int d) { try { return Convert.ToInt32(Reg.Read(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", n) ?? d); } catch { return d; } }
                if (G("EnableLUA", 1) == 0) return 4;
                int c = G("ConsentPromptBehaviorAdmin", 5), s = G("PromptOnSecureDesktop", 1);
                return c == 2 ? 0 : c == 0 ? 3 : s == 0 ? 2 : 1;
            }
        }
    }

    /// <summary>VBS · 메모리 무결성 실행 상태 (WMI, 30초 캐시)</summary>
    static class DevGuard
    {
        static DateTime _at; static bool _vbs, _hvci;
        static void Load()
        {
            if ((DateTime.Now - _at).TotalSeconds < 30) return;
            _at = DateTime.Now; _vbs = _hvci = false;
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus, SecurityServicesRunning FROM Win32_DeviceGuard"))
                    foreach (ManagementObject o in s.Get())
                    {
                        _vbs = Convert.ToInt32(o["VirtualizationBasedSecurityStatus"] ?? 0) == 2;
                        if (o["SecurityServicesRunning"] is Array a) foreach (var x in a) if (Convert.ToInt32(x) == 2) _hvci = true;
                    }
            }
            catch (Exception ex) { Kit.Log("DeviceGuard 읽기 실패: " + ex.Message); }
        }
        public static bool VbsRunning { get { Load(); return _vbs; } }
        public static bool HvciRunning { get { Load(); return _hvci; } }
    }
}
