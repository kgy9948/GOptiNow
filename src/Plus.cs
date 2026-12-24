// 1.1 에서 더한 기능: 게임 중 뒤에 있는 앱 우선순위 낮추기(Calm) · 게임별 Windows 그래픽 설정(Gfx) · 게임 기록(Sessions)
// · 설정 내보내기/가져오기(Transfer) · 실험실(Labs: 타이머 해상도 · 앱 일시 정지 · 자동 게임 감지 · 게임 중 대기 메모리 관리).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using NowKit;

namespace GOptiNow
{
    /// <summary>게임 중 뒤에 있는 앱을 '보통 미만' 으로 (게임이 끝나면 우리가 낮춘 것만 '보통' 으로 되돌림)</summary>
    public static class Calm
    {
        /// <summary>낮추지 않는 앱: Windows 핵심 · 화면 · 소리 · 입력 · 음성 채팅 · 녹화 · 오버레이</summary>
        public static readonly HashSet<string> Keep = new HashSet<string>(new[]
        {
            "system", "registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "svchost", "fontdrvhost", "dwm", "memory compression",
            "explorer", "sihost", "ctfmon", "textinputhost", "shellexperiencehost", "startmenuexperiencehost", "searchhost", "searchapp", "runtimebroker",
            "applicationframehost", "audiodg", "taskmgr", "conhost", "dllhost", "lockapp", "securityhealthsystray",
            "gamesup", "goptinow", "nowdock", "launchernow",
            "discord", "teamspeak", "ts3client_win64", "ts3client_win32", "mumble", "obs64", "obs32", "rtss", "msiafterburner", "nvcontainer", "nvidia share", "steam",
        }, StringComparer.OrdinalIgnoreCase);

        static readonly Dictionary<int, DateTime> _seen = new Dictionary<int, DateTime>();     // 이번 게임 동안 이미 본 프로세스
        static readonly Dictionary<int, DateTime> _lowered = new Dictionary<int, DateTime>();  // 우리가 낮춘 프로세스
        public static int LoweredCount { get { lock (_lowered) return _lowered.Count; } }

        /// <summary>새로 본 프로세스 중 '보통' 인 것만 낮춤. 낮춘 개수</summary>
        public static int Apply(IEnumerable<PInfo> ps, HashSet<int> gamePids)
        {
            int me = Process.GetCurrentProcess().Id, n = 0;
            lock (_lowered)
                foreach (var p in ps)
                {
                    if (p.Pid == me || p.Pid <= 4 || p.Session == 0 || gamePids.Contains(p.Pid) || Keep.Contains(p.Name) || Game.Of(p.Name) != null) continue;
                    if (_seen.TryGetValue(p.Pid, out var st) && st == p.Started) continue;
                    _seen[p.Pid] = p.Started;
                    if (Cpu.Priority(p.Pid) != "normal") continue;
                    if (Cpu.SetPriority(p.Pid, "belownormal")) { _lowered[p.Pid] = p.Started; n++; }
                }
            if (n > 0) Kit.Log("게임 중 뒤에 있는 앱 " + n + "개 우선순위 낮춤");
            return n;
        }

        /// <summary>우리가 낮춘 것 중 아직 '보통 미만' 인 것만 '보통' 으로</summary>
        public static int Restore()
        {
            int n = 0;
            lock (_lowered)
            {
                _seen.Clear();
                if (_lowered.Count == 0) return 0;
                var alive = Monitor.Processes?.ToDictionary(p => p.Pid, p => p.Started) ?? new Dictionary<int, DateTime>();
                foreach (var kv in _lowered)
                {
                    if (alive.Count > 0 && (!alive.TryGetValue(kv.Key, out var st) || st != kv.Value)) continue;   // 끝났거나 다른 프로세스가 그 PID 를 씀
                    if (Cpu.Priority(kv.Key) == "belownormal" && Cpu.SetPriority(kv.Key, "normal")) n++;
                }
                _lowered.Clear();
            }
            if (n > 0) Kit.Log("뒤에 있는 앱 " + n + "개 우선순위 되돌림");
            return n;
        }
    }

    /// <summary>게임별 Windows 그래픽 설정 (내 계정 레지스트리): 고성능 GPU · 전체 화면 최적화 끄기. 바꾸기 전 값을 gfx.tsv 에 두고 정확히 되돌림</summary>
    public static class Gfx
    {
        const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        const string LayKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        public const string FsoFlag = "DISABLEDXMAXIMIZEDWINDOWEDMODE";
        const string None = "\u0001";
        static string BackupPath => Path.Combine(Kit.DataDir, "gfx.tsv");

