// 프로세스 CPU 우선순위 · 선호도(코어) + 게임 프로필: 게임이 실행되면 우선순위 · 코어 · 전원 · 메모리 정리를 자동 적용, 끝나면 되돌림.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NowKit;

namespace GOptiNow
{
    public static class Cpu
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern uint GetPriorityClass(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool SetPriorityClass(IntPtr h, uint c);
        [DllImport("kernel32.dll")] static extern bool GetProcessAffinityMask(IntPtr h, out UIntPtr proc, out UIntPtr sys);
        [DllImport("kernel32.dll")] static extern bool SetProcessAffinityMask(IntPtr h, UIntPtr mask);
        const uint QUERY_LIMITED = 0x1000, QUERY = 0x0400, SET_INFO = 0x0200;

        public static readonly string[] Ids = { "high", "abovenormal", "normal", "belownormal", "idle" };
        public static readonly string[] Names = { "높음", "보통 초과", "보통", "보통 미만", "낮음" };
        static readonly uint[] Classes = { 0x80, 0x8000, 0x20, 0x4000, 0x40 };
        /// <summary>IFEO PerfOptions CpuPriorityClass 값</summary>
        static readonly int[] Ifeo = { 3, 6, 2, 5, 1 };
        public static string Name(string id) { int i = Array.IndexOf(Ids, id); return i < 0 ? (id == "realtime" ? "실시간" : "?") : Names[i]; }

        public static string Priority(int pid)
        {
            var h = OpenProcess(QUERY_LIMITED, false, pid); if (h == IntPtr.Zero) return null;
            try { uint c = GetPriorityClass(h); int i = Array.IndexOf(Classes, c); return i >= 0 ? Ids[i] : c == 0x100 ? "realtime" : null; }
            finally { CloseHandle(h); }
        }
        public static bool SetPriority(int pid, string id)
        {
            int i = Array.IndexOf(Ids, id); if (i < 0) return false;
            var h = OpenProcess(SET_INFO, false, pid); if (h == IntPtr.Zero) return false;
            try { return SetPriorityClass(h, Classes[i]); } finally { CloseHandle(h); }
        }
        public static long Affinity(int pid)
        {
            var h = OpenProcess(QUERY_LIMITED, false, pid);
            if (h == IntPtr.Zero) h = OpenProcess(QUERY, false, pid);
            if (h == IntPtr.Zero) return 0;
            try { return GetProcessAffinityMask(h, out var p, out _) ? (long)p.ToUInt64() : 0; } finally { CloseHandle(h); }
        }
        public static bool SetAffinity(int pid, long mask)
        {
            mask &= AllMask; if (mask == 0) return false;
            var h = OpenProcess(SET_INFO | QUERY_LIMITED, false, pid); if (h == IntPtr.Zero) return false;
            try { return SetProcessAffinityMask(h, new UIntPtr((ulong)mask)); } finally { CloseHandle(h); }
        }
        public static int Count => Math.Min(64, Environment.ProcessorCount);
        public static long AllMask => Count >= 64 ? -1L : (1L << Count) - 1;
        /// <summary>"모든 코어 (16)" · "15 / 16 (1-15)"</summary>
        public static string MaskText(long m)
        {
            if (m == 0) return "—";
            if ((m & AllMask) == AllMask) return I18n.F("모든 코어 ({0})", Count);
            var on = Enumerable.Range(0, Count).Where(i => (m >> i & 1) != 0).ToList();
            var parts = new List<string>();
            for (int i = 0; i < on.Count;)
            {
                int j = i; while (j + 1 < on.Count && on[j + 1] == on[j] + 1) j++;
                parts.Add(i == j ? on[i].ToString() : on[i] + "-" + on[j]); i = j + 1;
            }
            return on.Count + " / " + Count + " (" + string.Join(",", parts) + ")";
        }
        public static long ParseMask(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s == "" || s == "all") return AllMask;
            if (s == "no0") return AllMask & ~1L;
            if (s.StartsWith("0x")) return Convert.ToInt64(s.Substring(2), 16);
            long m = 0;
            foreach (var p in s.Split(','))
            {
                var r = p.Split('-');
                int a = int.Parse(r[0]), b = r.Length > 1 ? int.Parse(r[1]) : a;
                for (int i = a; i <= b && i < 64; i++) m |= 1L << i;
            }
            return m;
        }

