// 첫 실행 설정 마법사 (1.3): 모양 → 시작 → 게임 · 메모리 → 실험실 → 끝.
// 처음 켤 때(설정에 setup.done 이 없고, 이전 버전을 쓴 흔적도 없을 때) 한 번 뜬다. 열리는 순간 '본 것' 으로 저장 (중간에 닫아도 다시 안 뜸).
// 모든 단계는 건너뛸 수 있고, 화면에 보이는 값은 지금 값이라 아무것도 안 고르고 넘기면 동작이 바뀌지 않는다.
// '다음' 을 누를 때 그 단계에서 고른 것만 적용하고, '건너뛰기' 는 그 단계를 적용하지 않는다. 실험실은 켜고 끄는 즉시 (원래의 경고 창을 거쳐) 적용.
// 설정 › 처음 설정 › '처음 설정 다시' 로 언제든 다시 연다. 키보드: Tab · Space · Enter(다음) · Esc(닫기) · Alt+← / Alt+→.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace GOptiNow
{
    /// <summary>Windows 로그인 때 자동 실행: 작업 스케줄러 'GameSup' (옛 이름 GOptiNow) (가장 높은 권한 → 로그인마다 UAC 창 없음), 인자 --tray.
    /// 설치 프로그램은 GOptiNow 를 지울 때 같은 이름의 작업도 지운다.</summary>
    public static class AutoStart
    {
        public const string TaskName = "GameSup", OldTask = "GOptiNow";
        static bool? _on;
        public static bool On => _on ?? (_on = Has(TaskName) || Has(OldTask)).Value;
        static bool Has(string name) => Kit.Run("schtasks.exe", "/Query /TN \"" + name + "\"", 10000) == 0;

        /// <summary>옛 이름의 작업이 우리 앱(없어진 옛 exe 또는 이 폴더의 exe)을 부르면 사용자 · 조건 · 켜짐은 그대로 새 이름으로 옮김. 따로 둔 다른 복사본의 것이면 건드리지 않음</summary>
        public static void Adopt()
        {
            try
            {
                dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); svc.Connect();
                dynamic root = svc.GetFolder("\\"), def; bool on;
                try { dynamic t = root.GetTask(OldTask); def = t.Definition; on = t.Enabled; } catch { return; }   // 없음
                dynamic act = def.Actions[1]; if ((int)act.Type != 0) return;
                string was = Environment.ExpandEnvironmentVariables((string)act.Path).Trim().Trim('"');
                if (!string.Equals(Path.GetFileName(was), OldTask + ".exe", StringComparison.OrdinalIgnoreCase)) return;
                if (File.Exists(was) && !string.Equals(Path.GetDirectoryName(Path.GetFullPath(was)), Kit.ExeDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
                if (!Has(TaskName))
                {
                    act.Path = Kit.ExePath; def.Settings.Enabled = on;
                    root.RegisterTaskDefinition(TaskName, def, 6, null, null, 3);   // 만들거나 고침 · 로그인한 사용자로
                }
                root.DeleteTask(OldTask, 0); _on = null; Kit.Log("자동 실행 작업을 새 이름으로 옮김");
            }
            catch (Exception ex) { Kit.Log("자동 실행 작업을 옮기지 못함: " + ex.Message); }
        }

        public static string Xml(string user, string exe) =>
            "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n" +
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\n" +
            "  <RegistrationInfo><Description>GameSup — game profiles, auto cleanup and memory alerts in the notification area</Description></RegistrationInfo>\n" +
            "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + SecurityElement.Escape(user) + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>\n" +
            "  <Principals><Principal id=\"Author\"><UserId>" + SecurityElement.Escape(user) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\n" +
            "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
            "<AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>false</StartWhenAvailable><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>" +
            "<AllowStartOnDemand>true</AllowStartOnDemand><Enabled>true</Enabled><Hidden>false</Hidden><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority></Settings>\n" +
            "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>--tray</Arguments></Exec></Actions>\n" +
            "</Task>\n";

        /// <summary>켜기 · 끄기 (관리자). null = 성공</summary>
        public static string Set(bool on)
        {
            if (!Kit.IsAdmin) return I18n.T("관리자 권한이 필요합니다.");
            _on = null;
            string output; int code;
            if (on)
            {
                var f = Path.Combine(Path.GetTempPath(), "GameSup-task-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".xml");
                try
                {
                    File.WriteAllText(f, Xml(Environment.UserDomainName + "\\" + Environment.UserName, Kit.ExePath), System.Text.Encoding.Unicode);
                    code = Kit.Run("schtasks.exe", "/Create /TN \"" + TaskName + "\" /XML \"" + f + "\" /F", out output, 20000);
                    if (code == 0 && Has(OldTask)) Kit.Run("schtasks.exe", "/Delete /TN \"" + OldTask + "\" /F", 20000);
                }
                finally { try { File.Delete(f); } catch { } }
            }
            else
            {
                if (!On) return null;
                _on = null;
                code = 0; output = "";
                foreach (var n in new[] { TaskName, OldTask }) if (Has(n)) { int c = Kit.Run("schtasks.exe", "/Delete /TN \"" + n + "\" /F", out var o, 20000); if (c != 0) { code = c; output = o; } }
            }
            _on = null;
            Kit.Log("자동 실행 " + (on ? "켬" : "끔") + ": schtasks " + code);
            return code == 0 ? null : (output ?? "").Trim() is string s && s != "" ? s : "schtasks " + code;
        }
    }

    /// <summary>키보드로도 고르는 체크 (Tab 으로 옮기고 Space 로 바꿈)</summary>
    sealed class KCheck : TCheck
    {
        public KCheck(string text, bool radio = false, string group = "g") : base(text, radio, group) { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public void Press() { if (Enabled) OnClick(EventArgs.Empty); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { Press(); e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (Focused && ShowFocusCues) Setup.FocusRing(e.Graphics, ClientRectangle); }
    }

    /// <summary>키보드로도 누르는 버튼 (Tab · Space · Enter)</summary>
    sealed class KButton : TButton
    {
        public KButton(string text, BtnKind kind = BtnKind.Normal) : base(text, kind, "") { SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public void Press() { if (Enabled && Visible) OnClick(EventArgs.Empty); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { Press(); e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); if (Focused && ShowFocusCues) Setup.FocusRing(e.Graphics, ClientRectangle); }
    }

    /// <summary>단계 표시 (① ─ ② ─ ③ …)</summary>
    sealed class StepBar : Control
    {
        public string[] Names = new string[0];
        public int Cur;
        public StepBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Height = T.Dpi(50); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics; Theme.HQ(g);
            int n = Names.Length; if (n == 0) return;
            float r = T.Dpi(11), cy = T.Dpi(12), pad = T.Dpi(56);
            float seg = (Width - 2 * pad) / Math.Max(1, n - 1);
            for (int i = 0; i < n - 1; i++)
                using (var p = new Pen(i < Cur ? t.Accent : t.Border, T.Dpi(2))) g.DrawLine(p, pad + i * seg + r + T.Dpi(3), cy, pad + (i + 1) * seg - r - T.Dpi(3), cy);
            var fl = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            for (int i = 0; i < n; i++)
            {
                float x = pad + i * seg;
                var rc = new RectangleF(x - r, cy - r, 2 * r, 2 * r);
                bool done = i < Cur, cur = i == Cur;
                using (var b = new SolidBrush(done || cur ? t.Accent : t.Surface2)) g.FillEllipse(b, rc);
                if (!done && !cur) using (var p = new Pen(t.Border)) g.DrawEllipse(p, rc);
                TextRenderer.DrawText(g, done ? "✓" : (i + 1).ToString(), t.Small, Rectangle.Round(rc), done || cur ? t.AccentText : t.SubText, fl);
                var lr = new Rectangle((int)(x - seg / 2), (int)(cy + r + T.Dpi(5)), (int)seg, T.Dpi(20));
                TextRenderer.DrawText(g, I18n.T(Names[i]), cur ? t.Bold : t.Small, lr, cur ? t.Text : t.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public static class Setup
    {
        /// <summary>이번 실행에서 마법사를 띄울지 (Init 이 정함)</summary>
        public static bool Pending;
        public static bool Done => Kit.GetBool("setup.done", false);

        /// <summary>처음 실행인지 정함. 이전 버전을 쓴 흔적(업데이트 확인 기록 · 테마 · 언어 · 프로필 · 백업)이 있으면 마법사 없이 '본 것' 으로</summary>
        public static void Init()
        {
            if (Done) return;
            if (UsedBefore()) { Kit.Set("setup.done", true); return; }
            Pending = true;
        }
        public static bool UsedBefore() =>
            new[] { "update.last", "theme", "lang", "tray", "tray.told", "preset", "alert.on" }.Any(k => Kit.GetRaw(k) != null)
            || File.Exists(Path.Combine(Kit.DataDir, "profiles.tsv")) || File.Exists(Tweaks.BackupFile);

        /// <summary>마법사 열기 (끝날 때까지). 테마 · 언어를 바꿨으면 true (→ 메인 창을 다시 만들 것)</summary>
        public static bool Run(Form owner)
        {
            Kit.Set("setup.done", true); Pending = false;   // 여는 순간 '본 것' (중간에 닫아도 다시 안 뜸)
            var st = new SetupWizard.State();
            int step = 0; Rectangle? at = null;
            while (step >= 0)
            {
                using (var w = new SetupWizard(step, st))
                {
                    if (at != null) { w.StartPosition = FormStartPosition.Manual; w.Bounds = at.Value; }
                    w.ShowDialog(owner);
                    at = w.Bounds; step = w.Goto;
                }
            }
            return st.LookChanged;
        }

        public static void FocusRing(Graphics g, Rectangle r)
        {
            var t = T.Cur;
            using (var p = new Pen(Color.FromArgb(200, t.Dark ? Color.White : t.Accent), T.Dpi(2)))
            using (var path = Theme.RoundRect(new RectangleF(1, 1, r.Width - 3, r.Height - 3), T.Dpi(5)))
                g.DrawPath(p, path);
        }

        // ═══════════ 개발 · 검수용 (화면 밖에서) ═══════════
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
        static void Pump(int ms) { var end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); System.Threading.Thread.Sleep(15); } }
        // 화면 밖이지만 가장 가까운 모니터가 주 모니터인 곳 (다른 배율 모니터 쪽이면 그 배율로 다시 만들어짐)
        static Point Off
        {
            get
            {
                var v = SystemInformation.VirtualScreen; var p = Screen.PrimaryScreen.Bounds;
                var c = new[] { new Point(v.Left - 4000, p.Top), new Point(v.Right + 3000, p.Top), new Point(p.Left, v.Top - 4000), new Point(p.Left, v.Bottom + 3000) };
                foreach (var x in c) if (Screen.FromPoint(x).Primary) return x;
                return c[0];
            }
        }
        static void Snap(Form f, string path)
        {
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                using (var g = Graphics.FromImage(bmp)) { var h = g.GetHdc(); try { PrintWindow(f.Handle, h, 2 /*PW_RENDERFULLCONTENT*/); } finally { g.ReleaseHdc(h); } }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        /// <summary>--shot-setup &lt;폴더&gt; [--en]: 마법사 모든 단계 + 설정 페이지를 라이트 · 다크로, 화면 밖에 띄워 PNG 로 (아무것도 적용하지 않음)</summary>
        public static void Shots(string[] args)
        {
            DevShot.On = true;
            string dir = args[1]; Directory.CreateDirectory(dir);
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            bool en = args.Contains("--en");
            I18n.Init(en ? "en" : "ko");
            string keep = Kit.Get("theme", "auto");
            try
            {
                foreach (var th in new[] { "light", "dark", "claude-light" })
                {
                    Kit.Set("theme", th); Kit.ApplyTheme();
                    for (int i = 0; i < SetupWizard.Count; i++)
                    {
                        using (var w = new SetupWizard(i, new SetupWizard.State()) { NoActivate = true, StartPosition = FormStartPosition.Manual, Location = Off })
                        {
                            w.Show(); Pump(700);
                            Snap(w, Path.Combine(dir, "setup-" + (i + 1) + "-" + SetupWizard.StepKeys[i] + "-" + th + (en ? "-en" : "") + ".png"));
                            w.Close();
                        }
                        Pump(100);
                    }
                    MainForm.NoActivate = true; MainForm.Demo();
                    using (var m = new MainForm { StartPosition = FormStartPosition.Manual, Location = Off })
                    {
                        m.Show(); Pump(600);
                        m.ShowPage("settings"); Pump(800);
                        Snap(m, Path.Combine(dir, "settings-" + th + (en ? "-en" : "") + ".png"));
                        m.MarkRebuilding(); m.Close();
                    }
                    Pump(100);
                }
            }
            finally { Kit.Set("theme", keep == "auto" ? null : keep); }
        }

        /// <summary>--test-setup &lt;결과 파일&gt;: 포터블 사본에서만. 마법사를 화면 밖에 띄워 고르고 · 넘기고 · 적용되는지 확인 (시스템 설정은 바꾸지 않는 것만)</summary>
        public static int Test(string[] args)
        {
            var log = new List<string>();
            int pass = 0, fail = 0;
            void P(bool ok, string what) { log.Add((ok ? "PASS " : "FAIL ") + what); if (ok) pass++; else fail++; }
            string outFile = args[1];
            if (!Kit.Portable) { File.WriteAllText(outFile, "REFUSED: run from a portable copy (portable.txt next to the exe) so the real settings are not touched\n"); return 2; }
            DevShot.On = false;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            I18n.Init("ko"); Kit.ApplyTheme();
            Game.DryRun = true; Procs.DryRun = true;
            try
            {
                // 1) 처음 실행 판단
                bool empty = !Directory.EnumerateFileSystemEntries(Kit.DataDir).Any(x => Path.GetFileName(x) != "log.txt");
                Init();
                P(empty && Pending && !Done, "빈 데이터 폴더 → 처음 실행 (마법사 띄움)");
                Kit.Set("update.last", 1.0); Pending = false;
                P(UsedBefore(), "업데이트 확인 기록이 있으면 → 이전 버전 사용자 (마법사 없이)");
                Kit.Set("update.last", null);
                P(!UsedBefore(), "기록을 지우면 다시 처음 실행으로 봄");

                SetupWizard Open(int step, SetupWizard.State s)
                {
                    var w = new SetupWizard(step, s) { NoActivate = true, StartPosition = FormStartPosition.Manual, Location = Off };
                    w.Show(); Pump(300); return w;
                }
                KCheck Check(Control root, string text) => All(root).OfType<KCheck>().FirstOrDefault(c => c.Text == text || c.Text.StartsWith(text));
                var st = new SetupWizard.State();

                // 2) 모양: 고르지 않고 '다음' → 아무것도 안 바뀜
                var w0 = Open(0, st); w0.Next(); Pump(100);
                P(Kit.GetRaw("theme") == null && Kit.GetRaw("lang") == null && w0.Step == 1 && !st.LookChanged, "모양: 그대로 '다음' → 설정 안 바뀜");
                w0.Close(); w0.Dispose();
                // 다크 + English → 창을 다시 만들어 2단계로
                w0 = Open(0, st);
                Check(w0, Kit.ThemeLabel("dark")).Press(); Check(w0, "English").Press(); w0.Next(); Pump(100);
                P(Kit.Get("theme", "") == "dark" && Kit.Get("lang", "") == "en" && st.LookChanged && w0.Goto == 1 && I18n.En && T.Cur.Dark, "모양: 다크 · English → 저장 · 다시 만들어 2단계로");
                w0.Dispose();

                // 3) 영어: 모든 단계에 한글이 남지 않음
                for (int i = 0; i < SetupWizard.Count; i++)
                {
                    var w = Open(i, new SetupWizard.State());
                    var ko = All(w).Select(c => c is TCard tc ? I18n.T(tc.Title) + " " + I18n.T(tc.Subtitle ?? "") : c is TextBoxBase ? "" : I18n.T(c.Text ?? "")).Concat(new[] { I18n.T(w.Text) })
                        .Where(s => s != "한국어" && System.Text.RegularExpressions.Regex.IsMatch(s ?? "", "[가-힣]")).Distinct().ToList();
                    P(ko.Count == 0, "English " + (i + 1) + "단계 (" + SetupWizard.StepKeys[i] + ") 번역" + (ko.Count > 0 ? ": " + string.Join(" | ", ko) : ""));
                    w.Close(); w.Dispose();
                }
                Kit.Set("lang", "ko"); I18n.Init("ko");

                // 4) 시작: 건너뛰기 → 적용 안 됨, '다음' → 적용
                var w1 = Open(1, st);
                P(Check(w1, "Windows 에 로그인하면").Enabled == Kit.IsAdmin, "시작: 자동 실행은 관리자일 때만 고를 수 있음 (지금 관리자 " + (Kit.IsAdmin ? "O" : "X") + ")");
                Check(w1, "창을 닫으면").Press(); Check(w1, "자동으로 확인").Press();
                w1.Skip(); Pump(100);
                P(Kit.GetRaw("tray") == null && Kit.GetRaw("update.auto") == null && w1.Step == 2, "시작: 바꾸고 '건너뛰기' → 적용 안 됨");
                w1.Back(); Pump(100);
                Check(w1, "창을 닫으면").Press(); Check(w1, "자동으로 확인").Press();
                w1.Next(); Pump(100);
                P(Kit.GetRaw("tray") is bool tb && !tb && Kit.GetRaw("update.auto") is bool ub && !ub && w1.Step == 2, "시작: '이전' 으로 돌아가 바꾸고 '다음' → 알림 영역 · 자동 확인 끔");

                // 5) 게임 · 메모리: 프로필 · 프리셋 · 경고 (권장 최적화는 고르지 않음 = 시스템 그대로)
                All(w1).OfType<TInput>().First().Box.Text = "SetupTestGame";
                Check(w1, Presets.Names[2]).Press();   // 효율
                Check(w1, "메모리 경고").Press();
                var rec = Check(w1, "권장 최적화");
                P(rec == null || !rec.Checked, "게임 · 메모리: 권장 최적화는 기본 꺼짐");
                w1.Next(); Pump(100);
                var gp = Game.Of("SetupTestGame");
                P(gp != null && gp.Prio == "high" && gp.Power && gp.Clean && gp.Calm && !gp.Ifeo && !gp.Gpu && !gp.NoFso && File.Exists(Path.Combine(Kit.DataDir, "profiles.tsv")), "게임 · 메모리: 첫 게임 프로필 SetupTestGame.exe (높음 · 고성능 전원 · 대기 메모리 · 뒤에 있는 앱)");
                P(Presets.Current == "efficient" && !Alerts.On && w1.Step == 3, "게임 · 메모리: 자동 정리 '효율' · 메모리 경고 끔");

                // 6) 실험실: 시스템을 건드리지 않는 것(전체 화면 게임 자동 감지)만 켜 봄 → 바로 적용
                Check(w1, Labs.Name("autogame")).Press(); Pump(50);
                P(Labs.On("autogame"), "실험실: 🧪 전체 화면 게임 자동 감지 → 켜는 즉시 적용 (lab.autogame)");
                P(Labs.Ids.Where(Labs.SysTouch).All(id => !Labs.On(id)), "실험실: ⚠ 시스템 설정 실험 기능은 꺼진 그대로");
                w1.Next(); Pump(100);
                string sum = string.Join("\n", All(w1).OfType<Label>().Select(l => l.Text));
                P(w1.Step == 4 && sum.Contains("SetupTestGame") && sum.Contains(Presets.Names[2]) && sum.Contains(Labs.Name("autogame")) && sum.Contains("알림 영역"), "끝: 이번에 바꾼 것 요약");
                w1.Next(); Pump(100);
                P(w1.Goto == -1 && !w1.Visible, "끝: '시작하기' → 닫힘");
                w1.Dispose();

                // 7) 처음 설정 다시 · 'Esc' 로 닫기
                var w2 = Open(2, new SetupWizard.State());
                w2.PressKey(Keys.Escape); Pump(100);
                P(w2.Goto == -1 && !w2.Visible, "Esc → 닫기 (모두 건너뛰기)");
                w2.Dispose();
                var w3 = Open(0, new SetupWizard.State());
                w3.PressKey(Keys.Enter); Pump(100);
                P(w3.Step == 1, "Enter → 다음");
                w3.PressKey(Keys.Alt | Keys.Left); Pump(100);
                P(w3.Step == 0, "Alt+← → 이전");
                w3.Close(); w3.Dispose();

                // 8) 자동 실행 작업 XML (작업은 만들지 않음 — 형식만)
                var xd = new System.Xml.XmlDocument(); xd.LoadXml(AutoStart.Xml(@"PC\user&<x>", @"C:\Games & Apps\GameSup.exe").Replace("encoding=\"UTF-16\"", ""));
                var ns = new System.Xml.XmlNamespaceManager(xd.NameTable); ns.AddNamespace("t", "http://schemas.microsoft.com/windows/2004/02/mit/task");
                P(xd.SelectSingleNode("//t:Exec/t:Command", ns)?.InnerText == @"C:\Games & Apps\GameSup.exe" && xd.SelectSingleNode("//t:Exec/t:Arguments", ns)?.InnerText == "--tray"
                  && xd.SelectSingleNode("//t:Principal/t:RunLevel", ns)?.InnerText == "HighestAvailable" && xd.SelectSingleNode("//t:LogonTrigger/t:UserId", ns)?.InnerText == @"PC\user&<x>",
                  "자동 실행 작업 XML: 로그인 때 · 가장 높은 권한 · --tray (특수 문자 이스케이프)");
                P(!Kit.IsAdmin ? AutoStart.Set(true) != null && !AutoStart.On : true, "자동 실행: 관리자가 아니면 만들지 않음 (작업 없음 확인)");

                // 9) --tray: 창 없이 알림 영역으로 시작 → 열면 보임 · 숨은 채 다시 만들면 새 창도 숨김
                MainForm.NoActivate = true; MainForm.StartHidden = true;
                var m = new MainForm { StartPosition = FormStartPosition.Manual, Location = Off };
                m.Show(); Pump(400);
                bool hid = !m.Visible && m.IsHandleCreated && m.TrayShown;
                var m2 = new MainForm { StartPosition = FormStartPosition.Manual, Location = Off };   // 숨은 채 다시 만들기 (테마 바뀜 등) — RunGui 처럼 새 창을 띄우고 옛 창을 닫음
                m2.Show(); Pump(300);
                bool hid2 = !m2.Visible;
                m.MarkRebuilding(); m.Close(); m.Dispose();
                MainForm.ShowMain(); Pump(500);
                P(hid && hid2 && m2.Visible && m2.Page != null && m2.TrayShown == Kit.GetBool("tray", true), "--tray: 창 없이 알림 영역 아이콘으로 시작 · 숨은 채 다시 만들어도 숨김 · 알림 영역 '열기' → 첫 페이지" + (hid && hid2 && m2.Visible && m2.Page != null ? "" : " [" + hid + " " + hid2 + " " + m2.Visible + " " + m2.Page + "]"));
                m2.MarkRebuilding(); m2.Close(); m2.Dispose(); Pump(100);
                MainForm.StartHidden = true;
                var m3 = new MainForm { StartPosition = FormStartPosition.Manual, Location = Off };
                bool closed = false; m3.FormClosed += (s2, e2) => closed = true;
                m3.Show(); Pump(300);
                bool hid3 = !m3.Visible && m3.TrayShown;
                MainForm.ExitApp(); Pump(200);
                P(hid3 && closed && !m3.TrayShown, "--tray 로 숨은 채 '끝내기' → 창이 닫히고 알림 영역 아이콘도 사라짐");
                m3.Dispose();

                // 뒷정리 (포터블 사본의 시험 데이터)
                Labs.Set("autogame", false); Game.Profiles.Clear(); Game.Save();
            }
            catch (Exception ex) { P(false, "예외: " + ex); }
            log.Add("PASS " + pass + " · FAIL " + fail);
            File.WriteAllLines(outFile, log, new System.Text.UTF8Encoding(false));
            return fail == 0 ? 0 : 1;
        }
        static IEnumerable<Control> All(Control c) { foreach (Control k in c.Controls) { yield return k; foreach (var x in All(k)) yield return x; } }
    }

    /// <summary>처음 설정 창</summary>
    sealed class SetupWizard : ThemedForm
    {
        public sealed class State
        {
            public readonly List<string> Log = new List<string>();
            public bool LookChanged;
            public readonly Dictionary<string, bool> Labs0 = Labs.Ids.ToDictionary(id => id, Labs.On);
        }
        public static readonly string[] StepKeys = { "look", "start", "core", "labs", "done" };
        static readonly string[] Names = { "모양", "시작", "게임 · 메모리", "실험실", "끝" };
        public const int Count = 5;
        const int Last = Count - 1;

        readonly State _s;
        public int Step { get; private set; }
        /// <summary>닫은 뒤 열 단계 (-1 = 끝)</summary>
        public int Goto = -1;
        public bool NoActivate;
        protected override bool ShowWithoutActivation => NoActivate;

        readonly StepBar _bar;
        readonly Panel _mid;
        readonly KButton _later, _back, _skip, _next;
        Control _host;
        Action _apply;
        bool _restart;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        public SetupWizard(int step, State s)
        {
            T.DpiScale = T.FormScale(this);
            var t = T.Cur;
            _s = s;
            SuspendLayout();
            Text = Kit.Meta.Name + " — " + I18n.T("처음 설정");
            ShowMinMax = false; MinimizeBox = MaximizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { }
            var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(T.Dpi(800), wa.Width - 40), Math.Min(T.Dpi(660), wa.Height - 40));
            MinimumSize = new Size(Math.Min(T.Dpi(620), wa.Width - 40), Math.Min(T.Dpi(480), wa.Height - 40));
            KeyPreview = true;

            _bar = new StepBar { Names = Names, Dock = DockStyle.Fill };
            var top = new Panel { Dock = DockStyle.Top, Height = _bar.Height + T.Dpi(16), Padding = new Padding(T.Dpi(20), T.Dpi(12), T.Dpi(20), 0), BackColor = t.Window };
            top.Controls.Add(_bar);
            _mid = new Panel { Dock = DockStyle.Fill, BackColor = t.Window };
            var line = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = t.Border };
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = Math.Max(T.Fh(32) + T.Dpi(28), T.Ch(32) + T.Dpi(30)), BackColor = t.Window, Padding = new Padding(T.Dpi(24), T.Dpi(14), T.Dpi(20), T.Dpi(14)) };
            var left = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
            var right = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
            _later = new KButton("나중에 하기"); _back = new KButton("‹ 이전"); _skip = new KButton("건너뛰기"); _next = new KButton("다음 ›", BtnKind.Primary);
            _later.Click += (s2, e) => { Goto = -1; Close(); };
            _back.Click += (s2, e) => Back();
            _skip.Click += (s2, e) => Skip();
            _next.Click += (s2, e) => Next();
            left.Controls.Add(_later);
            right.Controls.Add(_back); right.Controls.Add(_skip); right.Controls.Add(_next);
            bottom.Controls.Add(left); bottom.Controls.Add(right);
            Controls.Add(_mid); Controls.Add(line); Controls.Add(bottom); Controls.Add(top);
            ResumeLayout(false);
            ShowStep(step);
            Shown += (s2, e) => { (_host?.Tag as Action)?.Invoke(); FocusFirst(); };
        }

        // ── 단계 이동 ──
        void ShowStep(int i)
        {
            Step = i; _apply = null; _restart = false;
            _bar.Cur = i; _bar.Invalidate();
            NoFlicker.Freeze(_mid, () =>
            {
                _mid.SuspendLayout();
                if (_host != null) { _mid.Controls.Remove(_host); _host.Dispose(); }
                _host = KitForm.CardHost(Build);
                _host.Dock = DockStyle.Fill;
                _mid.Controls.Add(_host);
                _mid.ResumeLayout(true);
                (_host.Tag as Action)?.Invoke();
            });
            _back.Visible = i > 0;
            _skip.Visible = i < Last;
            _later.Visible = i < Last;
            _next.Text = i == Last ? "시작하기" : "다음 ›";
            if (IsHandleCreated) FocusFirst();
        }
        void FocusFirst()
        {
            var first = All(_host).FirstOrDefault(c => (c is KCheck || c is TCombo || c is KButton) && c.Enabled && c.Visible);
            (first ?? _next).Focus();
        }
        static IEnumerable<Control> All(Control c) { foreach (Control k in c.Controls) { yield return k; foreach (var x in All(k)) yield return x; } }

        public void Next()
        {
            if (Step == Last) { Goto = -1; Close(); return; }
            try { _apply?.Invoke(); }
            catch (Exception ex) { Kit.Log("처음 설정 적용 실패: " + ex); Dialogs.Error(this, ex.Message); }
            if (_restart) { Goto = Step + 1; Close(); return; }   // 테마 · 언어가 바뀜 → 새 모양으로 다시 만들어 다음 단계
            ShowStep(Step + 1);
        }
        public void Skip() { if (Step < Last) ShowStep(Step + 1); }
        public void Back() { if (Step > 0) ShowStep(Step - 1); }
        public void PressKey(Keys k) { var m = new Message(); ProcessCmdKey(ref m, k); }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { Goto = -1; Close(); return true; }
            if (k == (Keys.Alt | Keys.Left)) { Back(); return true; }
            if (k == (Keys.Alt | Keys.Right)) { Next(); return true; }
            if (k == Keys.Enter)
            {
                var a = ActiveControl;
                if (a is KButton b) { b.Press(); return true; }
                if (a is TCombo) return base.ProcessCmdKey(ref msg, k);
                Next(); return true;
            }
            return base.ProcessCmdKey(ref msg, k);
        }

        void Log(string s) => _s.Log.Add(s);

        // ── 단계 내용 ──
        void Build(FlowLayoutPanel f)
        {
            switch (Step)
            {
                case 0: _apply = BuildLook(f); break;
                case 1: _apply = BuildStart(f); break;
                case 2: _apply = BuildCore(f); break;
                case 3: _apply = BuildLabs(f); break;
                default: BuildDone(f); break;
            }
        }

        static Label Sub(string s) => KitForm.Sub(s);
        static Label Warn(string s) => L.Color_(I18n.T(s), T.Cur.Warn);

        Action BuildLook(FlowLayoutPanel f)
        {
            KitForm.Header(f, I18n.T("모양"), I18n.T("테마와 언어를 고릅니다. '다음' 을 누르면 바로 바뀝니다."));
            var themes = Kit.ThemeChoices;
            string th0 = Kit.Get("theme", "auto"); if (!themes.Contains(th0)) th0 = null;
            var tc = new TCard("테마");
            var thr = themes.Select(k => new KCheck(Kit.ThemeLabel(k), true, "setup.theme") { Checked = k == (th0 ?? "auto") }).ToArray();
            KitForm.Full(tc, L.Row(thr));
            KitForm.Full(tc, Sub("기본은 '자동' — Windows 의 밝은/어두운 모드를 따라 심플 라이트 · 심플 다크로 바뀝니다."));
            f.Controls.Add(tc);

            var langs = new[] { "auto", "ko", "en" };
            var lnames = new[] { "자동 (Windows 언어)", "한국어", "English" };
            string lg0 = Kit.Get("lang", "auto"); if (!langs.Contains(lg0)) lg0 = "auto";
            var lc = new TCard("언어");
            var lgr = langs.Select((k, i) => new KCheck(lnames[i], true, "setup.lang") { Checked = k == lg0 }).ToArray();
            KitForm.Full(lc, L.Row(lgr));
            KitForm.Full(lc, Sub("자동은 Windows 표시 언어가 한국어면 한국어, 아니면 English 로 보입니다."));
            f.Controls.Add(lc);
            return () =>
            {
                int ti = Array.FindIndex(thr, x => x.Checked), li = Array.FindIndex(lgr, x => x.Checked);
                string th = ti < 0 ? th0 : themes[ti], lg = li < 0 ? lg0 : langs[li];
                bool thc = th != null && th != (th0 ?? "auto"), lgc = lg != lg0;
                if (!thc && !lgc) return;
                if (thc) Kit.Set("theme", th);
                if (lgc) Kit.Set("lang", lg);
                I18n.Init(Kit.Get("lang", "auto")); Kit.ApplyTheme();
                _s.LookChanged = true; _restart = true;
                if (thc) Log(I18n.T("테마") + ": " + I18n.T(Kit.ThemeLabel(th)));
                if (lgc) Log(I18n.T("언어") + ": " + I18n.T(lnames[li]));
            };
        }

        Action BuildStart(FlowLayoutPanel f)
        {
            var t = T.Cur;
            KitForm.Header(f, I18n.T("시작"), I18n.T("Windows 를 켤 때 · 창을 닫을 때 · 새 버전이 나왔을 때 어떻게 할지 고릅니다."));
            bool admin = Kit.IsAdmin || DevShot.On;
            bool as0 = AutoStart.On, tr0 = Kit.GetBool("tray", true), ua0 = Updater.AutoCheck, ui0 = Updater.AutoInstall;
            var c = new TCard("Windows 시작 · 알림 영역");
            var auto = new KCheck("Windows 에 로그인하면 GameSup 을 알림 영역에서 시작") { Checked = as0, Enabled = admin };
            var tray = new KCheck("창을 닫으면 알림 영역에서 계속 실행 (프로필 · 프리셋 · 규칙 · 경고가 있을 때)") { Checked = tr0 };
            KitForm.Full(c, auto);
            KitForm.Full(c, Sub("작업 스케줄러에 'GameSup' 작업을 만들어 관리자 권한으로 켭니다 (로그인할 때마다 권한 요청 창이 뜨지 않음). 창은 열지 않고 알림 영역 아이콘만 둡니다."));
            if (!Kit.IsAdmin && !DevShot.On) KitForm.Full(c, Warn("관리자 권한이 필요합니다."));
            KitForm.Full(c, tray);
            KitForm.Full(c, Sub("게임 프로필 · 자동 정리 프리셋 · 제한 규칙 · 메모리 경고는 GameSup 이 켜져 있을 때만 동작합니다."));
            f.Controls.Add(c);

            var u = new TCard("업데이트", "GitHub 릴리스에서 새 버전을 확인합니다");
            var ua = new KCheck("자동으로 확인 (하루 한 번)") { Checked = ua0 };
            var ui = new KCheck("받아 둔 새 버전을 창을 닫을 때 자동 설치") { Checked = ui0 };
            KitForm.Full(u, ua); KitForm.Full(u, ui);
            f.Controls.Add(u);
            return () =>
            {
                if (auto.Checked != as0 && auto.Enabled)
                {
                    var err = Kit.IsAdmin ? AutoStart.Set(auto.Checked) : I18n.T("관리자 권한이 필요합니다.");
                    if (err != null) Dialogs.Error(this, I18n.T("Windows 로그인 때 자동 실행을 바꾸지 못했습니다.") + "\n\n" + err);
                    else Log(I18n.T(auto.Checked ? "Windows 로그인 때 알림 영역에서 시작: 켬" : "Windows 로그인 때 알림 영역에서 시작: 끔"));
                }
                if (tray.Checked != tr0) { Kit.Set("tray", tray.Checked); MainForm.SyncTray(); Log(I18n.T(tray.Checked ? "창을 닫으면 알림 영역에서 계속: 켬" : "창을 닫으면 알림 영역에서 계속: 끔")); }
                if (ua.Checked != ua0) { Kit.Set("update.auto", ua.Checked); Log(I18n.T(ua.Checked ? "업데이트 자동 확인: 켬" : "업데이트 자동 확인: 끔")); }
                if (ui.Checked != ui0) { Kit.Set("update.install", ui.Checked); Log(I18n.T(ui.Checked ? "창을 닫을 때 자동 설치: 켬" : "창을 닫을 때 자동 설치: 끔")); }
            };
        }

        Action BuildCore(FlowLayoutPanel f)
        {
            KitForm.Header(f, I18n.T("게임 · 메모리"), I18n.T("GameSup 의 핵심 기능입니다. 보이는 값이 지금 설정이라, 그대로 넘기면 아무것도 바뀌지 않습니다."));
            // 첫 게임 프로필
            var gc = new TCard("첫 게임 프로필", "비워 두면 만들지 않습니다");
            var exe = new TInput(T.Dpi(260));
            try { SendMessage(exe.Box.Handle, 0x1501, (IntPtr)1, I18n.T("예: game.exe")); } catch { }
            string path = null;
            var browse = new KButton("찾아보기…");
            var pathL = L.Text("", true, 620); pathL.Visible = false;
            browse.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = I18n.T("실행 파일") + " (*.exe)|*.exe", Title = I18n.T("게임 실행 파일 고르기") })
                    if (d.ShowDialog(this) == DialogResult.OK) { path = d.FileName; exe.Box.Text = Path.GetFileName(path); pathL.Text = path; pathL.Visible = true; }
            };
            exe.Box.TextChanged += (s, e) => { if (path != null && !string.Equals(Path.GetFileName(path), exe.Box.Text.Trim(), StringComparison.OrdinalIgnoreCase)) { path = null; pathL.Visible = false; } };
            KitForm.Row(gc, "실행 파일", L.Row(exe, browse));
            KitForm.Full(gc, pathL);
            KitForm.Full(gc, Sub("게임이 실행되면 우선순위 '높음' · 게임 중 고성능 전원 관리 옵션 · 시작할 때 대기 메모리 비우기 · 뒤에 있는 앱 우선순위 낮추기를 자동으로 하고, 끝나면 원래대로 되돌립니다. 코어 · 그래픽 설정 등은 '게임 프로필' 페이지에서 고칩니다."));
            if (Game.Profiles.Count > 0) KitForm.Full(gc, Sub(I18n.F("이미 있는 프로필: {0}", string.Join(", ", Game.Profiles.Select(p => p.Exe)))));
            f.Controls.Add(gc);

            // 자동 정리 프리셋
            string pr0 = Presets.Current; int pi0 = Math.Max(0, Array.IndexOf(Presets.Ids, pr0));
            var pc = new TCard("자동 정리 프리셋", "GameSup 이 켜져 있는 동안 (창을 닫아도 알림 영역에서 계속)");
            var prs = Presets.Names.Select((n, i) => new KCheck(n, true, "setup.preset") { Checked = i == pi0 }).ToArray();
            var pd = L.Text(I18n.T(Presets.Descs[pi0]), true, 640);
            foreach (var r in prs) r.CheckedChanged += (s, e) => { int i = Array.FindIndex(prs, x => x.Checked); if (i >= 0) pd.Text = I18n.T(Presets.Descs[i]); };
            KitForm.Full(pc, L.Row(prs)); KitForm.Full(pc, pd);
            f.Controls.Add(pc);

            // 메모리 경고
            bool al0 = Alerts.On; int pct0 = Alerts.Percent;
            var ac = new TCard("메모리 경고");
            var al = new KCheck("메모리 경고 — 사용률이 기준을 넘거나 커밋이 한도에 가까우면 알림") { Checked = al0 };
            var opts = Alerts.Choices.Contains(pct0) ? Alerts.Choices : Alerts.Choices.Concat(new[] { pct0 }).OrderBy(x => x).ToArray();
            var pcb = new TCombo(110, opts.Select(x => (object)(x + "%")).ToArray()) { SelectedIndex = Math.Max(0, Array.IndexOf(opts, pct0)), Enabled = al0 };
            al.CheckedChanged += (s, e) => pcb.Enabled = al.Checked;
            KitForm.Full(ac, al);
            KitForm.Full(ac, L.Row(L.Text(I18n.T("기준"), false), pcb));
            f.Controls.Add(ac);

            // 권장 최적화 (기본 꺼짐 — 고르면 목록을 보여 주고 확인)
            var rec = Tweaks.All.Where(x => x.InRecommended && (!x.Admin || Kit.IsAdmin) && !x.IsOn).ToList();
            var oc = new TCard("권장 최적화");
            KCheck apply = null;
            if (rec.Count == 0) KitForm.Full(oc, L.Text(I18n.T("권장 설정이 모두 적용되어 있습니다."), true));
            else
            {
                apply = new KCheck(I18n.F("권장 최적화 {0}개 적용 (바꾸기 전 값은 백업 · 언제든 되돌리기)", rec.Count));
                KitForm.Full(oc, apply);
            }
            KitForm.Full(oc, Sub("효과가 확인됐고 위험이 낮은 항목만입니다 ('효과 논란' · '위험 높음' 은 빼고). 적용하기 전에 목록을 한 번 더 보여 줍니다. 일반 · 시스템 · 보안 페이지에서 하나씩 고를 수도 있습니다."));
            f.Controls.Add(oc);

            return () =>
            {
                string x = exe.Box.Text.Trim();
                if (x != "")
                {
                    if (!x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) x += ".exe";
                    if (Game.Of(Path.GetFileNameWithoutExtension(x)) != null) Log(I18n.F("게임 프로필 {0}: 이미 있어 그대로 둠", x));
                    else
                    {
                        var err = Game.Put(new Profile { Exe = x, Prio = "high", Affinity = 0, Power = true, Clean = true, Calm = true, Path = path });
                        Log(I18n.F("게임 프로필 추가: {0}", x) + (err != null ? " (" + err + ")" : ""));
                    }
                }
                int pi = Array.FindIndex(prs, r => r.Checked);
                if (pi >= 0 && pi != pi0) { Presets.Current = Presets.Ids[pi]; Log(I18n.T("자동 정리 프리셋") + ": " + I18n.T(Presets.Names[pi])); }
                if (al.Checked != al0) { Alerts.On = al.Checked; Log(I18n.T(al.Checked ? "메모리 경고: 켬" : "메모리 경고: 끔")); }
                if (al.Checked && pcb.SelectedIndex >= 0 && opts[pcb.SelectedIndex] != pct0) { Alerts.Percent = opts[pcb.SelectedIndex]; Log(I18n.F("메모리 경고 기준: {0}%", opts[pcb.SelectedIndex])); }
                if (apply != null && apply.Checked && MainForm.ApplyItems(this, rec, out var fails, out bool reboot))
                {
                    Log(I18n.F("권장 최적화 {0}개 적용", rec.Count - fails.Count) + (reboot ? " · " + I18n.T("일부는 다시 시작해야 반영") : ""));
                    if (fails.Count > 0) Log(I18n.F("{0}개 실패: {1}", fails.Count, string.Join(" / ", fails)));
                }
            };
        }

        Action BuildLabs(FlowLayoutPanel f)
        {
            var t = T.Cur;
            KitForm.Header(f, I18n.T("실험실"), I18n.T("아직 다듬는 중인 기능입니다. 모두 기본으로 꺼져 있습니다."));
            var w = new TCard("주의");
            var wl = L.Color_(I18n.T("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요."), t.Warn, true); wl.MaximumSize = new Size(T.Dpi(700), 0);
            KitForm.Full(w, wl);
            KitForm.Full(w, Sub("여기서 켜고 끄면 바로 적용됩니다. ⚠ 표시는 Windows 시스템 설정을 바꾸는 기능이라, 켤 때 무엇을 바꾸는지 경고 창이 한 번 더 뜹니다. 자세한 상태 · 멈출 앱 목록은 '실험실' 페이지에서 봅니다."));
            f.Controls.Add(w);
            var c = new TCard("실험 기능");
            foreach (var id in Labs.Ids)
            {
                string lid = id;
                bool need = Labs.SysTouch(id) && !Kit.IsAdmin && !DevShot.On;
                var on = new KCheck(Labs.Name(id)) { Checked = Labs.On(id), Enabled = Labs.Available(id) && !need };
                on.CheckedChanged += (s, e) =>
                {
                    if (on.Checked == Labs.On(lid)) return;
                    if (!MainForm.LabSwitch(this, lid, on.Checked)) on.Checked = Labs.On(lid);
                };
                KitForm.Full(c, on);
                var d = Sub(Labs.Desc(id)); d.Margin = new Padding(T.Dpi(26), 0, 0, T.Dpi(8)); d.MaximumSize = new Size(T.Dpi(660), 0);
                c.Body.Controls.Add(d, 0, c.Body.RowCount++); c.Body.SetColumnSpan(d, 2);
                if (need) { var n = Warn("관리자 권한이 필요합니다."); n.Margin = new Padding(T.Dpi(26), 0, 0, T.Dpi(8)); c.Body.Controls.Add(n, 0, c.Body.RowCount++); c.Body.SetColumnSpan(n, 2); }
                else if (!Labs.Available(id)) { var n = Warn("이 Windows 에서는 쓸 수 없습니다."); n.Margin = new Padding(T.Dpi(26), 0, 0, T.Dpi(8)); c.Body.Controls.Add(n, 0, c.Body.RowCount++); c.Body.SetColumnSpan(n, 2); }
            }
            f.Controls.Add(c);
            return null;
        }

        void BuildDone(FlowLayoutPanel f)
        {
            KitForm.Header(f, I18n.T("끝"), I18n.T("준비됐습니다. '시작하기' 를 누르면 GameSup 을 씁니다."));
            var lines = new List<string>(_s.Log);
            foreach (var id in Labs.Ids)
                if (_s.Labs0.TryGetValue(id, out bool was) && Labs.On(id) != was) lines.Add(I18n.T(Labs.On(id) ? "실험 기능 켬" : "실험 기능 끔") + ": " + I18n.T(Labs.Name(id)));
            var c = new TCard("이번에 바꾼 것");
            if (lines.Count == 0) KitForm.Full(c, L.Text(I18n.T("바꾼 것이 없습니다 — 지금 설정 그대로 시작합니다."), false, 680));
            else foreach (var l in lines) KitForm.Full(c, L.Text("· " + l, false, 680));
            f.Controls.Add(c);
            var n = new TCard("다음에");
            KitForm.Full(n, L.Text(I18n.T("· 게임 프로필 페이지에서 게임을 더 등록하면 실행할 때마다 우선순위 · 코어 · 전원 · 메모리를 자동으로 맞춥니다."), true, 680));
            KitForm.Full(n, L.Text(I18n.T("· 일반 · 시스템 · 보안 페이지에서 최적화 항목을 하나씩 보고 바꾸고 되돌릴 수 있습니다."), true, 680));
            KitForm.Full(n, L.Text(I18n.T("· 여기서 고른 것은 모두 설정에서 언제든 바꿀 수 있고, 설정 › 처음 설정 › '처음 설정 다시' 로 이 화면을 다시 열 수 있습니다."), true, 680));
            f.Controls.Add(n);
        }
    }
}
