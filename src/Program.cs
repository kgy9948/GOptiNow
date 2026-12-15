using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using NowKit;

namespace GOptiNow
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Kit.Meta = new AppMeta
            {
                Name = "GOptiNow", Repo = "kgy9948/GOptiNow", Brand = Color.FromArgb(0x3B, 0x4F, 0xF0),
                DescKo = "게임 최적화 · 메모리 관리", DescEn = "Game optimization and memory management",
                NeedsAdmin = true, ExtraThemes = false, Cli = true,
            };
            if (Updater.HandleApplyUpdate(args)) return 0;
            if (args.Length >= 2 && args[0] == "--shot") { DevShot.Run(args, () => { MainForm.Demo(); return new MainForm(); }); return 0; }
            if (args.Length > 0 && !args[0].StartsWith("--")) return CliMain(args);
            if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h" || args[0] == "/?")) return CliMain(new[] { "help" });
            if (Kit.ElevateIfNeeded(args)) return 0;
            if (!Kit.SingleInstance()) return 0;
            Monitor.Start();
            Kit.RunGui(() => new MainForm());
            return 0;
        }

        static int CliMain(string[] argv)
        {
            Cli.Begin();
            var a = Cli.Parse(argv);
            string cmd = a[0].ToLowerInvariant(); a.RemoveAt(0);
            try
            {
                switch (cmd)
                {
                    case "status": return Status();
                    case "list": return List(a);
                    case "apply": return ApplyCmd(a);
                    case "revert": return RevertCmd(a);
                    case "mem": return MemCmd();
                    case "clean": return Clean(a);
                    case "top": return Top(a);
                    case "priority": return PriorityCmd(a);
                    case "affinity": return AffinityCmd(a);
                    case "profile": return ProfileCmd(a);
                    case "limit": return Limit(a);
                    case "alert": return AlertCmd(a);
                    case "selftest": return SelfTest.Run(a);
                    case "version": Cli.Out("GOptiNow " + Kit.Version); return 0;
                    case "help": case "-h": case "--help": case "/?": Help(); return 0;
                    default: Cli.Err(I18n.F("알 수 없는 명령: {0}", cmd)); Help(); return 2;
                }
            }
            catch (Exception ex) { Cli.ProgressEnd(); Cli.Err(ex.GetBaseException().Message); return 1; }
        }

        static void Help()
        {
            Cli.Out("GOptiNow " + Kit.Version + " — " + I18n.T("게임 최적화 · 메모리 관리"));
            Cli.Out("");
            Cli.Out(I18n.T("사용법: goptinow <명령> [옵션] [--json] [-q] [-y]"));
            Cli.Out("");
            foreach (var (u, d) in new[] {
                ("status", "최적화 · 메모리 · 게임 프로필 요약"),
                ("list [--cat user|system|security]", "최적화 항목: 지금 값 · 권장 값 · 위험도 · 상태"),
                ("apply <id…> | --recommended", "적용 (원래 값 백업). --recommended: 권장 항목만 (효과 논란 · 위험 높음 제외)"),
                ("revert <id…> | --all", "백업해 둔 원래 값으로 되돌리기"),
                ("mem", "메모리 사용량 · 구성"),
                ("clean [--light|--standby|--all]", "메모리 정리 (관리자)"),
                ("top [--n 20]", "메모리를 많이 쓰는 앱"),
                ("priority <이름|PID> <high|abovenormal|normal|belownormal|idle>", "CPU 우선순위 바꾸기"),
                ("affinity <이름|PID> <all|no0|0-7,10|0xFF>", "쓸 CPU 코어(선호도) 바꾸기"),
                ("profile list | add <exe> [--priority high] [--affinity no0] [--no-power] [--no-clean] [--ifeo] | remove <exe>", "게임 프로필 (GOptiNow 가 켜져 있을 때 자동 적용, --ifeo 는 Windows 에 저장)"),
                ("limit list | add <exe> <MB> [--hard|--low] | remove <exe>", "메모리 제한 규칙"),
                ("alert status|on|off|<80-95>|check", "메모리 경고"),
                ("selftest [--all]", "이 PC 에서 바꾸고 되돌리기 시험 (원래 값으로 복원 확인)") })
            { Cli.Out("  " + u); Cli.Out("      " + I18n.T(d)); }
        }

        static int Status()
        {
            var s = Mem.Status();
            var rec = Tweaks.All.Where(t => t.InRecommended && (!t.Admin || Kit.IsAdmin)).ToList();
            int on = rec.Count(t => t.IsOn), bk = Tweaks.All.Count(t => t.HasBackup);
            Pw.Active(out var plan);
            if (Cli.Json) { Cli.JsonOut(new Dictionary<string, object> { ["recommended"] = rec.Count, ["recommendedOn"] = on, ["backups"] = bk, ["powerPlan"] = plan, ["memTotal"] = s.Total, ["memAvailable"] = s.Available, ["profiles"] = Game.Profiles.Count, ["admin"] = Kit.IsAdmin }); return 0; }
            Cli.Table(new[] { "", "" }, new List<IList<string>>
            {
                new[] { I18n.T("권장 설정"), I18n.F("{0}개 중 {1}개 적용됨", rec.Count, on) },
                new[] { I18n.T("백업"), I18n.F("{0}개 항목 (되돌리기 가능)", bk) },
                new[] { I18n.T("전원 관리 옵션"), plan ?? "?" },
                new[] { I18n.T("메모리"), Kit.Size(s.InUse) + " / " + Kit.Size(s.Total) + "  (" + (int)Math.Round(s.UsedRatio * 100) + "%)" },
                new[] { I18n.T("게임 프로필"), Game.Profiles.Count.ToString() },
            });
            if (!Kit.IsAdmin) Cli.Out(I18n.T("(시스템 · 보안 항목은 관리자 터미널에서 확인 · 적용할 수 있습니다)"));
            return 0;
        }

        static string State(Tweak t) => t.Info ? I18n.T("정보") : !t.Available ? I18n.T("해당 없음") : t.Admin && !Kit.IsAdmin ? I18n.T("관리자 필요") : t.IsOn ? (t.HasBackup ? I18n.T("적용됨 (백업 있음)") : I18n.T("이미 권장 값")) : I18n.T("바꿀 수 있음");
        static string Kind(Tweak t) => t.Rec ? I18n.T("권장") : t.Unsure ? I18n.T("효과 논란") : I18n.T("선택");

        static int List(List<string> a)
        {
            string cat = Cli.Opt(a, "--cat");
            var items = Tweaks.All.Where(t => cat == null || t.Cat == cat).ToList();
            if (Cli.Json) { Cli.JsonOut(items.Select(t => new Dictionary<string, object> { ["id"] = t.Id, ["cat"] = t.Cat, ["name"] = I18n.T(t.Name), ["now"] = t.NowText, ["want"] = t.WantText, ["on"] = t.IsOn, ["backup"] = t.HasBackup, ["recommended"] = t.Rec, ["unsure"] = t.Unsure, ["risk"] = t.Risk.ToString().ToLowerInvariant(), ["admin"] = t.Admin, ["reboot"] = t.Reboot, ["available"] = t.Available }).ToList()); return 0; }
            Cli.Table(new[] { "id", I18n.T("항목"), I18n.T("지금"), I18n.T("권장"), I18n.T("위험"), I18n.T("구분"), I18n.T("상태") },
                items.Select(t => (IList<string>)new[] { t.Id, I18n.T(t.Name), Cut(t.NowText, 38), Cut(t.WantText, 30), I18n.T(Tweaks.RiskName(t.Risk)), Kind(t), State(t) }));
            return 0;
        }
        static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        static int ApplyCmd(List<string> a)
        {
            bool rec = Cli.Flag(a, "--recommended");
            var items = rec ? Tweaks.All.Where(t => t.InRecommended && (!t.Admin || Kit.IsAdmin) && !t.IsOn).ToList() : a.Select(id => Tweaks.Find(id) ?? throw new ArgumentException(I18n.F("없는 항목: {0}", id))).ToList();
            if (items.Count == 0) { Cli.Out(rec ? "권장 항목이 모두 적용되어 있습니다." : "적용할 항목 id 를 주세요 (goptinow list)."); return rec ? 0 : 2; }
            if (!rec && items.Any(t => t.Unsure || t.Risk == Risk.High) && !Cli.Yes && !Cli.Confirm(I18n.T("효과 논란 · 위험 높음 항목이 있습니다. 계속할까요?"))) return 4;
            int fail = 0; bool reboot = false;
            foreach (var t in items)
            {
                var e = Tweaks.Apply(t);
                Cli.Out((e == null ? "OK   " : "FAIL ") + t.Id + "  " + I18n.T(t.Name) + (e != null ? "  — " + e : ""));
                if (e != null) fail++; else reboot |= t.Reboot;
            }
            if (reboot) Cli.Out("일부 항목은 다시 시작해야 반영됩니다.");
            return fail == 0 ? 0 : 1;
        }

        static int RevertCmd(List<string> a)
        {
            if (Cli.Flag(a, "--all"))
            {
                var (ok, fails) = Tweaks.RevertAll();
                Cli.Out(I18n.F("{0}개 되돌림", ok)); foreach (var f in fails) Cli.Err(f);
                return fails.Count == 0 ? 0 : 1;
            }
            if (a.Count == 0) { Cli.Err("되돌릴 항목 id 나 --all 을 주세요."); return 2; }
            int fail = 0;
            foreach (var id in a)
            {
                var t = Tweaks.Find(id); if (t == null) { Cli.Err(I18n.F("없는 항목: {0}", id)); fail++; continue; }
                var e = Tweaks.Revert(t);
                Cli.Out((e == null ? "OK   " : "FAIL ") + t.Id + (e != null ? "  — " + e : ""));
                if (e != null) fail++;
            }
            return fail == 0 ? 0 : 1;
        }

        static int MemCmd()
        {
            Procs.Snapshot();
            var s = Mem.Status();
            if (Cli.Json) { Cli.JsonOut(new Dictionary<string, object> { ["total"] = s.Total, ["available"] = s.Available, ["inUse"] = s.InUse, ["standby"] = s.Standby, ["modified"] = s.Modified, ["free"] = s.Free, ["compressed"] = s.Compressed, ["commit"] = s.CommitTotal, ["commitLimit"] = s.CommitLimit }); return 0; }
            var rows = new List<IList<string>> { new[] { I18n.T("사용 중"), Kit.Size(s.InUse) + " / " + Kit.Size(s.Total) + "  (" + (int)Math.Round(s.UsedRatio * 100) + "%)" }, new[] { I18n.T("사용 가능"), Kit.Size(s.Available) } };
            if (s.Standby >= 0) { rows.Add(new[] { I18n.T("대기 (캐시)"), Kit.Size(s.Standby) }); rows.Add(new[] { I18n.T("수정됨"), Kit.Size(s.Modified) }); rows.Add(new[] { I18n.T("여유"), Kit.Size(s.Free) }); }
            if (s.Compressed >= 0) rows.Add(new[] { I18n.T("압축됨"), Kit.Size(s.Compressed) });
            rows.Add(new[] { I18n.T("커밋"), Kit.Size(s.CommitTotal) + " / " + Kit.Size(s.CommitLimit) });
            Cli.Table(new[] { "", "" }, rows);
            return 0;
        }

        static int Clean(List<string> a)
        {
            if (!Cli.NeedAdmin()) return 5;
            bool light = Cli.Flag(a, "--light"), all = Cli.Flag(a, "--all");
            var r = all ? Mem.Clean(true, true, true, false, true, true) : light ? Mem.Clean(false, false, true, true, false, false) : Mem.Clean(false, false, true, false, false, false);
            if (Cli.Json) { Cli.JsonOut(new Dictionary<string, object> { ["freed"] = r.Freed, ["done"] = r.Done.ToList() }); return 0; }
            Cli.Out(I18n.F("{0} 확보 · {1}", Kit.Size(r.Freed), string.Join(" · ", r.Done.Select(I18n.T))));
            return r.Done.Length > 0 ? 0 : 1;
        }

        static int Top(List<string> a)
        {
            int n = int.TryParse(Cli.Opt(a, "--n"), out var nn) ? nn : 20;
            var rows = Procs.Snapshot().GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g => (g.Key, g.Count(), g.Sum(x => x.PrivateWs), g.First().Pid)).OrderByDescending(x => x.Item3).Take(n).ToList();
            if (Cli.Json) { Cli.JsonOut(rows.Select(x => new Dictionary<string, object> { ["name"] = x.Key, ["count"] = x.Item2, ["private"] = x.Item3 }).ToList()); return 0; }
            Cli.Table(new[] { I18n.T("이름"), I18n.T("개수"), I18n.T("메모리"), I18n.T("CPU 우선순위") }, rows.Select(x => (IList<string>)new[] { x.Key, x.Item2.ToString(), Kit.Size(x.Item3), I18n.T(Cpu.Name(Cpu.Priority(x.Pid) ?? "")) }));
            return 0;
        }

        static List<PInfo> Pick(string q)
        {
            var ps = Procs.Snapshot();
            return int.TryParse(q, out var pid) ? ps.Where(p => p.Pid == pid).ToList() : ps.Where(p => string.Equals(p.Name, q.Replace(".exe", ""), StringComparison.OrdinalIgnoreCase)).ToList();
        }

        static int PriorityCmd(List<string> a)
        {
            if (a.Count < 2 || Array.IndexOf(Cpu.Ids, a[1].ToLowerInvariant()) < 0) { Cli.Err("사용법: goptinow priority <이름|PID> <high|abovenormal|normal|belownormal|idle>"); return 2; }
            var hit = Pick(a[0]); if (hit.Count == 0) { Cli.Err(I18n.F("찾지 못했습니다: {0}", a[0])); return 3; }
            int n = hit.Count(p => Cpu.SetPriority(p.Pid, a[1].ToLowerInvariant()));
            Cli.Out(I18n.F("{0}개 중 {1}개 바꿈", hit.Count, n));
            return n > 0 ? 0 : 1;
        }

        static int AffinityCmd(List<string> a)
        {
            if (a.Count < 2) { Cli.Err("사용법: goptinow affinity <이름|PID> <all|no0|0-7,10|0xFF>"); return 2; }
            long m = Cpu.ParseMask(a[1]);
            var hit = Pick(a[0]); if (hit.Count == 0) { Cli.Err(I18n.F("찾지 못했습니다: {0}", a[0])); return 3; }
            int n = hit.Count(p => Cpu.SetAffinity(p.Pid, m));
            Cli.Out(I18n.F("{0}개 중 {1}개 바꿈 → {2}", hit.Count, n, Cpu.MaskText(m)));
            return n > 0 ? 0 : 1;
        }

        static int ProfileCmd(List<string> a)
        {
            string sub = a.Count > 0 ? a[0].ToLowerInvariant() : "list";
            if (sub == "list")
            {
                if (Cli.Json) { Cli.JsonOut(Game.Profiles.Select(p => new Dictionary<string, object> { ["exe"] = p.Exe, ["priority"] = p.Prio, ["affinity"] = p.Affinity, ["power"] = p.Power, ["clean"] = p.Clean, ["ifeo"] = p.Ifeo }).ToList()); return 0; }
                if (Game.Profiles.Count == 0) { Cli.Out("프로필이 없습니다."); return 0; }
                Cli.Table(new[] { "exe", I18n.T("내용") }, Game.Profiles.Select(p => (IList<string>)new[] { p.Exe, p.Describe() }));
                return 0;
            }
            if (sub == "add" && a.Count >= 2)
            {
                string prio = (Cli.Opt(a, "--priority") ?? "high").ToLowerInvariant(); string aff = Cli.Opt(a, "--affinity");
                if (prio != "" && prio != "keep" && Array.IndexOf(Cpu.Ids, prio) < 0) { Cli.Err(I18n.F("우선순위 값이 잘못되었습니다: {0}", prio)); return 2; }
                var p = new Profile { Exe = a[1], Prio = prio == "keep" ? "" : prio, Affinity = aff == null ? 0 : Cpu.ParseMask(aff), Power = !Cli.Flag(a, "--no-power"), Clean = !Cli.Flag(a, "--no-clean"), Ifeo = Cli.Flag(a, "--ifeo") };
                if (p.Ifeo && !Cli.NeedAdmin()) return 5;
                var e = Game.Put(p);
                Cli.Out(I18n.F("프로필 저장: {0} — {1}", p.Exe, p.Describe()));
                if (e != null) Cli.Err(e);
                return e == null ? 0 : 1;
            }
            if (sub == "remove" && a.Count >= 2) { bool ok = Game.Remove(a[1]); Cli.Out(ok ? I18n.F("프로필 삭제: {0}", a[1]) : I18n.F("프로필이 없습니다: {0}", a[1])); return ok ? 0 : 3; }
            Help(); return 2;
        }

        static int AlertCmd(List<string> a)
        {
            string sub = a.Count > 0 ? a[0].ToLowerInvariant() : "status";
            if (sub == "on" || sub == "off") Alerts.On = sub == "on";
            else if (int.TryParse(sub.TrimEnd('%'), out var pc)) { if (pc < 50 || pc > 99) { Cli.Err(I18n.T("기준은 50 ~ 99 (%) 사이로 주세요.")); return 2; } Alerts.Percent = pc; Alerts.On = true; }
            else if (sub == "check")
            {
                var ps = Procs.Snapshot(); var s = Mem.Status();
                string msg = null; Alerts.Fired += m => msg = m; Alerts.Tick(s, ps);
                Cli.Out(msg ?? I18n.F("기준({0}%) 아래입니다 — 지금 {1}%", Alerts.Percent, (int)Math.Round(s.UsedRatio * 100)));
                return msg != null ? 1 : 0;
            }
            else if (sub != "status") { Cli.Err(I18n.F("알 수 없는 명령: {0}", a[0])); return 2; }
            Cli.Out(I18n.F("메모리 경고: {0} (기준 {1}%)", Alerts.On ? I18n.T("켜짐") : I18n.T("꺼짐"), Alerts.Percent));
            return Alerts.On ? 0 : 1;
        }

        static int Limit(List<string> a)
        {
            string sub = a.Count > 0 ? a[0].ToLowerInvariant() : "list";
            if (sub == "list")
            {
                if (Cli.Json) { Cli.JsonOut(Procs.Rules.Select(r => new Dictionary<string, object> { ["exe"] = r.Exe, ["mode"] = r.Mode, ["mb"] = r.Mb }).ToList()); return 0; }
                if (Procs.Rules.Count == 0) { Cli.Out("규칙이 없습니다."); return 0; }
                Cli.Table(new[] { "exe", I18n.T("방식"), "MB" }, Procs.Rules.Select(r => (IList<string>)new[] { r.Exe, r.Mode, r.Mode == "low" ? "" : r.Mb.ToString() }));
                return 0;
            }
            if (sub == "add" && a.Count >= 2)
            {
                bool hard = Cli.Flag(a, "--hard"), low = Cli.Flag(a, "--low");
                string exe = a[1]; if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
                int mb = a.Count >= 3 && int.TryParse(a[2], out var m) ? m : 0;
                if (!low && mb < 16) { Cli.Err("상한(MB)을 16 이상으로 주세요."); return 2; }
                Procs.Rules.RemoveAll(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));
                Procs.Rules.Add(new Rule { Exe = exe, Mode = hard ? "hard" : low ? "low" : "ws", Mb = mb });
                Procs.SaveRules(); Cli.Out(I18n.F("규칙 추가: {0}", exe)); return 0;
            }
            if (sub == "remove" && a.Count >= 2)
            {
                string exe = a[1]; if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
                int n = Procs.Rules.RemoveAll(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));
                Procs.SaveRules(); Cli.Out(n > 0 ? I18n.F("규칙 삭제: {0}", exe) : I18n.F("규칙이 없습니다: {0}", exe)); return n > 0 ? 0 : 3;
            }
            Help(); return 2;
        }
    }

    /// <summary>이 PC 에서 실제로 바꾸고 되돌려 원래 값으로 돌아오는지 확인 (따로 쓰는 백업 파일, 사용자가 이미 적용한 항목은 건드리지 않음)</summary>
    static class SelfTest
    {
        public static int Run(List<string> a)
        {
            bool all = Cli.Flag(a, "--all"); string only = Cli.Opt(a, "--only");
            int pass = 0, fail = 0, skip = 0;
            void P(bool ok, string what) { Cli.Out((ok ? "PASS " : "FAIL ") + what); if (ok) pass++; else fail++; }
            void S(string what) { Cli.Out("SKIP " + what); skip++; }

            var real = Tweaks.Backup.Keys.ToList();   // 사용자가 적용해 둔 항목
            string tmp = Path.Combine(Path.GetTempPath(), "goptinow-selftest-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json");
            Tweaks.UseBackupFile(tmp);
            try
            {
                Cli.Out(I18n.F("관리자: {0}", Kit.IsAdmin ? "O" : "X"));
                foreach (var t in Tweaks.All.Where(x => only == null || only.Split(',').Contains(x.Id, StringComparer.OrdinalIgnoreCase)))
                {
                    string tag = t.Id + " (" + I18n.T(t.Name) + ")";
                    if (t.Info) { P(t.NowText != "", tag + " 정보 읽기: " + t.NowText); continue; }
                    if (!t.Available) { S(tag + " — 이 PC 에 해당 없음"); continue; }
                    if (t.Admin && !Kit.IsAdmin) { S(tag + " — 관리자 필요"); continue; }
                    if (real.Contains(t.Id)) { S(tag + " — 사용자가 적용해 둔 항목"); continue; }
                    if (!all && (t.Cat == "security" || t.Id == "hpet" || t.Id == "dyntick")) { S(tag + " — 보안 · 부팅 설정 (--all 로 시험)"); continue; }
                    string before = t.NowText;
                    if (t.IsOn) { S(tag + " — 이미 권장 값 (" + before + ")"); continue; }
                    var e = Tweaks.Apply(t);
                    if (e != null) { P(false, tag + " 적용: " + e); if (t.HasBackup) Tweaks.Revert(t); continue; }
                    bool on = t.IsOn; string mid = t.NowText;
                    var r = Tweaks.Revert(t);
                    string after = t.NowText;
                    P(on && r == null && after == before && !t.IsOn && !t.HasBackup, tag + "  " + before + " → " + mid + " → " + after + (r != null ? "  (" + r + ")" : ""));
                }

                // 프로세스: 우선순위 · 선호도 · 프로필 (시험용 ping 프로세스)
                var child = Process.Start(new ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
                try
                {
                    Thread.Sleep(300);
                    P(Cpu.SetPriority(child.Id, "belownormal") && Cpu.Priority(child.Id) == "belownormal", "CPU 우선순위 바꾸기 (ping → 보통 미만)");
                    long one = 1; bool affOk = Cpu.SetAffinity(child.Id, one) && Cpu.Affinity(child.Id) == one;
                    P(affOk, "선호도 바꾸기 (ping → 코어 0) " + Cpu.MaskText(Cpu.Affinity(child.Id)));
                    Cpu.SetAffinity(child.Id, Cpu.AllMask);
                    var keep = Game.Profiles; Game.Profiles = new List<Profile> { new Profile { Exe = "PING.EXE", Prio = "abovenormal", Affinity = Cpu.AllMask & ~1L, Power = false, Clean = false } };
                    try
                    {
                        Game.Tick(Procs.Snapshot());
                        P(Cpu.Priority(child.Id) == "abovenormal" && (Cpu.Count < 2 || Cpu.Affinity(child.Id) == (Cpu.AllMask & ~1L)) && Game.Running.Contains("PING", StringComparer.OrdinalIgnoreCase),
                          "게임 프로필 자동 적용 (보통 초과 · CPU 0 빼기) → " + Cpu.Name(Cpu.Priority(child.Id)) + " · " + Cpu.MaskText(Cpu.Affinity(child.Id)));
                    }
                    finally { Game.Profiles = keep; Game.Running = new List<string>(); }
                }
                finally { try { child.Kill(); } catch { } }

                var s = Mem.Status(); var ps = Procs.Snapshot();
                P(s.Total > 0 && s.Available > 0 && ps.Count > 10, I18n.F("메모리 읽기: {0} / {1}, 프로세스 {2}개", Kit.Size(s.InUse), Kit.Size(s.Total), ps.Count));
                if (Kit.IsAdmin) { var r = Mem.Clean(false, false, true, true, false, false); P(r.Done.Length > 0, "메모리 정리 (낮은 우선순위 대기): " + Kit.Size(r.Freed)); }
                else S("메모리 정리 — 관리자 필요");
            }
            finally
            {
                // 혹시 남은 시험 백업이 있으면 되돌림
                foreach (var t in Tweaks.All.Where(x => x.HasBackup).Reverse()) { var e = Tweaks.Revert(t); Cli.Err("남은 시험 변경 되돌림: " + t.Id + (e != null ? " — " + e : "")); }
                try { File.Delete(tmp); } catch { }
            }
            Cli.Out(I18n.F("PASS {0} · FAIL {1} · SKIP {2}", pass, fail, skip));
            return fail == 0 ? 0 : 1;
        }
    }
}