        static Dictionary<string, string> LoadBackup()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try { if (File.Exists(BackupPath)) foreach (var l in File.ReadAllLines(BackupPath, Encoding.UTF8)) { var c = l.Split('\t'); if (c.Length >= 3) d[c[0] + "\t" + c[1]] = c[2]; } } catch { }
            return d;
        }
        static void SaveBackup(Dictionary<string, string> d) { try { File.WriteAllLines(BackupPath, d.Select(kv => kv.Key + "\t" + kv.Value), new UTF8Encoding(false)); } catch { } }

        static string Read(string key, string path) => Reg.Read(RegistryHive.CurrentUser, key, path) as string;

        /// <summary>"GpuPreference=1;SwapEffectUpgradeEnable=1;" 에서 GpuPreference 만 바꾸거나 뺌</summary>
        public static string WithGpu(string cur, bool on)
        {
            var parts = (cur ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(x => !x.Trim().StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase)).ToList();
            if (on) parts.Insert(0, "GpuPreference=2");
            return parts.Count == 0 ? null : string.Join(";", parts) + ";";
        }
        /// <summary>"~ HIGHDPIAWARE" 에 플래그를 넣거나 뺌 (남는 것이 없으면 null)</summary>
        public static string WithFlag(string cur, string flag, bool on)
        {
            var parts = (cur ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(x => x != "~" && !x.Equals(flag, StringComparison.OrdinalIgnoreCase)).ToList();
            if (on) parts.Add(flag);
            return parts.Count == 0 ? null : "~ " + string.Join(" ", parts);
        }

        public static bool GpuOn(string path) => !string.IsNullOrEmpty(path) && (Read(GpuKey, path) ?? "").IndexOf("GpuPreference=2", StringComparison.OrdinalIgnoreCase) >= 0;
        public static bool FsoOff(string path) => !string.IsNullOrEmpty(path) && (Read(LayKey, path) ?? "").Split(' ').Contains(FsoFlag, StringComparer.OrdinalIgnoreCase);

        /// <summary>프로필 설정대로 맞춤 (on=false 면 원래 값으로). null = 성공</summary>
        public static string Set(string path, bool gpu, bool fso)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                var bk = LoadBackup();
                foreach (var (kind, key, want) in new[] { ("gpu", GpuKey, gpu), ("fso", LayKey, fso) })
                {
                    string id = path + "\t" + kind, cur = Read(key, path);
                    if (want)
                    {
                        if (!bk.ContainsKey(id)) bk[id] = cur ?? None;
                        string v = kind == "gpu" ? WithGpu(cur, true) : WithFlag(cur, FsoFlag, true);
                        if (v != cur) Reg.Write(RegistryHive.CurrentUser, key, path, v, RegistryValueKind.String);
                    }
                    else if (bk.TryGetValue(id, out var prev))
                    {
                        Reg.Write(RegistryHive.CurrentUser, key, path, prev == None ? null : prev, RegistryValueKind.String);
                        bk.Remove(id);
                    }
                }
                SaveBackup(bk);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }

    /// <summary>게임 기록: 프로필 게임(과 자동 감지 게임)이 언제 · 얼마나 실행됐고 메모리를 얼마나 썼는지</summary>
    public sealed class Session
    {
        public string Name; public DateTime Start, End; public long Peak; public bool Auto;
        public TimeSpan Length => End - Start;
        public override string ToString() => string.Join("\t", Name, Start.ToString("o"), End.ToString("o"), Peak.ToString(), Auto ? "1" : "0");
        public static Session Parse(string l)
        {
            var c = l.Split('\t'); if (c.Length < 4) return null;
            if (!DateTime.TryParse(c[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out var a) || !DateTime.TryParse(c[2], null, System.Globalization.DateTimeStyles.RoundtripKind, out var b)) return null;
            return new Session { Name = c[0], Start = a, End = b, Peak = long.TryParse(c[3], out var p) ? p : 0, Auto = c.Length > 4 && c[4] == "1" };
        }
    }