        // ── IFEO: GOptiNow 가 꺼져 있어도 Windows 가 그 exe 를 이 우선순위로 시작 ──
        static string IfeoKey(string exe) => @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + exe + @"\PerfOptions";
        public static string IfeoGet(string exe) { var v = Reg.Read(RegistryHive.LocalMachine, IfeoKey(exe), "CpuPriorityClass"); if (!(v is int c)) return null; int i = Array.IndexOf(Ifeo, c); return i < 0 ? null : Ids[i]; }
        public static string IfeoSet(string exe, string id)
        {
            try
            {
                int i = Array.IndexOf(Ids, id);
                if (i < 0 || id == "normal") Reg.Write(RegistryHive.LocalMachine, IfeoKey(exe), "CpuPriorityClass", null, RegistryValueKind.DWord);
                else Reg.Write(RegistryHive.LocalMachine, IfeoKey(exe), "CpuPriorityClass", Ifeo[i], RegistryValueKind.DWord);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }

    public sealed class Profile
    {
        public string Exe;           // game.exe
        public string Prio = "high"; // "" = 그대로
        public long Affinity;        // 0 = 그대로
        public bool Power = true, Clean = true, Ifeo;
        public bool Calm;            // 게임 중 뒤에 있는 앱 우선순위 낮추기
        public bool Gpu, NoFso;      // Windows 그래픽 설정: 고성능 GPU · 전체 화면 최적화 끄기 (Path 필요)
        public string Path;          // 실행 파일 전체 경로 (찾아보기 · 게임이 처음 실행될 때 채움)
        public bool NeedsPath => (Gpu || NoFso) && string.IsNullOrEmpty(Path);
        public override string ToString() => string.Join("\t", Exe, Prio, Affinity.ToString(), Power ? "1" : "0", Clean ? "1" : "0", Ifeo ? "1" : "0", Calm ? "1" : "0", Gpu ? "1" : "0", NoFso ? "1" : "0", Path ?? "");
        public static Profile Parse(string l)
        {
            var c = l.Split('\t');
            if (c.Length < 6 || c[0] == "") return null;
            return new Profile { Exe = c[0], Prio = c[1], Affinity = long.TryParse(c[2], out var a) ? a : 0, Power = c[3] == "1", Clean = c[4] == "1", Ifeo = c[5] == "1",
                Calm = c.Length > 6 && c[6] == "1", Gpu = c.Length > 7 && c[7] == "1", NoFso = c.Length > 8 && c[8] == "1", Path = c.Length > 9 && c[9] != "" ? c[9] : null };
        }
        public string Describe()
        {
            var p = new List<string>();
            if (Prio != "") p.Add(I18n.F("우선순위 {0}", I18n.T(Cpu.Name(Prio))));
            if (Affinity != 0) p.Add(I18n.F("코어 {0}", Cpu.MaskText(Affinity)));
            if (Power) p.Add(I18n.T("게임 중 고성능 전원"));
            if (Clean) p.Add(I18n.T("시작할 때 대기 메모리 비우기"));
            if (Ifeo) p.Add(I18n.T("Windows 에 저장(IFEO)"));
            if (Calm) p.Add(I18n.T("뒤에 있는 앱 낮추기"));
            if (Gpu) p.Add(I18n.T("고성능 GPU"));
            if (NoFso) p.Add(I18n.T("전체 화면 최적화 끔"));
            if (NeedsPath) p.Add(I18n.T("(그래픽 설정은 게임이 한 번 실행되면 적용)"));
            return p.Count == 0 ? I18n.T("바꾸는 것 없음") : string.Join(" · ", p);
        }
    }

    public static class Game
    {
        static string FilePath => Path.Combine(Kit.DataDir, "profiles.tsv");
        public static List<Profile> Profiles = Load();
        static List<Profile> Load() { try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath).Select(Profile.Parse).Where(p => p != null).ToList() : new List<Profile>(); } catch { return new List<Profile>(); } }
        public static bool NoSave;
        public static void Save() { if (NoSave) { lock (_done) _done.Clear(); return; } try { Directory.CreateDirectory(Kit.DataDir); File.WriteAllLines(FilePath, Profiles.Select(p => p.ToString())); } catch { } lock (_done) _done.Clear(); }
        public static Profile Of(string name) => Profiles.FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p.Exe), name, StringComparison.OrdinalIgnoreCase));

        /// <summary>프로필 추가 · 바꾸기 (IFEO 도 맞춤). null = 성공</summary>
        public static string Put(Profile p)
        {
            if (!p.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) p.Exe += ".exe";
            var old = Profiles.FirstOrDefault(x => string.Equals(x.Exe, p.Exe, StringComparison.OrdinalIgnoreCase));
            string err = null;
            if (p.Ifeo) err = Cpu.IfeoSet(p.Exe, p.Prio);
            else if (old != null && old.Ifeo) err = Cpu.IfeoSet(p.Exe, null);
            if (p.Path == null && old != null) p.Path = old.Path;
            if (old != null && !string.IsNullOrEmpty(old.Path) && !string.Equals(old.Path, p.Path, StringComparison.OrdinalIgnoreCase)) Gfx.Set(old.Path, false, false);
            if (!string.IsNullOrEmpty(p.Path)) { var ge = Gfx.Set(p.Path, p.Gpu, p.NoFso); if (ge != null) err = err == null ? ge : err + " / " + ge; }
            if (old != null) Profiles.Remove(old);
            Profiles.Add(p); Save();
            return err;
        }
        public static bool Remove(string exe)
        {
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
            var p = Profiles.FirstOrDefault(x => string.Equals(x.Exe, exe, StringComparison.OrdinalIgnoreCase));
            if (p == null) return false;
            if (p.Ifeo) Cpu.IfeoSet(p.Exe, null);
            if (!string.IsNullOrEmpty(p.Path)) Gfx.Set(p.Path, false, false);
            Profiles.Remove(p); Save();
            return true;
        }

        static readonly HashSet<string> _done = new HashSet<string>();
        /// <summary>지금 실행 중인 프로필 게임 이름</summary>
        public static List<string> Running = new List<string>();
        public static event Action<string> Started;
        public static bool DryRun;

        /// <summary>표본마다 (백그라운드): 새로 뜬 게임에 적용, 전원 부스트 · 뒤에 있는 앱 · 게임 기록 · 실험실 관리</summary>
        public static void Tick(List<PInfo> ps)
        {
            var auto = Labs.On("autogame") && !DryRun ? Labs.DetectAuto(ps) : null;
            if (Profiles.Count == 0 && (auto == null || auto.Count == 0))
            {
                if (Running.Count > 0) Running = new List<string>();
                Sessions.EndAll(); EndBoost(); Calm.Restore(); Labs.Tick(false, ps, new HashSet<int>());
                return;
            }
            var run = new List<string>(); bool wantBoost = false, wantCalm = false;
            var gamePids = new HashSet<int>(); var mem = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); var autoNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in ps)
            {
                var pr = Of(p.Name);
                if (pr == null && auto != null && auto.Contains(p.Pid)) { pr = Labs.AutoProfile; autoNames.Add(p.Name); }
                if (pr == null) continue;
                if (!run.Contains(p.Name)) run.Add(p.Name);
                gamePids.Add(p.Pid);
                mem[p.Name] = (mem.TryGetValue(p.Name, out var m) ? m : 0) + p.PrivateWs;
                if (pr.Power) wantBoost = true;
                if (pr.Calm) wantCalm = true;
                string key = p.Pid + "@" + p.Started.Ticks + "@" + pr;
                lock (_done) { if (_done.Contains(key)) continue; _done.Add(key); }
                if (DryRun) continue;
                bool first = !Running.Contains(p.Name);
                if (pr.Prio != "" && !Cpu.SetPriority(p.Pid, pr.Prio)) Kit.Log("우선순위 실패 " + p.Name + " " + p.Pid);
                if (pr.Affinity != 0 && !Cpu.SetAffinity(p.Pid, pr.Affinity)) Kit.Log("선호도 실패 " + p.Name + " " + p.Pid);
                if (first && pr.Clean && Kit.IsAdmin) { var r = Mem.Clean(false, false, true, false, false, false); Kit.Log("게임 시작 정리 " + p.Name + " " + Kit.Size(r.Freed)); }
                if (pr != Labs.AutoProfile && pr.NeedsPath && p.Path != null)
                {
                    pr.Path = p.Path; var ge = Gfx.Set(pr.Path, pr.Gpu, pr.NoFso); Save();
                    Kit.Log("그래픽 설정 " + p.Name + " → " + (ge ?? "다음 실행부터 적용"));
                }
                if (first) { Kit.Log("게임 프로필 적용: " + p.Name); Started?.Invoke(p.Name); }
            }
            Running = run;
            if (DryRun) return;
            Sessions.Update(mem, autoNames);
            if (wantBoost) StartBoost(); else EndBoost();
            if (wantCalm) Calm.Apply(ps, gamePids); else Calm.Restore();
            Labs.Tick(run.Count > 0, ps, gamePids);
        }

        /// <summary>끝낼 때: 전원 · 뒤에 있는 앱 · 실험실 · 게임 기록을 원래대로</summary>
        public static void Shutdown()
        {
            try { EndBoost(); } catch { }
            try { Calm.Restore(); } catch { }
            try { Labs.EndAll(); } catch { }
            try { Sessions.EndAll(); } catch { }
        }

        // ── 게임 중 고성능 전원 (끝나면 원래대로, 앱이 갑자기 꺼졌으면 다음 실행 때 되돌림) ──
        public static void StartBoost()
        {
            if (!Kit.IsAdmin || Kit.Get("boost.prev", "") != "") return;
            var cur = Pw.Active(out _);
            if (cur == null || cur == Pw.High || cur == Pw.Ultimate) return;
            string g = Kit.Get("boost.guid", "");
            if (!(Pw.SetActive(Pw.High) || g != "" && Pw.Exists(g) && Pw.SetActive(g)))
            {
                g = Pw.Duplicate(Pw.High);
                if (g == null || !Pw.SetActive(g)) return;
                Kit.Set("boost.guid", g);
            }
            Kit.Set("boost.prev", cur);
            Kit.Log("게임 전원 부스트 시작 (이전 " + cur + ")");
        }
        public static void EndBoost()
        {
            string prev = Kit.Get("boost.prev", "");
            if (prev == "" || !Kit.IsAdmin) return;
            Pw.SetActive(prev);
            Kit.Set("boost.prev", null);
            Kit.Log("게임 전원 부스트 끝 → " + prev);
        }
    }
}
