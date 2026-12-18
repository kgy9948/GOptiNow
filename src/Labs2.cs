// 1.2 실험실 2차: 게임을 효율 모드에서 빼기(EcoQoS) · 게임 중 CPU 에너지 성능 0(EPP) ·
// 전역 타이머 해상도 요청(GlobalTimerResolutionRequests) · GPU 응답 대기 늘리기(TdrDelay).
// 시스템을 건드리는 것(epp · globaltimer · tdr)은 켤 때 경고 · 바꾸기 전 원래 값 백업(lab.bak.<id>) · 끄면 정확히 복원.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using NowKit;

namespace GOptiNow
{
    /// <summary>실험실의 레지스트리 값 하나 (DWORD)</summary>
    public sealed class LabReg
    {
        public string Id, Key, Name; public RegistryHive Hive; public int Want, MinBuild;
        public string Path => (Hive == RegistryHive.LocalMachine ? "HKLM\\" : "HKCU\\") + Key + " › " + Name;
        public bool Available => MinBuild == 0 || Labs.Build >= MinBuild;
    }

    public static partial class Labs
    {
        static bool Old(string id) => id == "timer" || id == "suspend" || id == "autogame" || id == "islc";
        /// <summary>Windows 설정(레지스트리 · 전원 관리 옵션)을 바꾸는 실험 기능 → 켤 때 경고</summary>
        public static bool SysTouch(string id) => id == "epp" || id == "globaltimer" || id == "tdr";
        /// <summary>켤 때 한 번 더 묻는 것</summary>
        public static bool Risky(string id) => id == "suspend" || SysTouch(id);
        public static int Build { get { try { return int.Parse(Reg.Read(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber") as string ?? "0"); } catch { return 0; } } }

        static string Name2(string id) => id == "ecoqos" ? "🧪 게임을 효율 모드에서 빼기 (EcoQoS)" : id == "epp" ? "🧪 ⚠ 게임 중 CPU 에너지 성능 '최고 성능' (EPP)"
            : id == "globaltimer" ? "🧪 ⚠ 타이머 해상도 요청을 시스템 전체에 (Windows 11)" : id == "tdr" ? "🧪 ⚠ GPU 응답 대기 2초 → 8초 (TdrDelay)" : id;
        static string Desc2(string id) => id == "ecoqos" ? "게임 프로세스가 Windows 효율 모드(EcoQoS: 클럭 낮춤 · 효율 코어)와 '창이 가려지면 타이머 요청 무시' 를 받지 않게 합니다. 게임 프로세스에만 적용되고 게임이 끝나면 사라집니다."
            : id == "epp" ? "게임이 실행되는 동안 지금 전원 관리 옵션의 '프로세서 에너지 성능 기본 설정'(전원 연결 시)을 0(최고 성능)으로 바꿔 CPU 클럭이 더 빨리 · 높게 오르게 하고, 게임이 끝나면 원래 값으로 돌립니다. 전력 · 발열이 늘어납니다."
            : id == "globaltimer" ? "Windows 11 은 타이머 해상도 요청을 요청한 앱에만 적용합니다. 이 값을 켜면 Windows 10 처럼 시스템 전체에 적용되어 '게임 중 타이머 해상도 0.5ms' 가 게임에도 효과를 냅니다. 다시 시작해야 적용되고, 전력을 더 쓸 수 있습니다."
            : id == "tdr" ? "무거운 셰이더 컴파일 · 로딩 중 GPU 가 2초 넘게 바쁘면 Windows 가 그래픽 드라이버를 다시 시작해 게임이 튕기는 일을 줄입니다. 다시 시작해야 적용됩니다."
            : "";

        /// <summary>시스템 튜닝을 켤 때 보여 줄 경고 (무엇을 · 생길 수 있는 문제 · 되돌리는 법)</summary>
        public static string Warning(string id)
        {
            var r = SysReg(id);
            string what = r != null ? r.Path + " = " + r.Want + " (DWORD)"
                : I18n.T("지금 전원 관리 옵션 › 프로세서 전원 관리 › 프로세서 에너지 성능 기본 설정 정책 (PERFEPP · 효율 코어용 PERFEPP1, 전원 연결 시) = 0, 게임이 실행되는 동안만");
            string prob = id == "globaltimer" ? "다른 앱이 높은 타이머 해상도를 요청하면 시스템 전체의 전력 소비가 늘어 노트북 배터리가 빨리 닳을 수 있습니다. 다시 시작해야 적용 · 해제됩니다."
                : id == "tdr" ? "GPU 가 정말 멈췄을 때 화면이 최대 8초 동안 멈춰 있다가 복구됩니다. 불안정한 오버클럭 문제를 가릴 수 있습니다. 다시 시작해야 적용 · 해제됩니다."
                : "게임 중 CPU 전력 · 발열 · 팬 소음이 늘어납니다. 노트북은 배터리가 빨리 닳습니다. GOptiNow 가 갑자기 꺼지면 값이 남을 수 있고, 다음에 켤 때 되돌립니다.";
            string undo = id == "epp" ? "게임이 끝나면 자동으로 원래 값으로 돌아갑니다. 이 기능을 끄거나 '실험실 › 모두 되돌리기' 를 눌러도 됩니다."
                : "이 기능을 끄거나 '실험실 › 모두 되돌리기' 를 누르면 바꾸기 전 값(없었으면 값 지우기)으로 정확히 돌아갑니다. 다시 시작하면 적용됩니다.";
            return I18n.T("Windows 시스템 설정을 바꿉니다.") + "\n\n" + I18n.T("바꾸는 값") + ": " + what + "\n\n" + I18n.T("생길 수 있는 문제") + ": " + I18n.T(prob) + "\n\n" + I18n.T("되돌리기") + ": " + I18n.T(undo);
        }

        // ── 레지스트리 튜닝 (원래 값 백업 → 끄면 정확히 복원) ──
        public static readonly LabReg GlobalTimer = new LabReg { Id = "globaltimer", Hive = RegistryHive.LocalMachine, Key = @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", Name = "GlobalTimerResolutionRequests", Want = 1, MinBuild = 20348 };
        public static readonly LabReg Tdr = new LabReg { Id = "tdr", Hive = RegistryHive.LocalMachine, Key = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", Name = "TdrDelay", Want = 8 };
        public static LabReg SysReg(string id) => id == "globaltimer" ? GlobalTimer : id == "tdr" ? Tdr : null;
        public static bool Available(string id) { var r = SysReg(id); return r == null || r.Available; }

        static string BakKey(LabReg r) => "lab.bak." + r.Id;
        public static bool HasBak(LabReg r) => Kit.Get(BakKey(r), "") != "";
        public static bool AnyBackup => HasBak(GlobalTimer) || HasBak(Tdr) || EppActive;
        /// <summary>되돌릴 것이 있으면 데이터 폴더에 labs-revert.txt (설치 프로그램의 '전부 삭제' 가 이 파일이 있을 때 'lab revert' 를 먼저 실행 · 직접 되돌릴 때 참고)</summary>
        public static string MarkFile => System.IO.Path.Combine(Kit.DataDir, "labs-revert.txt");
        static void Mark()
        {
            try
            {
                var l = new List<string>();
                foreach (var r in new[] { GlobalTimer, Tdr }) if (HasBak(r)) l.Add(r.Path + "  ←  " + Kit.Get(BakKey(r), ""));
                if (EppActive) l.Add("powercfg " + Kit.Get("lab.epp.bak", "") + "  (scheme|PERFEPP|PERFEPP1)");
                if (l.Count == 0) { if (System.IO.File.Exists(MarkFile)) System.IO.File.Delete(MarkFile); return; }
                System.IO.File.WriteAllText(MarkFile, "GOptiNow Labs: original values (none = value did not exist). Revert: GOptiNow lab revert\r\n" + string.Join("\r\n", l) + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        /// <summary>지금 값 그대로 적어 두기: none · dword:n · qword:n · sz:base64 · esz:base64 (그 밖의 형식 = null → 바꾸지 않음)</summary>
        public static string Snap(RegistryHive h, string key, string name)
        {
            var v = Reg.Read(h, key, name);
            if (v == null) return "none";
            switch (Reg.KindOf(h, key, name))
            {
                case RegistryValueKind.DWord: return "dword:" + unchecked((uint)Convert.ToInt64(v));
                case RegistryValueKind.QWord: return "qword:" + unchecked((ulong)Convert.ToInt64(v));
                case RegistryValueKind.String: return "sz:" + Convert.ToBase64String(Encoding.UTF8.GetBytes((string)v));
                case RegistryValueKind.ExpandString: return "esz:" + Convert.ToBase64String(Encoding.UTF8.GetBytes((string)v));
                default: return null;
            }
        }
        /// <summary>Snap 으로 적어 둔 값 그대로 다시 쓰기</summary>
        public static void Put(RegistryHive h, string key, string name, string snap)
        {
            int c = snap.IndexOf(':'); string t = c < 0 ? snap : snap.Substring(0, c), d = c < 0 ? "" : snap.Substring(c + 1);
            switch (t)
            {
                case "none": Reg.Write(h, key, name, null, RegistryValueKind.DWord); break;
                case "dword": Reg.Write(h, key, name, unchecked((int)uint.Parse(d)), RegistryValueKind.DWord); break;
                case "qword": Reg.Write(h, key, name, unchecked((long)ulong.Parse(d)), RegistryValueKind.QWord); break;
                case "sz": Reg.Write(h, key, name, Encoding.UTF8.GetString(Convert.FromBase64String(d)), RegistryValueKind.String); break;
                case "esz": Reg.Write(h, key, name, Encoding.UTF8.GetString(Convert.FromBase64String(d)), RegistryValueKind.ExpandString); break;
                default: throw new InvalidOperationException("backup? " + snap);
            }
        }

        static bool NeedAdmin(LabReg r) => r.Hive == RegistryHive.LocalMachine && !Kit.IsAdmin;
        public static string RegOn(LabReg r)
        {
            if (NeedAdmin(r)) return I18n.T("관리자 권한이 필요합니다.");
            if (!r.Available) return I18n.T("이 Windows 에서는 쓸 수 없습니다.");
            bool made = false;
            if (!HasBak(r))   // 처음 켤 때만 원래 값을 적어 둠 (두 번 켜도 원래 값은 그대로)
            {
                var s = Snap(r.Hive, r.Key, r.Name);
                if (s == null) return I18n.T("지금 값의 형식을 알 수 없어 바꾸지 않았습니다.");
                Kit.Set(BakKey(r), s); made = true; Mark();
            }
            try { Reg.Write(r.Hive, r.Key, r.Name, r.Want, RegistryValueKind.DWord); }
            catch (Exception ex) { if (made) { Kit.Set(BakKey(r), null); Mark(); } return ex.Message; }
            Kit.Set("lab." + r.Id, true);
            Kit.Log("실험실 " + r.Id + ": " + r.Path + " = " + r.Want + " (원래 " + Kit.Get(BakKey(r), "") + ")");
            return null;
        }
        public static string RegOff(LabReg r)
        {
            string b = Kit.Get(BakKey(r), "");
            if (b != "")
            {
                if (NeedAdmin(r)) return I18n.T("관리자 권한이 필요합니다.");
                try { Put(r.Hive, r.Key, r.Name, b); } catch (Exception ex) { return ex.Message; }
                Kit.Set(BakKey(r), null); Mark();
                Kit.Log("실험실 " + r.Id + ": " + r.Path + " 원래대로 (" + b + ")");
            }
            Kit.Set("lab." + r.Id, null);
            return null;
        }
        public static string RegNow(LabReg r) => Reg.Show(Reg.Read(r.Hive, r.Key, r.Name));
        public static string BakText(LabReg r)
        {
            string b = Kit.Get(BakKey(r), ""); if (b == "") return "";
            return b == "none" ? I18n.T("(없음)") : b.StartsWith("dword:") || b.StartsWith("qword:") ? b.Substring(6) : b.Substring(0, b.IndexOf(':'));
        }

        // ── 게임을 효율 모드(EcoQoS)에서 빼기: 게임 프로세스에만 ──
        [StructLayout(LayoutKind.Sequential)] struct PPTS { public uint Version, ControlMask, StateMask; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetProcessInformation(IntPtr h, int cls, ref PPTS info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetProcessInformation(IntPtr h, int cls, ref PPTS info, uint size);
        const int ProcessPowerThrottling = 4; const uint ExecSpeed = 1, IgnoreTimer = 4;
        static readonly Dictionary<int, DateTime> _eco = new Dictionary<int, DateTime>();

        /// <summary>on: 전원 조절 · 타이머 무시를 '항상 끔' 으로, off: Windows 가 정하게 (기본)</summary>
        public static bool EcoSet(int pid, bool on)
        {
            var h = OpenProcess(0x0200 /*SET_INFORMATION*/, false, pid); if (h == IntPtr.Zero) return false;
            try
            {
                var s = new PPTS { Version = 1, ControlMask = on ? ExecSpeed | IgnoreTimer : 0, StateMask = 0 };
                if (SetProcessInformation(h, ProcessPowerThrottling, ref s, 12)) return true;
                if (!on) return false;
                s.ControlMask = ExecSpeed;   // Windows 10: 타이머 항목이 없음
                return SetProcessInformation(h, ProcessPowerThrottling, ref s, 12);
            }
            finally { CloseHandle(h); }
        }
        /// <summary>시험용: (ControlMask, StateMask) — 읽지 못하면 null</summary>
        public static (uint, uint)? EcoGet(int pid)
        {
            var h = OpenProcess(0x1000 /*QUERY_LIMITED*/, false, pid); if (h == IntPtr.Zero) return null;
            try { var s = new PPTS { Version = 1 }; return GetProcessInformation(h, ProcessPowerThrottling, ref s, 12) ? (s.ControlMask, s.StateMask) : ((uint, uint)?)null; }
            finally { CloseHandle(h); }
        }
        static DateTime StartOf(int pid) { try { using (var p = System.Diagnostics.Process.GetProcessById(pid)) return p.StartTime; } catch { return DateTime.MinValue; } }
        static void EcoFor(HashSet<int> gamePids)
        {
            lock (_eco)
            {
                foreach (var pid in _eco.Keys.Where(k => !gamePids.Contains(k)).ToList())
                {
                    if (StartOf(pid) == _eco[pid]) EcoSet(pid, false);   // 아직 살아 있는데 게임이 아니게 됨 (프로필 지움 등)
                    _eco.Remove(pid);
                }
                foreach (var pid in gamePids)
                    if (!_eco.ContainsKey(pid) && EcoSet(pid, true)) { _eco[pid] = StartOf(pid); Kit.Log("효율 모드에서 빼기: " + pid); }
            }
        }
        static void EcoOff()
        {
            lock (_eco)
            {
                if (_eco.Count == 0) return;
                foreach (var kv in _eco) if (StartOf(kv.Key) == kv.Value) EcoSet(kv.Key, false);   // 같은 프로세스일 때만 (PID 재사용 방지)
                _eco.Clear();
            }
        }

        // ── 게임 중 CPU 에너지 성능 기본 설정 0 (EPP) ──
        public const string Epp = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", Epp1 = "36687f9e-e3a5-4dbf-b1dc-15eb381c6864";
        static bool _eppSkip; static DateTime _eppRetry = DateTime.MinValue;
        /// <summary>백업 "구성표|값|효율 코어 값(없으면 -)"</summary>
        public static string EppBak(string scheme, int v0, int? v1) => scheme + "|" + v0 + "|" + (v1.HasValue ? v1.Value.ToString() : "-");
        public static bool EppParse(string s, out string scheme, out int v0, out int? v1)
        {
            scheme = null; v0 = 0; v1 = null;
            var c = (s ?? "").Split('|'); if (c.Length != 3 || c[0].Length != 36 || !int.TryParse(c[1], out v0)) return false;
            scheme = c[0]; if (c[2] != "-") { if (!int.TryParse(c[2], out var x)) return false; v1 = x; }
            return true;
        }
        public static bool EppActive => Kit.Get("lab.epp.bak", "") != "";
        /// <summary>이 PC 에서 읽을 수 있는지 (읽기만)</summary>
        public static int? EppNow() => Pw.Ac(Pw.Active(out _), Pw.SubProc, Epp);
        static void EppOn()
        {
            if (!Kit.IsAdmin || _eppSkip || EppActive) return;
            var sch = Pw.Active(out _); var v0 = Pw.Ac(sch, Pw.SubProc, Epp);
            if (v0 == null) { _eppSkip = true; Kit.Log("EPP: 이 PC 에서 읽지 못해 건너뜀"); return; }
            var v1 = Pw.Ac(sch, Pw.SubProc, Epp1);
            Kit.Set("lab.epp.bak", EppBak(sch, v0.Value, v1)); Mark();   // 바꾸기 전에 먼저 적어 둠
            bool ok = Pw.SetAc(sch, Pw.SubProc, Epp, 0);
            if (v1 != null) ok &= Pw.SetAc(sch, Pw.SubProc, Epp1, 0);
            Kit.Log("게임 중 EPP 0 (" + sch + ", 원래 " + v0 + "/" + (v1?.ToString() ?? "-") + "): " + (ok ? "OK" : "실패"));
        }
        /// <summary>원래 값으로 (게임 끝 · 끄기 · 다음 실행 때). null = 성공</summary>
        public static string EppOff()
        {
            string b = Kit.Get("lab.epp.bak", "");
            if (b == "") { _eppSkip = false; return null; }
            if (!EppParse(b, out var sch, out var v0, out var v1)) { Kit.Set("lab.epp.bak", null); Mark(); return null; }
            if (!Kit.IsAdmin) return I18n.T("관리자 권한이 필요합니다.");
            if (DateTime.Now < _eppRetry) return I18n.T("powercfg 가 실패했습니다");
            bool ok = Pw.SetAc(sch, Pw.SubProc, Epp, v0);
            if (v1 != null) ok &= Pw.SetAc(sch, Pw.SubProc, Epp1, v1.Value);
            if (!ok) { _eppRetry = DateTime.Now.AddSeconds(60); Kit.Log("EPP 되돌리기 실패 (" + b + ")"); return I18n.T("powercfg 가 실패했습니다"); }
            Kit.Set("lab.epp.bak", null); Mark();
            Kit.Log("EPP 원래대로 (" + b + ")");
            return null;
        }

        /// <summary>실험실 › 모두 되돌리기: 모든 실험 기능을 끄고 바꾼 시스템 값을 원래대로. 실패 목록</summary>
        public static List<string> RevertAll()
        {
            var errs = new List<string>();
            foreach (var id in Ids)
            {
                var r = SysReg(id);
                if (!On(id) && !(r != null && HasBak(r)) && !(id == "epp" && EppActive)) continue;
                var e = Set(id, false);
                if (e != null) errs.Add(I18n.T(Name(id)) + ": " + e);
            }
            try { EndAll(); } catch { }
            return errs;
        }
        /// <summary>켜진 실험 기능 + 꺼졌지만 아직 되돌리지 못한 시스템 값</summary>
        public static int ActiveCount => Ids.Count(On) + (!On("epp") && EppActive ? 1 : 0) + new[] { GlobalTimer, Tdr }.Count(r => !On(r.Id) && HasBak(r));

        /// <summary>자가 시험 (이 PC 의 시스템 값은 바꾸지 않음: 시험 레지스트리 HKCU\Software\NowTest · 시험용 ping 프로세스만)</summary>
        public static void SelfTest(Action<bool, string> P, Action<string> S)
        {
            const string tk = @"Software\NowTest\GOptiNow";
            var CU = RegistryHive.CurrentUser;
            var t = new LabReg { Id = "nowtest", Hive = CU, Key = tk, Name = "Val", Want = 8 };
            try
            {
                // 없던 값 → 켜기 → 끄기 → 다시 없음
                Reg.Write(CU, tk, "Val", null, RegistryValueKind.DWord);
                var e1 = RegOn(t); var mid = Reg.Read(CU, tk, "Val"); var bak = Kit.Get("lab.bak.nowtest", "");
                var e2 = RegOff(t);
                P(e1 == null && e2 == null && mid is int m && m == 8 && bak == "none" && Reg.Read(CU, tk, "Val") == null && !HasBak(t) && !On("nowtest"), "실험실 · 레지스트리 튜닝: 없던 값 → 8 → 다시 없음 (시험 키)");
                // DWORD 5 → 두 번 켜도 원래 값 유지 → 5
                Reg.Write(CU, tk, "Val", 5, RegistryValueKind.DWord);
                RegOn(t); RegOn(t); bak = Kit.Get("lab.bak.nowtest", ""); RegOff(t);
                P(bak == "dword:5" && Reg.Read(CU, tk, "Val") is int v5 && v5 == 5 && Reg.KindOf(CU, tk, "Val") == RegistryValueKind.DWord, "실험실 · 레지스트리 튜닝: DWORD 5 → 8 (두 번) → 5");
                // 문자열 · 큰 값 · QWORD 도 형식까지 그대로
                Reg.Write(CU, tk, "Val", "가a b", RegistryValueKind.String);
                RegOn(t); RegOff(t);
                bool sz = Reg.Read(CU, tk, "Val") as string == "가a b" && Reg.KindOf(CU, tk, "Val") == RegistryValueKind.String;
                Reg.Write(CU, tk, "Val", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
                RegOn(t); RegOff(t);
                bool big = Reg.Read(CU, tk, "Val") is int vb && vb == -1;
                Reg.Write(CU, tk, "Val", 1L << 40, RegistryValueKind.QWord);
                RegOn(t); RegOff(t);
                bool qw = Reg.Read(CU, tk, "Val") is long vq && vq == 1L << 40 && Reg.KindOf(CU, tk, "Val") == RegistryValueKind.QWord;
                P(sz && big && qw, "실험실 · 레지스트리 튜닝: 문자열 · 0xFFFFFFFF · QWORD 형식까지 복원");
                // 형식을 모르는 값(이진)은 바꾸지 않음
                Reg.Write(CU, tk, "Val", new byte[] { 1, 2 }, RegistryValueKind.Binary);
                var e3 = RegOn(t);
                P(e3 != null && Reg.Read(CU, tk, "Val") is byte[] bb && bb.Length == 2 && !HasBak(t) && !On("nowtest"), "실험실 · 레지스트리 튜닝: 모르는 형식은 바꾸지 않음");
            }
            catch (Exception ex) { P(false, "실험실 · 레지스트리 튜닝: " + ex.Message); }
            finally
            {
                Kit.Set("lab.bak.nowtest", null); Kit.Set("lab.nowtest", null);
                try { using (var b = RegistryKey.OpenBaseKey(CU, RegistryView.Registry64)) { b.DeleteSubKeyTree(tk, false); using (var k = b.OpenSubKey(@"Software\NowTest")) if (k != null && k.SubKeyCount == 0 && k.ValueCount == 0) b.DeleteSubKey(@"Software\NowTest", false); } } catch { }
            }
            P(GlobalTimer.Hive == RegistryHive.LocalMachine && GlobalTimer.Want == 1 && Tdr.Want == 8 && SysReg("globaltimer") == GlobalTimer && SysReg("tdr") == Tdr && SysReg("epp") == null
              && Ids.Where(SysTouch).All(Risky) && Ids.All(id => Name(id).StartsWith("🧪")),
              I18n.F("실험실 · 시스템 튜닝 정의 (지금 값: {0} = {1}, {2} = {3} — 읽기만)", GlobalTimer.Name, RegNow(GlobalTimer), Tdr.Name, RegNow(Tdr)));
            P(EppParse(EppBak("381b4222-f694-41f0-9685-ff5bb260df2e", 33, null), out var sc, out var a0, out var a1) && sc == "381b4222-f694-41f0-9685-ff5bb260df2e" && a0 == 33 && a1 == null
              && EppParse(EppBak("381b4222-f694-41f0-9685-ff5bb260df2e", 0, 50), out _, out _, out var b1) && b1 == 50 && !EppParse("x|1|2", out _, out _, out _),
              I18n.F("실험실 · EPP 백업 형식 (지금 값 {0} — 읽기만)", EppNow()?.ToString() ?? "?"));

            // EcoQoS: 시험용 ping 에만
            var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 10 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
            try
            {
                System.Threading.Thread.Sleep(200);
                bool on = EcoSet(child.Id, true); var g1 = EcoGet(child.Id);
                bool off = EcoSet(child.Id, false); var g2 = EcoGet(child.Id);
                if (g1 == null) S("실험실 · 효율 모드에서 빼기 — 이 Windows 에서 읽을 수 없음");
                else P(on && off && (g1.Value.Item1 & ExecSpeed) != 0 && g1.Value.Item2 == 0 && g2 != null && g2.Value.Item1 == 0, I18n.F("실험실 · 효율 모드에서 빼기 → 되돌리기 (ping) 0x{0:X} → 0x{1:X}", g1.Value.Item1, g2?.Item1 ?? 99));
            }
            finally { try { child.Kill(); } catch { } }
        }
    }
}