    public static class Sessions
    {
        static string FilePath => Path.Combine(Kit.DataDir, "sessions.tsv");
        public const int Keep = 300;
        /// <summary>이보다 짧으면 남기지 않음 (런처가 잠깐 띄운 것 등)</summary>
        public static int MinSeconds = 30;
        public static bool NoSave;
        static readonly Dictionary<string, Session> _active = new Dictionary<string, Session>(StringComparer.OrdinalIgnoreCase);
        static List<Session> _done;

        public static List<Session> Recent
        {
            get
            {
                lock (_active)
                {
                    if (_done == null) { try { _done = File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).Select(Session.Parse).Where(s => s != null).ToList() : new List<Session>(); } catch { _done = new List<Session>(); } }
                    return _done.ToList();
                }
            }
        }
        public static List<Session> Active { get { lock (_active) return _active.Values.ToList(); } }

        /// <summary>표본마다: 실행 중 게임(이름 → 그 이름 프로세스들의 메모리 합)</summary>
        public static void Update(Dictionary<string, long> running, HashSet<string> auto)
        {
            var now = DateTime.Now; var ended = new List<Session>();
            lock (_active)
            {
                foreach (var kv in running)
                {
                    if (!_active.TryGetValue(kv.Key, out var s)) _active[kv.Key] = s = new Session { Name = kv.Key, Start = now, Auto = auto != null && auto.Contains(kv.Key) };
                    s.End = now; s.Peak = Math.Max(s.Peak, kv.Value);
                }
                foreach (var k in _active.Keys.Where(k => !running.ContainsKey(k)).ToList()) { var s = _active[k]; s.End = now; _active.Remove(k); ended.Add(s); }
            }
            foreach (var s in ended) Add(s);
        }
        public static void EndAll() => Update(new Dictionary<string, long>(), null);

        static void Add(Session s)
        {
            if (s.Length.TotalSeconds < MinSeconds) return;
            Kit.Log("게임 기록: " + s.Name + " " + Math.Round(s.Length.TotalMinutes) + "분");
            var all = Recent; all.Add(s);
            if (all.Count > Keep) all = all.Skip(all.Count - Keep).ToList();
            lock (_active) _done = all;
            if (NoSave) return;
            try { File.WriteAllLines(FilePath, all.Select(x => x.ToString()), new UTF8Encoding(false)); } catch { }
        }
        /// <summary>DevShot 용 예시</summary>
        public static void Seed(IEnumerable<Session> xs) { NoSave = true; lock (_active) _done = xs.ToList(); }
        public static void Clear() { lock (_active) _done = new List<Session>(); if (!NoSave) try { File.Delete(FilePath); } catch { } }

        public static string Dur(TimeSpan t) => t.TotalMinutes < 1 ? I18n.T("1분 미만") : t.TotalHours >= 1 ? I18n.F("{0}시간 {1}분", (int)t.TotalHours, t.Minutes) : I18n.F("{0}분", (int)t.TotalMinutes);
    }

    /// <summary>설정 내보내기 · 가져오기 (게임 프로필 · 메모리 제한 규칙 · 프리셋 · 경고 · 알림 영역). 실험실 설정은 옮기지 않음</summary>
    public static class Transfer
    {
        static readonly string[] Keys = { "preset", "alert.on", "alert.percent", "tray" };

        public static string Export(string file)
        {
            var set = new Dictionary<string, object>();
            foreach (var k in Keys) { var v = Kit.GetRaw(k); if (v != null) set[k] = v; }
            var o = MiniJson.O("app", "GameSup", "version", Kit.Version, "exported", DateTime.Now.ToString("o"),
                "profiles", Game.Profiles.Select(p => (object)p.ToString()).ToList(),
                "rules", Procs.Rules.Select(r => (object)r.ToString()).ToList(),
                "settings", set);
            File.WriteAllText(file, MiniJson.Write(o), new UTF8Encoding(false));
            return file;
        }

        public sealed class Bundle { public List<Profile> Profiles = new List<Profile>(); public List<Rule> Rules = new List<Rule>(); public Dictionary<string, object> Settings = new Dictionary<string, object>(); }

        public static Bundle Read(string file)
        {
            var o = MiniJson.Parse(File.ReadAllText(file, Encoding.UTF8));
            if (MiniJson.Str(o, "app") != "GameSup" && MiniJson.Str(o, "app") != "GOptiNow") throw new InvalidDataException(I18n.T("GameSup 에서 내보낸 파일이 아닙니다."));
            var b = new Bundle();
            foreach (var x in MiniJson.Arr(MiniJson.Get(o, "profiles")) ?? new List<object>()) { var p = Profile.Parse(x as string ?? ""); if (p != null) b.Profiles.Add(p); }
            foreach (var x in MiniJson.Arr(MiniJson.Get(o, "rules")) ?? new List<object>()) { var r = Rule.Parse(x as string ?? ""); if (r != null) b.Rules.Add(r); }
            var s = MiniJson.Obj(MiniJson.Get(o, "settings"));
            if (s != null) foreach (var k in Keys) if (s.TryGetValue(k, out var v) && v != null) b.Settings[k] = v;
            return b;
        }

        /// <summary>합치기: 같은 exe 의 프로필 · 규칙은 바꾸고 나머지는 그대로. 오류 목록</summary>
        public static List<string> Apply(Bundle b)
        {
            var errs = new List<string>();
            foreach (var p in b.Profiles)
            {
                if (p.Path != null && !File.Exists(p.Path)) p.Path = null;   // 다른 PC 경로 → 게임이 실행될 때 다시 찾음
                if (p.Ifeo && !Kit.IsAdmin) p.Ifeo = false;
                var e = Game.Put(p); if (e != null) errs.Add(p.Exe + ": " + e);
            }
            foreach (var r in b.Rules) { Procs.Rules.RemoveAll(x => string.Equals(x.Exe, r.Exe, StringComparison.OrdinalIgnoreCase)); Procs.Rules.Add(r); }
            if (b.Rules.Count > 0) Procs.SaveRules();
            foreach (var kv in b.Settings) Kit.Set(kv.Key, kv.Value);
            return errs;
        }
    }

    /// <summary>실험실: 기본 꺼짐. 꺼져 있으면 아무것도 하지 않음</summary>
    public static partial class Labs
    {
        public static readonly string[] Ids = { "timer", "suspend", "autogame", "islc", "ecoqos", "epp", "globaltimer", "tdr" };
        public static bool On(string id) => Kit.GetBool("lab." + id, false);
        /// <summary>켜기 · 끄기. null = 성공, 아니면 오류 (시스템 튜닝은 관리자 · 백업이 필요)</summary>
        public static string Set(string id, bool on)
        {
            var sr = SysReg(id);
            if (sr != null) return on ? RegOn(sr) : RegOff(sr);
            if (!on && id == "epp") { var e = EppOff(); if (e != null) return e; }
            Kit.Set("lab." + id, on ? (object)true : null);
            if (!on) { if (id == "timer") TimerOff(); if (id == "suspend") ResumeAll(); if (id == "autogame") lock (_auto) _auto.Clear(); if (id == "ecoqos") EcoOff(); }
            return null;
        }
        public static string Name(string id) => id == "timer" ? "🧪 게임 중 타이머 해상도 0.5ms" : id == "suspend" ? "🧪 게임 중 고른 앱 일시 정지" : id == "autogame" ? "🧪 전체 화면 게임 자동 감지" : id == "islc" ? "🧪 게임 중 대기 메모리 자동 관리" : Name2(id);
        public static string Desc(string id) => !Old(id) ? Desc2(id) : id == "timer" ? "게임이 실행되는 동안 Windows 타이머를 0.5ms 로 요청해 프레임 간격을 고르게 하려 합니다. Windows 11 에서는 효과가 적을 수 있고 전력을 더 씁니다."
            : id == "suspend" ? "게임이 실행되는 동안 아래 목록의 앱을 멈춰 두었다가 게임이 끝나면 다시 움직입니다. 멈춘 앱은 응답하지 않으며, 네트워크 연결이 끊길 수 있습니다."
            : id == "autogame" ? "프로필이 없어도 앞에 있는 전체 화면 앱을 게임으로 보고 우선순위 '보통 초과' · 게임 중 고성능 전원을 적용합니다. 브라우저 · 동영상 플레이어 등은 뺍니다."
            : "게임 중 대기 메모리가 1GB 넘게 쌓이고 여유 메모리가 1GB 아래면 대기 메모리를 비웁니다 (30초에 한 번까지, 관리자). 끊김이 줄 수도, 늘 수도 있습니다.";

        // ── 진입점 ──
        public static void Tick(bool gaming, List<PInfo> ps, HashSet<int> gamePids)
        {
            try
            {
                if (gaming && On("timer")) TimerOn(); else TimerOff();
                if (gaming && On("suspend")) SuspendFor(ps, gamePids); else ResumeAll();
                if (gaming && On("islc")) IslcTick(Monitor.Status);
                if (gaming && On("ecoqos")) EcoFor(gamePids); else EcoOff();
                if (gaming && On("epp")) EppOn(); else EppOff();
            }
            catch (Exception ex) { Kit.Log("실험실 오류: " + ex.Message); }
        }
        public static void EndAll() { TimerOff(); ResumeAll(); try { EcoOff(); } catch { } try { EppOff(); } catch { } }

        // ── 타이머 해상도 (100ns 단위) ──
        [DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint want, bool set, out uint cur);
        [DllImport("ntdll.dll")] static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint cur);
        static bool _timer;
        public static bool TimerActive => _timer;
        public static void TimerOn()
        {
            if (_timer) return;
            NtQueryTimerResolution(out _, out uint finest, out _);
            if (NtSetTimerResolution(Math.Max(finest, 5000u), true, out uint cur) == 0) { _timer = true; Kit.Log("타이머 해상도 요청 → " + cur / 10000.0 + "ms"); }
        }
        public static void TimerOff() { if (!_timer) return; NtSetTimerResolution(0, false, out _); _timer = false; Kit.Log("타이머 해상도 요청 해제"); }
        /// <summary>지금 Windows 타이머 해상도 (ms)</summary>
        public static double TimerMs() { return NtQueryTimerResolution(out _, out _, out uint cur) == 0 ? cur / 10000.0 : -1; }

        // ── 앱 일시 정지 ──
        [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr h);
        [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        const uint SUSPEND_RESUME = 0x0800;
        static readonly HashSet<string> Never = new HashSet<string>(Calm.Keep.Where(x => x != "discord" && x != "steam" && x != "obs64" && x != "obs32"), StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<int, DateTime> _susp = new Dictionary<int, DateTime>();
        public static string SuspendList { get => Kit.Get("lab.suspend.list", ""); set => Kit.Set("lab.suspend.list", string.IsNullOrWhiteSpace(value) ? null : value.Trim()); }
        public static HashSet<string> SuspendNames => new HashSet<string>((SuspendList).Split(new[] { ',', ';', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Select(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x.Substring(0, x.Length - 4) : x).Where(x => x != "" && !Never.Contains(x)), StringComparer.OrdinalIgnoreCase);
        public static int SuspendedCount { get { lock (_susp) return _susp.Count; } }

        static bool Call(int pid, bool suspend)
        {
            var h = OpenProcess(SUSPEND_RESUME, false, pid); if (h == IntPtr.Zero) return false;
            try { return (suspend ? NtSuspendProcess(h) : NtResumeProcess(h)) == 0; } finally { CloseHandle(h); }
        }
        public static bool Suspend(int pid) => Call(pid, true);
        public static bool Resume(int pid) => Call(pid, false);

        static void SaveSusp() => Kit.Set("lab.suspend.pids", _susp.Count == 0 ? null : string.Join(",", _susp.Select(kv => kv.Key + ":" + kv.Value.Ticks)));

        public static int SuspendFor(IEnumerable<PInfo> ps, HashSet<int> gamePids, HashSet<string> names = null)
        {
            names = names ?? SuspendNames; if (names.Count == 0) return 0;
            int me = Process.GetCurrentProcess().Id, n = 0;
            lock (_susp)
            {
                foreach (var p in ps)
                {
                    if (p.Pid == me || p.Pid <= 4 || p.Session == 0 || gamePids.Contains(p.Pid) || !names.Contains(p.Name) || _susp.ContainsKey(p.Pid)) continue;
                    if (Suspend(p.Pid)) { _susp[p.Pid] = p.Started; n++; Kit.Log("일시 정지: " + p.Name + " (" + p.Pid + ")"); }
                }
                if (n > 0) SaveSusp();
            }
            return n;
        }
        public static int ResumeAll()
        {
            int n = 0;
            lock (_susp)
            {
                if (_susp.Count == 0) return 0;
                foreach (var pid in _susp.Keys) if (Resume(pid)) n++;
                _susp.Clear(); SaveSusp();
            }
            Kit.Log("일시 정지 풀기: " + n + "개");
            return n;
        }
        /// <summary>지난번에 GOptiNow 가 갑자기 꺼져 멈춘 채 남은 앱을 다시 움직임 (PID 와 시작 시각이 같을 때만)</summary>
        public static int ResumeLeftovers()
        {
            string s = Kit.Get("lab.suspend.pids", ""); if (s == "") return 0;
            int n = 0;
            var alive = Procs.Snapshot().ToDictionary(p => p.Pid, p => p.Started);
            foreach (var part in s.Split(','))
            {
                var c = part.Split(':');
                if (c.Length == 2 && int.TryParse(c[0], out var pid) && long.TryParse(c[1], out var t) && alive.TryGetValue(pid, out var st) && st.Ticks == t && Resume(pid)) n++;
            }
            Kit.Set("lab.suspend.pids", null);
            if (n > 0) Kit.Log("남아 있던 일시 정지 " + n + "개 풀기");
            return n;
        }

        // ── 전체 화면 게임 자동 감지 ──
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        public static readonly HashSet<string> NotGames = new HashSet<string>(new[]
        {
            "explorer", "chrome", "msedge", "firefox", "whale", "opera", "brave", "vivaldi", "iexplore", "msedgewebview2",
            "vlc", "potplayermini64", "potplayermini", "potplayer", "mpc-hc64", "mpc-hc", "mpc-be64", "mpc-be", "wmplayer", "video.ui", "microsoft.media.player", "mpv", "kmplayer", "gomplayer",
            "applicationframehost", "powerpnt", "acrord32", "acrobat", "obs64", "gamesup", "goptinow", "lockapp", "searchhost", "shellexperiencehost", "textinputhost", "startmenuexperiencehost",
            "dwm", "mstsc", "vmconnect", "vmware", "virtualboxvm", "zoom", "teams", "ms-teams", "discord", "steamwebhelper", "code", "windowsterminal", "farhand", "remotenow", "devenv", "unity", "blender",
        }, StringComparer.OrdinalIgnoreCase);

        /// <summary>창이 자기 모니터를 꽉 채우는지 (전체 화면 · 테두리 없는 창)</summary>
        public static bool IsFullscreen(IntPtr h)
        {
            if (h == IntPtr.Zero || !GetWindowRect(h, out var r)) return false;
            var sb = new StringBuilder(64); GetClassName(h, sb, 64);
            string cls = sb.ToString(); if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (!GetMonitorInfo(MonitorFromWindow(h, 2 /*NEAREST*/), ref mi)) return false;
            return r.L <= mi.rcMonitor.L && r.T <= mi.rcMonitor.T && r.R >= mi.rcMonitor.R && r.B >= mi.rcMonitor.B;
        }
        public static readonly Profile AutoProfile = new Profile { Exe = "(auto)", Prio = "abovenormal", Power = true, Clean = false };
        static readonly Dictionary<int, DateTime> _auto = new Dictionary<int, DateTime>();
        /// <summary>자동 감지된 게임 PID (살아 있는 동안 유지)</summary>
        public static HashSet<int> DetectAuto(List<PInfo> ps)
        {
            lock (_auto)
            {
                var alive = ps.ToDictionary(p => p.Pid);
                foreach (var k in _auto.Keys.Where(k => !alive.TryGetValue(k, out var p) || p.Started != _auto[k]).ToList()) _auto.Remove(k);
                var h = GetForegroundWindow();
                GetWindowThreadProcessId(h, out int pid);
                if (pid > 4 && pid != Process.GetCurrentProcess().Id && !_auto.ContainsKey(pid) && alive.TryGetValue(pid, out var fp) && fp.Session > 0
                    && !NotGames.Contains(fp.Name) && Game.Of(fp.Name) == null && IsFullscreen(h))
                {
                    _auto[pid] = fp.Started; Kit.Log("전체 화면 게임 자동 감지: " + fp.Name);
                }
                return new HashSet<int>(_auto.Keys);
            }
        }

        // ── 게임 중 대기 메모리 관리 ──
        static DateTime _islcLast = DateTime.MinValue;
        public static bool IslcShould(MemStatus s) => s != null && s.Standby >= 1L << 30 && s.Free >= 0 && s.Free < 1L << 30;
        static void IslcTick(MemStatus s)
        {
            if (!Kit.IsAdmin || (DateTime.Now - _islcLast).TotalSeconds < 30 || !IslcShould(s)) return;
            _islcLast = DateTime.Now;
            bool ok = Mem.Command(Mem.PurgeStandby);
            Kit.Log("게임 중 대기 메모리 비우기 (대기 " + Kit.Size(s.Standby) + ", 여유 " + Kit.Size(s.Free) + "): " + (ok ? "OK" : "실패"));
        }
    }
}
