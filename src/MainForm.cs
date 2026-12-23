using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace GOptiNow
{
    /// <summary>메모리 구성 막대 (사용 중 · 수정됨 · 대기 · 여유)</summary>
    sealed class StackBar : Control
    {
        public (long v, Color c, string label)[] Parts = new (long, Color, string)[0];
        public long Total;
        public StackBar(int w) { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Size = new Size(w, T.Dpi(54)); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics; Theme.HQ(g);
            var r = new Rectangle(0, 0, Width - 1, T.Dpi(22));
            using (var p = Theme.RoundRect(r, T.Dpi(7))) { using (var b = new SolidBrush(t.Surface2)) g.FillPath(b, p); g.SetClip(p); }
            float x = 0;
            foreach (var (v, c, _) in Parts)
            {
                if (v <= 0 || Total <= 0) continue;
                float w = (float)(v / (double)Total * r.Width);
                using (var b = new SolidBrush(c)) g.FillRectangle(b, x, 0, w + 0.5f, r.Height);
                x += w;
            }
            g.ResetClip();
            int lx = 0, ly = T.Dpi(30);
            foreach (var (v, c, label) in Parts)
            {
                if (v < 0) continue;
                using (var b = new SolidBrush(c)) g.FillEllipse(b, lx, ly + T.Dpi(4), T.Dpi(9), T.Dpi(9));
                string s = I18n.T(label) + " " + Kit.Size(v);
                TextRenderer.DrawText(g, s, t.Small, new Point(lx + T.Dpi(13), ly), t.SubText, TextFormatFlags.NoPadding);
                lx += T.Dpi(13) + TextRenderer.MeasureText(g, s, t.Small, Size.Empty, TextFormatFlags.NoPadding).Width + T.Dpi(16);
            }
        }
    }

    /// <summary>최근 사용량 그래프</summary>
    sealed class Spark : Control
    {
        public List<double> Values = new List<double>();
        public Spark(int w, int h) { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Size = new Size(w, h); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var t = T.Cur; var g = e.Graphics; Theme.HQ(g);
            var c = t.Accent;
            using (var p = new Pen(t.Border)) { for (int i = 1; i < 4; i++) { int y = Height * i / 4; g.DrawLine(p, 0, y, Width, y); } }
            if (Values.Count < 2) return;
            var pts = new List<PointF>();
            int n = Values.Count; float step = (Width - 2) / 299f;
            float x0 = Width - 1 - step * (n - 1);
            for (int i = 0; i < n; i++) pts.Add(new PointF(x0 + i * step, (float)(Height - 2 - Math.Min(1, Math.Max(0, Values[i])) * (Height - 4))));
            var fill = new List<PointF>(pts) { new PointF(pts.Last().X, Height), new PointF(pts[0].X, Height) };
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), Color.FromArgb(t.Dark ? 90 : 70, c), Color.FromArgb(0, c), 90f)) g.FillPolygon(b, fill.ToArray());
            using (var p = new Pen(c, T.Dpi(2))) g.DrawLines(p, pts.ToArray());
        }
    }

    public sealed class MainForm : KitForm
    {
        static NotifyIcon _tray;
        static bool _exit;
        static bool _demo;

        /// <summary>--tray: 창 없이 알림 영역 아이콘만으로 시작 (Windows 로그인 때 자동 실행)</summary>
        public static bool StartHidden;
        static MainForm _inst;   // 지금 창 (한 번도 보인 적 없으면 Application.OpenForms 에 없음)
        /// <summary>(개발) 화면 밖 캡처: 띄워도 다른 창의 포커스를 뺏지 않음</summary>
        public static bool NoActivate;
        protected override bool ShowWithoutActivation => NoActivate || base.ShowWithoutActivation;

        public MainForm() : base(1120, 760)
        {
            // 알림 영역에 숨어 있는 동안 창을 다시 만들면(Windows 테마가 바뀜 등) 새 창도 숨긴 채로
            var prev = _inst;
            if (prev != null && !prev.IsDisposed && !prev.Visible) StartHidden = true;
            _inst = this;
            AddPage("home", "한눈에", "\uE9D9", BuildHome);
            AddPage("user", "일반", "\uE77B", f => BuildTweaks(f, "user"));
            AddPage("system", "시스템", "\uE770", f => BuildTweaks(f, "system"));
            AddPage("security", "보안 · UAC", "\uEA18", f => BuildTweaks(f, "security"));
            AddFillPage("procs", "프로세스", "\uE9F5", BuildProcs);
            AddPage("profiles", "게임 프로필", "\uE7FC", BuildProfiles);
            AddPage("memory", "메모리", "\uE950", BuildMemory);
            AddPage("limits", "메모리 제한", "\uE9E9", BuildLimits);
            ExtraSettings = BuildMore;
            AddSettingsPage();
            AddPage("labs", "실험실", "\uE9CA", BuildLabs);
            Monitor.Updated += OnSample;
            Alerts.Fired += OnAlert;
            Game.Started += OnGame;
            FormClosed += (s, e) => { Monitor.Updated -= OnSample; Alerts.Fired -= OnAlert; Game.Started -= OnGame; };
            if (!Kit.IsAdmin && !DevShot.On) Shown += (s, e) => Banner("관리자 권한이 없어 시스템 · 보안 설정과 메모리 정리가 꺼져 있습니다.", ("닫기", () => Banner(null), false));
            SetupTray();
            Shown += (s, e) => { if (Setup.Pending && !DevShot.On) { Setup.Pending = false; BeginInvoke(new Action(RunSetup)); } };
        }

        /// <summary>처음 설정 마법사 (처음 실행 · 설정 › 처음 설정 다시)</summary>
        internal void RunSetup()
        {
            if (IsDisposed) return;
            bool look = Setup.Run(this);
            if (IsDisposed) return;
            if (look) { MarkRebuilding(); Kit.RequestRebuild(); } else RefreshPage();
        }

        internal bool TrayShown => _tray != null && _tray.Visible;
        internal void HideTray() { if (_tray != null) _tray.Visible = false; }

        protected override void SetVisibleCore(bool value)
        {
            if (value && StartHidden)
            {
                StartHidden = false;
                if (!IsHandleCreated) CreateHandle();
                _tray.Icon = Icon; _tray.Visible = true;
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        // ── 알림 영역 ──
        static bool TrayOn => Kit.GetBool("tray", true);
        /// <summary>알림 영역 아이콘은 '계속 실행' 을 켜 두면 늘 보임 (창을 열고 닫을 때마다 사라졌다 생기지 않게)</summary>
        internal static void SyncTray(bool windowOpen = true) { if (_tray != null && !DevShot.On) _tray.Visible = TrayOn || !windowOpen; }
        void SetupTray()
        {
            if (_tray != null) return;
            _tray = new NotifyIcon { Icon = Icon, Text = "GOptiNow", Visible = false }; NoFlicker.KeepTrayIcon(_tray); SyncTray();
            var m = new ContextMenuStrip { Renderer = new TMenuRenderer() };
            m.Items.Add(I18n.T("열기"), null, (s, e) => ShowMain());
            m.Items.Add(I18n.T("메모리 지금 정리"), null, (s, e) => Task.Run(() => Mem.Clean(true, true, true, false, false, false)));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(I18n.T("끝내기"), null, (s, e) => ExitApp());
            _tray.ContextMenuStrip = m;
            _tray.DoubleClick += (s, e) => ShowMain();
        }
        // --tray 로 시작해 한 번도 보인 적 없는 창은 Application.OpenForms 에 없으므로 _inst 로 찾음
        internal static void ShowMain() { var f = _inst != null && !_inst.IsDisposed ? _inst : Application.OpenForms.OfType<MainForm>().FirstOrDefault(); if (f == null) return; f.Show(); f.WindowState = FormWindowState.Normal; f.Activate(); SyncTray(); }
        internal static void ExitApp()
        {
            _exit = true; _tray.Visible = false; Game.EndBoost();
            var all = Application.OpenForms.Cast<Form>().ToList();
            if (_inst != null && !_inst.IsDisposed && !all.Contains(_inst)) all.Add(_inst);
            foreach (Form f in all) f.Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (Rebuilding) { base.OnFormClosing(e); return; }   // 테마 · 언어 · 배율로 창을 다시 만드는 중: 숨기지도, 게임 부스트를 끝내지도 않음
            bool busy = Game.Profiles.Count > 0 || Labs.On("autogame") || Kit.IsAdmin && (Presets.Current != "off" || Procs.Rules.Count > 0) || Alerts.On || AutoStart.On;
            if (!_exit && e.CloseReason == CloseReason.UserClosing && TrayOn && busy)
            {
                e.Cancel = true; Hide();
                _tray.Icon = Icon; _tray.Visible = true;
                if (!Kit.GetBool("tray.told", false)) { Kit.Set("tray.told", true); _tray.ShowBalloonTip(4000, "GOptiNow", I18n.T("알림 영역에서 게임 프로필 · 자동 정리 · 경고를 계속합니다. 끝내려면 아이콘을 오른쪽 클릭하세요."), ToolTipIcon.Info); }
            }
            else if (!e.Cancel) Game.EndBoost();
            base.OnFormClosing(e);
        }

        void OnAlert(string msg)
        {
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed) return;
                    if (Visible && WindowState != FormWindowState.Minimized)
                        Banner(msg.Replace("\n", "   ·   "), ("프로세스 보기", () => { Banner(null); ShowPage("procs"); }, true), ("닫기", () => Banner(null), false));
                    else
                    {
                        bool was = _tray.Visible; _tray.Icon = Icon; _tray.Visible = true;
                        _tray.ShowBalloonTip(8000, I18n.T("메모리 경고"), msg, ToolTipIcon.Warning);
                        if (!was) { var tm = new Timer { Interval = 12000 }; tm.Tick += (s, e) => { tm.Dispose(); if (Visible) SyncTray(); }; tm.Start(); }
                    }
                }));
            }
            catch { }
        }
        void OnGame(string name) { try { BeginInvoke(new Action(() => { if (!IsDisposed && Page == "home") RefreshPage(); })); } catch { } }

        Action _live;
        void OnSample()
        {
            if (IsDisposed || !Visible) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed) _live?.Invoke(); })); } catch { }
        }
        protected override void OnLeavePage(string key) { _live = null; }

        static Label Bold(string s) => new Label { Text = s, AutoSize = true, Font = T.Cur.Bold, ForeColor = T.Cur.Text, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(8), T.Dpi(12), 0) };

        // ═══════════ 한눈에 ═══════════
        void BuildHome(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "한눈에", "게임에 중요한 Windows 설정 · 메모리 · 프로세스를 한 곳에서 보고 바꾸고 되돌립니다.");

            var rec = Tweaks.All.Where(x => x.InRecommended && (!x.Admin || Kit.IsAdmin)).ToList();
            int on = rec.Count(x => x.IsOn), bk = Tweaks.All.Count(x => x.HasBackup);
            var opt = new TCard("최적화", I18n.F("권장 {0}개 중 {1}개 적용됨 · 백업 {2}개", rec.Count, on, bk));
            foreach (var c in Tweaks.Cats)
            {
                var items = Tweaks.All.Where(x => x.Cat == c && !x.Info && x.Available).ToList();
                var r = items.Where(x => x.InRecommended).ToList();
                Row(opt, Tweaks.CatName(c), L.Text(I18n.F("권장 {0}/{1} · 선택 · 효과 논란 항목 {2}개 중 {3}개 켜짐", r.Count(x => x.IsOn), r.Count, items.Count - r.Count, items.Where(x => !x.InRecommended).Count(x => x.IsOn))));
            }
            var applyRec = new TButton("권장 설정 모두 적용", BtnKind.Primary, "");
            var revertAll = new TButton("전부 되돌리기", BtnKind.Normal, "");
            applyRec.Enabled = rec.Any(x => !x.IsOn); revertAll.Enabled = bk > 0;
            applyRec.Click += (s, e) => ApplyMany(rec.Where(x => !x.IsOn).ToList());
            revertAll.Click += (s, e) => RevertAllUi();
            Full(opt, Actions(applyRec, revertAll));
            Full(opt, Sub("권장 = 효과가 확인됐고 위험이 낮은 항목입니다. '효과 논란' · '위험 높음' 항목은 포함하지 않고, 각 영역 페이지에서 직접 고를 수 있습니다. 바꾸기 전 값은 모두 백업되어 언제든 되돌릴 수 있습니다."));
            f.Controls.Add(opt);

            var pc = new TCard("이 PC");
            Pw.Active(out var plan);
            Row(pc, "전원 관리 옵션", L.Text(plan ?? "?"));
            Row(pc, "게임 모드", L.Text(I18n.T(Tweaks.Find("gamemode").IsOn ? "켜짐" : "꺼짐 또는 기본값")));
            Row(pc, "GPU 예약 (HAGS)", L.Text(I18n.T(Tweaks.Find("hags").IsOn ? "켜짐" : "꺼짐 또는 기본값")));
            Row(pc, "메모리 무결성", L.Text(I18n.T(DevGuard.HvciRunning ? "실행 중" : "꺼짐")));
            Row(pc, "CPU", L.Text(I18n.F("논리 프로세서 {0}개", Environment.ProcessorCount) + (Tweaks.HasBattery ? I18n.T(" · 배터리 있음") : "")));
            f.Controls.Add(pc);

            var gm = new TCard("게임 프로필", Game.Profiles.Count == 0 ? I18n.T("아직 프로필이 없습니다. 게임을 등록하면 실행할 때마다 우선순위 · 코어 · 전원 · 메모리를 자동으로 맞춥니다.") : null);
            if (Game.Profiles.Count > 0)
            {
                Row(gm, "등록", L.Text(string.Join(", ", Game.Profiles.Select(p => p.Exe))));
                var wk = Sessions.Recent.Where(x => x.Start > DateTime.Now.AddDays(-7)).ToList();
                if (wk.Count > 0) Row(gm, "최근 7일", L.Text(I18n.F("{0}번 · {1}", wk.Count, Sessions.Dur(TimeSpan.FromTicks(wk.Sum(x => x.Length.Ticks))))));
                Row(gm, "지금 실행 중", L.Color_(Game.Running.Count > 0 ? string.Join(", ", Game.Running) : I18n.T("없음"), Game.Running.Count > 0 ? t.Good : t.SubText, Game.Running.Count > 0));
            }
            var go = new TButton("프로필 관리", BtnKind.Normal, ""); go.Click += (s, e) => ShowPage("profiles");
            Full(gm, go);
            f.Controls.Add(gm);

            var mem = new TCard("메모리");
            var big = L.Text(""); big.Font = t.Bold;
            var bar = new StackBar(T.Dpi(620));
            var clean = new TButton("대기 메모리 비우기", BtnKind.Normal, ""); clean.Enabled = Kit.IsAdmin;
            var res = L.Text("", true);
            clean.Click += async (s, e) => { clean.Enabled = false; var r = await Task.Run(() => Mem.Clean(false, false, true, false, false, false)); if (res.IsDisposed) return; res.Text = I18n.F("{0} 확보", Kit.Size(r.Freed)); clean.Enabled = true; Monitor.Sample(); };
            var more = new TButton("자세히", BtnKind.Normal, ""); more.Click += (s, e) => ShowPage("memory");
            Full(mem, big); Full(mem, bar); Full(mem, L.Row(clean, more, res));
            f.Controls.Add(mem);
            void Update()
            {
                var s = Monitor.Status; if (s == null) return;
                big.Text = I18n.F("{0} / {1} 사용 중 ({2}%)", Kit.Size(s.InUse), Kit.Size(s.Total), (int)Math.Round(s.UsedRatio * 100));
                bar.Total = s.Total; bar.Parts = MemParts(s); bar.Invalidate();
            }
            Update(); _live = Update;
        }

        static (long, Color, string)[] MemParts(MemStatus s)
        {
            var t = T.Cur;
            var parts = new List<(long, Color, string)> { (s.InUse - Math.Max(0, s.Modified), t.Accent, "사용 중") };
            if (s.Modified >= 0) parts.Add((s.Modified, Kit.Mix(t.Accent, t.Warn, 0.7), "수정됨"));
            if (s.Standby >= 0) { parts.Add((s.Standby, Kit.Mix(t.Surface2, t.Accent, 0.35), "대기 (캐시)")); parts.Add((s.Free, t.Surface2, "여유")); }
            else parts.Add((s.Available, t.Surface2, "사용 가능"));
            return parts.ToArray();
        }

        // ── 여러 항목 적용 · 전부 되돌리기 ──
        /// <summary>여러 항목 적용 (목록 확인 → 진행 창). 취소하면 false</summary>
        internal static bool ApplyItems(IWin32Window owner, List<Tweak> items, out List<string> fails, out bool reboot)
        {
            var fl = new List<string>(); bool rb = false;
            fails = fl; reboot = false;
            if (items.Count == 0) return false;
            string list = string.Join("\n", items.Select(x => "· " + I18n.T(x.Name) + (x.Reboot ? I18n.T(" (다시 시작 필요)") : "")));
            if (!Dialogs.Confirm(owner, I18n.F("다음 {0}개 항목을 적용합니다. 바꾸기 전 값은 백업됩니다.", items.Count) + "\n\n" + list, "적용", "취소")) return false;
            Dialogs.Progress(owner, I18n.T("적용 중"), async (prog, ct) =>
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var x = items[i]; prog(i / (double)items.Count, I18n.T(x.Name));
                    var e = await Task.Run(() => Tweaks.Apply(x));
                    if (e != null) fl.Add(I18n.T(x.Name) + ": " + e); else rb |= x.Reboot;
                }
            }, false);
            reboot = rb;
            return true;
        }

        void ApplyMany(List<Tweak> items)
        {
            if (!ApplyItems(this, items, out var fails, out bool reboot)) return;
            RefreshPage();
            Banner(fails.Count > 0 ? I18n.F("{0}개 실패: {1}", fails.Count, string.Join(" / ", fails)) : reboot ? I18n.T("적용했습니다. 일부 항목은 다시 시작해야 반영됩니다.") : I18n.T("적용했습니다."), ("닫기", () => Banner(null), false));
        }

        void RevertAllUi()
        {
            int n = Tweaks.All.Count(x => x.HasBackup);
            if (n == 0 || !Dialogs.Confirm(this, I18n.F("백업해 둔 {0}개 항목을 모두 원래 값으로 되돌립니다.", n), "전부 되돌리기", "취소")) return;
            (int ok, List<string> fails) r = (0, null);
            Dialogs.Progress(this, I18n.T("되돌리는 중"), async (prog, ct) => { r = await Task.Run(() => Tweaks.RevertAll()); }, false);
            RefreshPage();
            Banner(r.fails != null && r.fails.Count > 0 ? I18n.F("{0}개 되돌림 · 실패: {1}", r.ok, string.Join(" / ", r.fails)) : I18n.F("{0}개 항목을 원래 값으로 되돌렸습니다.", r.ok), ("닫기", () => Banner(null), false));
        }

        // ═══════════ 최적화 항목 페이지 ═══════════
        void BuildTweaks(FlowLayoutPanel f, string cat)
        {
            var t = T.Cur;
            string desc = cat == "user" ? "내 계정에만 적용되는 설정입니다 (관리자 권한 필요 없음)." : cat == "system" ? "PC 전체에 적용되는 설정입니다 (관리자). 전원 · 타이머 · 네트워크 · 서비스 · 멀티미디어 스케줄러." : "보안과 맞바꾸는 설정입니다 (관리자). 효과와 위험을 읽고 고르세요.";
            Header(f, Tweaks.CatName(cat), desc);
            var items = Tweaks.All.Where(x => x.Cat == cat).ToList();
            var rec = items.Where(x => x.InRecommended && (!x.Admin || Kit.IsAdmin) && !x.IsOn).ToList();
            var bks = items.Where(x => x.HasBackup).ToList();
            var bar = new TCard(null);
            var a = new TButton("이 영역 권장 적용", BtnKind.Primary, ""); a.Enabled = rec.Count > 0; a.Click += (s, e) => ApplyMany(rec);
            var r = new TButton("이 영역 되돌리기", BtnKind.Normal, ""); r.Enabled = bks.Count > 0;
            r.Click += (s, e) =>
            {
                if (!Dialogs.Confirm(this, I18n.F("이 영역에서 백업해 둔 {0}개 항목을 원래 값으로 되돌립니다.", bks.Count), "되돌리기", "취소")) return;
                var fails = bks.AsEnumerable().Reverse().Select(x => (x, e2: Tweaks.Revert(x))).Where(z => z.e2 != null).Select(z => I18n.T(z.x.Name) + ": " + z.e2).ToList();
                RefreshPage();
                if (fails.Count > 0) Banner(string.Join(" / ", fails), ("닫기", () => Banner(null), false));
            };
            Full(bar, Actions(a, r, L.Text(I18n.F("권장 · 바꿀 수 있음 {0}개 · 백업 {1}개", rec.Count, bks.Count), true)));
            f.Controls.Add(bar); if (t.Claude) bar.Visible = false;   // 단추는 아래 막대에 있으므로 빈 절을 남기지 않음

            void Section(string title, IEnumerable<Tweak> xs)
            {
                var l = xs.ToList(); if (l.Count == 0) return;
                f.Controls.Add(new Label { Text = I18n.T(title), AutoSize = true, Tag = "full", Font = t.Claude ? t.Lead : t.Bold, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(10), 0, T.Dpi(6)) });
                foreach (var x in l) f.Controls.Add(TweakCard(x));
            }
            Section("권장", items.Where(x => x.Rec && !x.Unsure));
            Section("선택", items.Where(x => !x.Rec && !x.Unsure));
            Section("효과 논란 — 표시만 하고 기본은 꺼 둡니다", items.Where(x => x.Unsure));
        }

        Control TweakCard(Tweak x)
        {
            var t = T.Cur;
            bool avail = x.Available, on = avail && x.IsOn, bk = x.HasBackup, can = !x.Admin || Kit.IsAdmin;
            var flags = new List<string>();
            if (x.Reboot) flags.Add("다시 시작 필요"); if (x.SignOut) flags.Add("로그아웃 후 반영"); if (x.Admin) flags.Add("관리자");
            var c = new TCard(x.Name, flags.Count > 0 ? string.Join(" · ", flags.Select(I18n.T)) : null);
            Full(c, Sub(x.Desc));
            if (x.Note != null) { var n = Sub(I18n.T("주의: ") + I18n.T(x.Note)); n.ForeColor = x.Risk == Risk.High ? t.Danger : t.Warn; Full(c, n); }
            if (!avail) { Full(c, L.Color_(I18n.T("이 PC 에는 해당하지 않습니다."), t.SubText)); return c; }
            Row(c, "지금", L.Color_(x.NowText, on && !x.Info && can ? t.Good : t.Text));
            Row(c, x.Unsure ? "바꾸면" : "권장", L.Text(x.WantText));
            Row(c, "위험도", L.Color_(I18n.T(Tweaks.RiskName(x.Risk)) + (x.Unsure ? I18n.T(" · 효과 논란") : x.Rec ? I18n.T(" · 권장") : ""), x.Risk == Risk.High ? t.Danger : x.Risk == Risk.Mid ? t.Warn : t.SubText));
            var btns = new List<Control>();
            if (!x.Info)
            {
                if (!on) { var b = new TButton(x.Rec && !x.Unsure ? "적용" : "바꾸기", x.Rec && !x.Unsure ? BtnKind.Primary : BtnKind.Normal, ""); b.Enabled = can; b.Click += (s, e) => ApplyOne(x); btns.Add(b); }
                if (bk) { var b = new TButton("되돌리기", BtnKind.Normal, ""); b.Enabled = can; b.Click += (s, e) => RevertOne(x); btns.Add(b); }
                if (on && !bk) btns.Add(L.Text(I18n.T("이미 이 값입니다 (GOptiNow 가 바꾼 것이 아니라 되돌릴 백업 없음)"), true));
            }
            if (x.OpenTarget != null) { var b = new TButton("Windows 설정 열기", BtnKind.Normal, ""); b.Click += (s, e) => Kit.Open(x.OpenTarget); btns.Add(b); }
            if (btns.Count > 0) Full(c, L.Row(btns.ToArray()));
            return c;
        }

        void ApplyOne(Tweak x)
        {
            if (x.Unsure || x.Risk == Risk.High)
            {
                string msg = I18n.T(x.Name) + "\n\n" + (x.Note != null ? I18n.T(x.Note) + "\n\n" : "") + I18n.T(x.Risk == Risk.High ? "위험도가 높은 항목입니다. 그래도 바꿀까요? (원래 값은 백업됩니다)" : "효과가 확실하지 않은 항목입니다. 직접 비교해 볼 때만 쓰세요. 바꿀까요? (원래 값은 백업됩니다)");
                if (!Dialogs.Confirm(this, msg, "바꾸기", "취소", x.Risk == Risk.High)) return;
            }
            string err = null;
            Dialogs.Progress(this, I18n.T("적용 중"), async (prog, ct) => { prog(0.3, I18n.T(x.Name)); err = await Task.Run(() => Tweaks.Apply(x)); }, false);
            RefreshPage();
            Banner(err != null ? I18n.F("{0}: {1}", I18n.T(x.Name), err) : x.Reboot ? I18n.F("{0} — 다시 시작하면 반영됩니다.", I18n.T(x.Name)) : x.SignOut ? I18n.F("{0} — 로그아웃 후 다시 로그인하면 반영됩니다.", I18n.T(x.Name)) : I18n.F("{0} — 적용했습니다.", I18n.T(x.Name)), ("닫기", () => Banner(null), false));
        }

        void RevertOne(Tweak x)
        {
            string err = null;
            Dialogs.Progress(this, I18n.T("되돌리는 중"), async (prog, ct) => { prog(0.3, I18n.T(x.Name)); err = await Task.Run(() => Tweaks.Revert(x)); }, false);
            RefreshPage();
            Banner(err != null ? I18n.F("{0}: {1}", I18n.T(x.Name), err) : I18n.F("{0} — 원래 값으로 되돌렸습니다.", I18n.T(x.Name)), ("닫기", () => Banner(null), false));
        }

        // ═══════════ 프로세스 ═══════════
        Control ListFrame(string title, string desc, TList list, out FlowLayoutPanel tools, out Label status)
        {
            var t = T.Cur;
            var p = new Panel { BackColor = t.Window, Padding = new Padding(T.Dpi(28), T.Dpi(20), T.Dpi(20), T.Dpi(14)) };
            var head = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = t.Window };
            Header(head, title, desc);
            var tl = tools = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = t.Window, Margin = new Padding(0, 0, 0, T.Dpi(10)) };
            head.Controls.Add(tl);
            status = new Label { Dock = DockStyle.Bottom, Height = T.Fh(30), ForeColor = t.SubText, BackColor = t.Window, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            var frame = new Panel { Dock = DockStyle.Fill, BackColor = t.Border, Padding = new Padding(1) };
            list.Dock = DockStyle.Fill; list.SetRowHeight(30);
            frame.Controls.Add(list);
            p.Controls.Add(frame); p.Controls.Add(status); p.Controls.Add(head);
            p.Resize += (s, e) => tl.MaximumSize = new Size(Math.Max(100, p.ClientSize.Width - p.Padding.Horizontal), 0);
            return p;
        }

        sealed class Group { public string Name; public List<PInfo> Ps; public long Priv; public string Prio; public long Aff; }
        static bool _winOnly = true;
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
        static HashSet<int> WindowPids()
        {
            var s = new HashSet<int>();
            EnumWindows((h, l) => { if (IsWindowVisible(h) && GetWindowTextLength(h) > 0 && GetWindow(h, 4 /*OWNER*/) == IntPtr.Zero) { GetWindowThreadProcessId(h, out int pid); s.Add(pid); } return true; }, IntPtr.Zero);
            return s;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        Control BuildProcs()
        {
            var t = T.Cur;
            var list = new TList();
            list.Col("이름", 230).Col("CPU 우선순위", 120).Col("코어 (선호도)", 170).Col("메모리", 100, 1).Col("개수 · PID", 90, 1).Col("게임 프로필", 160);
            var page = ListFrame("프로세스", "CPU 우선순위 · 쓸 코어 · 메모리. 오른쪽 클릭으로 바꾸거나 게임 프로필을 만듭니다 (바꾼 값은 그 프로세스가 끝나면 사라짐).", list, out var tools, out var status);
            var win = new TCheck("창이 있는 앱만") { Checked = _winOnly };
            var search = new TInput(T.Dpi(220));
            tools.Controls.Add(win); tools.Controls.Add(search);
            try { SendMessage(search.Box.Handle, 0x1501, (IntPtr)1, I18n.T("이름으로 찾기")); } catch { }
            list.Sortable = true;
            int tick = 0;
            void Fill()
            {
                var ps = Monitor.Processes; var st = Monitor.Status;
                if (ps == null || st == null) return;
                var wp = _winOnly ? WindowPids() : null;
                string q = search.Box.Text.Trim();
                var rows = new List<TRow>();
                foreach (var g in ps.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (q != "" && g.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (wp != null && !g.Any(p => wp.Contains(p.Pid))) continue;
                    var first = g.OrderByDescending(p => p.PrivateWs).First();
                    var gr = new Group { Name = g.Key, Ps = g.ToList(), Priv = g.Sum(x => x.PrivateWs), Prio = Cpu.Priority(first.Pid), Aff = Cpu.Affinity(first.Pid) };
                    var pr = Game.Of(g.Key);
                    rows.Add(new TRow(gr, g.Key, gr.Prio == null ? "—" : I18n.T(Cpu.Name(gr.Prio)), gr.Aff == 0 ? "—" : Cpu.MaskText(gr.Aff), Kit.Size(gr.Priv), gr.Ps.Count > 1 ? I18n.F("{0}개", gr.Ps.Count) : first.Pid.ToString(), pr != null ? I18n.T("있음") : "")
                    { Fore = pr != null ? t.Accent : (Color?)null }.K(g.Key, Array.IndexOf(Cpu.Ids, gr.Prio ?? ""), gr.Aff, gr.Priv, gr.Ps.Count, pr != null ? 1 : 0));
                }
                if (list.Rows.Count == 0) rows.Sort((a, b) => ((long)b.Keys[3]).CompareTo((long)a.Keys[3]));
                int top = list.TopItem?.Index ?? 0;
                list.SetRows(rows);
                try { if (top > 0 && top < rows.Count) list.TopItem = list.Items[top]; } catch { }
                status.Text = I18n.F("{0}개 표시 · 전체 프로세스 {1}개 · 논리 프로세서 {2}개", rows.Count, ps.Count, Environment.ProcessorCount);
            }
            win.CheckedChanged += (s, e) => { _winOnly = win.Checked; list.SetRows(new TRow[0]); Fill(); };
            search.Box.TextChanged += (s, e) => Fill();
            list.RowMenu = r => ProcMenu((Group)r.Tag);
            list.RowActivated += r => { var p = ((Group)r.Tag).Ps[0]; if (p.Path != null) Kit.Reveal(p.Path); };
            Fill();
            _live = () => { if (++tick % 3 == 0) Fill(); };
            return page;
        }

        ContextMenuStrip ProcMenu(Group g)
        {
            var m = new ContextMenuStrip();
            var pr = new ToolStripMenuItem(I18n.T("CPU 우선순위"));
            for (int i = 0; i < Cpu.Ids.Length; i++)
            {
                string id = Cpu.Ids[i];
                var it = new ToolStripMenuItem(I18n.T(Cpu.Names[i])) { Checked = g.Prio == id };
                it.Click += (s, e) => { int n = g.Ps.Count(p => Cpu.SetPriority(p.Pid, id)); Banner(I18n.F("{0}: {1}개 프로세스를 '{2}' 로 바꿨습니다.", g.Name, n, I18n.T(Cpu.Name(id))) + (n < g.Ps.Count ? I18n.T(" (일부는 권한이 없어 못 바꿈)") : ""), ("닫기", () => Banner(null), false)); Monitor.Sample(); };
                pr.DropDownItems.Add(it);
            }
            m.Items.Add(pr);
            m.Items.Add(I18n.T("코어 고르기 (선호도)…"), null, (s, e) =>
            {
                long mask = PickCores(g.Aff == 0 ? Cpu.AllMask : g.Aff, g.Name); if (mask == 0) return;
                int n = g.Ps.Count(p => Cpu.SetAffinity(p.Pid, mask));
                Banner(I18n.F("{0}: {1}개 프로세스 → {2}", g.Name, n, Cpu.MaskText(mask)), ("닫기", () => Banner(null), false)); Monitor.Sample();
            });
            m.Items.Add(I18n.T("게임 프로필 만들기…"), null, (s, e) => { _newExe = g.Name + ".exe"; ShowPage("profiles"); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(I18n.T("작업 집합 비우기"), null, (s, e) => { int n = g.Ps.Count(p => Procs.Trim(p.Pid)); Banner(I18n.F("{0}: {1}개 프로세스의 작업 집합을 비웠습니다.", g.Name, n), ("닫기", () => Banner(null), false)); Monitor.Sample(); });
            m.Items.Add(I18n.T("메모리 제한 규칙 만들기…"), null, (s, e) => { _newRuleExe = g.Name + ".exe"; _newRuleMb = (int)Math.Max(64, g.Ps.Max(p => p.PrivateWs) / 1048576 / 64 * 64); ShowPage("limits"); });
            m.Items.Add(I18n.T("파일 위치 열기"), null, (s, e) => { var p = g.Ps.FirstOrDefault(x => x.Path != null); if (p != null) Kit.Reveal(p.Path); });
            m.Items.Add(I18n.T("끝내기"), null, (s, e) =>
            {
                if (!Dialogs.Confirm(this, I18n.F("{0} ({1}개 프로세스)를 끝냅니다. 저장하지 않은 내용은 사라집니다.", g.Name, g.Ps.Count), "끝내기", "취소", true)) return;
                foreach (var p in g.Ps) Procs.Kill(p.Pid);
                Monitor.Sample();
            });
            return m;
        }

        /// <summary>코어 고르기 창. 0 = 취소</summary>
        long PickCores(long cur, string name)
        {
            long result = 0;
            var checks = new List<TCheck>();
            int r = Dialogs.Custom(this, I18n.F("{0} — 쓸 CPU 코어", name), I18n.T("고른 논리 프로세서에서만 실행됩니다. CPU 0 은 Windows 인터럽트를 많이 처리해, 빼면 게임이 조금 매끄러워지기도 합니다."), new[] { "적용", "취소" }, box =>
            {
                var grid = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(T.Dpi(520), 0), BackColor = Color.Transparent };
                for (int i = 0; i < Cpu.Count; i++) { var c = new TCheck("CPU " + i) { Checked = (cur >> i & 1) != 0, Margin = new Padding(0, 0, T.Dpi(10), T.Dpi(4)) }; checks.Add(c); grid.Controls.Add(c); }
                box.Body.Controls.Add(grid);
                var all = new TButton("모두", BtnKind.Normal, ""); all.Click += (s, e) => checks.ForEach(c => c.Checked = true);
                var no0 = new TButton("CPU 0 빼기", BtnKind.Normal, ""); no0.Click += (s, e) => { checks.ForEach(c => c.Checked = true); checks[0].Checked = checks.Count < 2; };
                box.Body.Controls.Add(L.Row(all, no0));
            });
            if (r != 0) return 0;
            for (int i = 0; i < checks.Count; i++) if (checks[i].Checked) result |= 1L << i;
            if (result == 0) Dialogs.Info(this, "코어를 하나 이상 고르세요.");
            return result;
        }

        // ═══════════ 게임 프로필 ═══════════
        static string _newExe;
        static Profile _edit;
        void BuildProfiles(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "게임 프로필", "등록한 게임이 실행되면 GOptiNow 가 자동으로 우선순위 · 코어 · 전원 · 메모리 · 뒤에 있는 앱을 맞추고, 게임이 끝나면 원래대로 되돌립니다.");
            var ed = _edit; _edit = null;
            var add = new TCard(ed != null ? "프로필 고치기" : "새 프로필");
            var exe = new TInput(T.Dpi(260)); exe.Box.Text = ed?.Exe ?? _newExe ?? "";
            string path = ed?.Path;
            var browse = new TButton("찾아보기…", BtnKind.Normal, "");
            var pathL = L.Text(path ?? "", true, 620); pathL.Visible = path != null;
            browse.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = I18n.T("실행 파일") + " (*.exe)|*.exe", Title = I18n.T("게임 실행 파일 고르기") })
                    if (d.ShowDialog(this) == DialogResult.OK) { path = d.FileName; exe.Box.Text = System.IO.Path.GetFileName(path); pathL.Text = path; pathL.Visible = true; }
            };
            exe.Box.TextChanged += (s, e) => { if (path != null && !string.Equals(System.IO.Path.GetFileName(path), exe.Box.Text.Trim(), StringComparison.OrdinalIgnoreCase)) { path = null; pathL.Text = ""; pathL.Visible = false; } };
            var prio = new TCombo(T.Dpi(200), new object[] { I18n.T("그대로") }.Concat(Cpu.Names.Take(4).Select(n => (object)I18n.T(n))).ToArray());
            prio.SelectedIndex = ed == null ? 1 : ed.Prio == "" ? 0 : Math.Max(0, Array.IndexOf(Cpu.Ids, ed.Prio)) + 1;
            var aff = new TCombo(T.Dpi(260), I18n.T("그대로"), I18n.T("CPU 0 빼기"), I18n.T("직접 고르기…"));
            long custom = ed != null && ed.Affinity != 0 && ed.Affinity != (Cpu.AllMask & ~1L) ? ed.Affinity : 0;
            aff.SelectedIndex = ed == null || ed.Affinity == 0 ? 0 : custom == 0 ? 1 : 2;
            aff.SelectedIndexChanged += (s, e) => { if (aff.SelectedIndex == 2) { custom = PickCores(custom != 0 ? custom : Cpu.AllMask, exe.Box.Text.Trim() == "" ? "game.exe" : exe.Box.Text.Trim()); if (custom == 0) aff.SelectedIndex = 0; } };
            var power = new TCheck("게임 중에는 고성능 전원 관리 옵션 (끝나면 원래대로)") { Checked = ed?.Power ?? true };
            var clean = new TCheck("게임이 시작될 때 대기 메모리 비우기") { Checked = ed?.Clean ?? true };
            var calm = new TCheck("게임 중 뒤에 있는 앱 우선순위 낮추기 (끝나면 원래대로)") { Checked = ed?.Calm ?? true };
            var gpu = new TCheck("고성능 GPU 로 실행 (Windows 그래픽 설정)") { Checked = ed?.Gpu ?? false };
            var fso = new TCheck("전체 화면 최적화 끄기 (이 게임만)") { Checked = ed?.NoFso ?? false };
            var ifeo = new TCheck("Windows 에 우선순위 저장 (IFEO — GOptiNow 가 꺼져 있어도 적용)") { Checked = ed?.Ifeo ?? false };
            var ok = new TButton(ed != null ? "고친 내용 저장" : "저장", BtnKind.Primary, "");
            Row(add, "실행 파일", L.Row(exe, browse));
            Full(add, pathL);
            Row(add, "CPU 우선순위", prio);
            Row(add, "코어", aff);
            Full(add, power); Full(add, clean); Full(add, calm); Full(add, gpu); Full(add, fso); Full(add, ifeo);
            Full(add, Sub("'높음' 보다 위(실시간)는 시스템을 멈추게 할 수 있어 고를 수 없습니다. 안티치트가 있는 게임은 실행 중인 게임을 건드리지 않는 IFEO 방식이 더 안전합니다."));
            Full(add, Sub("뒤에 있는 앱: 게임 중 '보통' 인 다른 앱을 '보통 미만' 으로 낮춥니다 (Windows 핵심 · 디스코드 · 녹화 · 오버레이는 빼고). 그래픽 설정은 다음에 게임을 실행할 때부터 적용되며, 경로를 모르면 게임이 한 번 실행될 때 찾습니다."));
            var btns = new List<Control> { ok };
            if (ed != null) { var cancel = new TButton("취소", BtnKind.Normal, ""); cancel.Click += (s, e) => RefreshPage(); btns.Add(cancel); }
            Full(add, L.Row(btns.ToArray()));
            ok.Click += (s, e) =>
            {
                string x = exe.Box.Text.Trim();
                if (x == "") { Dialogs.Info(this, "실행 파일 이름을 적으세요 (예: game.exe). 프로세스 페이지에서 오른쪽 클릭 → '게임 프로필 만들기' 로도 만들 수 있습니다."); return; }
                if (ed != null && !string.Equals(ed.Exe, x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x : x + ".exe", StringComparison.OrdinalIgnoreCase)) Game.Remove(ed.Exe);
                var p = new Profile { Exe = x, Prio = prio.SelectedIndex == 0 ? "" : Cpu.Ids[prio.SelectedIndex - 1], Affinity = aff.SelectedIndex == 1 ? Cpu.AllMask & ~1L : aff.SelectedIndex == 2 ? custom : 0, Power = power.Checked, Clean = clean.Checked, Ifeo = ifeo.Checked, Calm = calm.Checked, Gpu = gpu.Checked, NoFso = fso.Checked, Path = path };
                var err = Game.Put(p); _newExe = null;
                RefreshPage();
                if (err != null) Banner(I18n.F("일부 저장 실패: {0}", err), ("닫기", () => Banner(null), false));
            };
            add.Enabled = Kit.IsAdmin || DevShot.On;
            f.Controls.Add(add);

            var cur = new TCard("프로필", Game.Profiles.Count == 0 ? I18n.T("아직 프로필이 없습니다.") : null);
            foreach (var p in Game.Profiles.ToList())
            {
                var pp = p;
                var edit = new TButton("고치기", BtnKind.Normal, ""); edit.Click += (s, e) => { _edit = pp; RefreshPage(); };
                var del = new TButton("삭제", BtnKind.Normal, "");
                del.Click += (s, e) => { Game.Remove(pp.Exe); RefreshPage(); };
                bool run = Game.Running.Contains(System.IO.Path.GetFileNameWithoutExtension(p.Exe), StringComparer.OrdinalIgnoreCase);
                var desc = L.Color_(p.Describe() + (run ? I18n.T("  · 실행 중") : ""), run ? t.Good : t.SubText); desc.MaximumSize = new Size(T.Dpi(400), 0);
                Full(cur, L.Row(Bold(p.Exe), desc, edit, del));
            }
            Full(cur, Sub("프로필은 GOptiNow 가 켜져 있을 때 적용됩니다 (창을 닫으면 알림 영역에서 계속). 이미 실행 중인 게임에도 바로 적용됩니다."));
            f.Controls.Add(cur);

            // 게임 기록
            var all = Sessions.Recent; var week = all.Where(x => x.Start > DateTime.Now.AddDays(-7)).ToList();
            var hist = new TCard("게임 기록", all.Count == 0 ? I18n.T("게임이 30초 넘게 실행되면 여기에 남습니다.") : I18n.F("최근 7일: {0}번 · {1}", week.Count, Sessions.Dur(TimeSpan.FromTicks(week.Sum(x => x.Length.Ticks)))));
            foreach (var g in week.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Sum(x => x.Length.Ticks)).Take(5))
                Row(hist, g.Key, L.Text(I18n.F("{0} · {1}번 · 최대 메모리 {2}", Sessions.Dur(TimeSpan.FromTicks(g.Sum(x => x.Length.Ticks))), g.Count(), Kit.Size(g.Max(x => x.Peak)))));
            if (all.Count > 0)
            {
                Full(hist, Sub(I18n.T("최근") + "\n" + string.Join("\n", all.AsEnumerable().Reverse().Take(8).Select(x => x.Start.ToString("MM-dd HH:mm") + "   " + x.Name + (x.Auto ? I18n.T(" (자동 감지)") : "") + "   " + Sessions.Dur(x.Length) + "   " + Kit.Size(x.Peak)))));
                var clr = new TButton("기록 지우기", BtnKind.Normal, "");
                clr.Click += (s, e) => { if (Dialogs.Confirm(this, I18n.F("게임 기록 {0}개를 지웁니다.", all.Count), "지우기", "취소", true)) { Sessions.Clear(); RefreshPage(); } };
                Full(hist, clr);
            }
            f.Controls.Add(hist);
        }

        // ═══════════ 실험실 ═══════════
        void BuildLabs(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "실험실", "아직 다듬는 중인 기능입니다. 모두 기본으로 꺼져 있습니다.");
            var warn = new TCard("주의");
            var wl = L.Color_(I18n.T("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요."), t.Warn, true); wl.MaximumSize = new Size(T.Dpi(900), 0);
            Full(warn, wl);
            Full(warn, Sub("실험 기능은 게임 프로필 게임(또는 자동 감지된 게임)이 실행되는 동안에만 동작하고, 게임이 끝나거나 GOptiNow 를 끝내면 원래대로 돌아갑니다."));
            Full(warn, Sub("⚠ 표시는 Windows 시스템 설정을 바꾸는 기능입니다. 켤 때 무엇을 바꾸는지 보여 주고, 바꾸기 전 값을 저장해 두었다가 끄면 정확히 되돌립니다. 레지스트리 값은 끌 때까지 유지됩니다."));
            Full(warn, LabsRevertButton());
            f.Controls.Add(warn);
            foreach (var id in Labs.Ids)
            {
                var c = new TCard(Labs.Name(id));
                Full(c, Sub(Labs.Desc(id)));
                var on = new TCheck("켜기") { Checked = Labs.On(id), Enabled = Labs.Available(id) };
                string lid = id;
                on.CheckedChanged += (s, e) =>
                {
                    if (on.Checked == Labs.On(lid)) return;
                    if (!LabSwitch(this, lid, on.Checked)) { on.Checked = Labs.On(lid); return; }
                    if (Labs.SysReg(lid) != null) { Banner(I18n.T(on.Checked ? "바꿨습니다. Windows 를 다시 시작하면 적용됩니다." : "원래 값으로 되돌렸습니다. Windows 를 다시 시작하면 적용됩니다."), ("닫기", () => Banner(null), false)); RefreshPage(); }
                };
                Full(c, on);
                var sr = Labs.SysReg(id);
                if (sr != null)
                {
                    Full(c, L.Text(sr.Path, true));
                    Full(c, L.Text(I18n.F("지금 값: {0}", Labs.RegNow(sr)) + (Labs.HasBak(sr) ? "   ·   " + I18n.F("원래 값(백업): {0}", Labs.BakText(sr)) : "") + "   ·   " + I18n.T("다시 시작해야 적용"), true));
                    if (!sr.Available) Full(c, L.Color_(I18n.T("이 Windows 에서는 쓸 수 없습니다."), t.Warn));
                }
                if (id == "epp")
                {
                    var st = L.Text("", true);
                    void Upd() { st.Text = Labs.EppActive ? I18n.T("지금 게임 중이라 0(최고 성능)으로 바꿔 둔 상태 · 게임이 끝나면 원래 값으로") : I18n.T("게임이 실행되면 바꾸고, 끝나면 원래 값으로 돌립니다."); }
                    Upd(); Full(c, st); _live += Upd;
                }
                if (Labs.SysTouch(id) && !Kit.IsAdmin) Full(c, L.Color_(I18n.T("관리자 권한이 필요합니다."), t.Warn));
                if (id == "timer")
                {
                    var now = L.Text("", true);
                    void Upd() { double ms = Labs.TimerMs(); now.Text = I18n.F("지금 Windows 타이머: {0}ms", ms < 0 ? "?" : ms.ToString("0.###")) + (Labs.TimerActive ? I18n.T(" · GOptiNow 가 요청 중") : ""); }
                    Upd(); Full(c, now);
                    _live += Upd;
                }
                if (id == "suspend")
                {
                    var list = new TInput(T.Dpi(420)); list.Box.Text = Labs.SuspendList;
                    try { SendMessage(list.Box.Handle, 0x1501, (IntPtr)1, I18n.T("예: OneDrive.exe, Teams.exe")); } catch { }
                    list.Box.TextChanged += (s, e) => Labs.SuspendList = list.Box.Text;
                    Row(c, "멈출 앱", list);
                    Full(c, Sub("쉼표로 나눠 적습니다. Windows 핵심 프로세스 · 탐색기 · GOptiNow 는 적어도 멈추지 않습니다."));
                    var st = L.Text("", true);
                    void Upd() { st.Text = I18n.F("지금 멈춘 앱: {0}개", Labs.SuspendedCount); }
                    Upd(); Full(c, st); _live += Upd;
                }
                if (id == "islc" && !Kit.IsAdmin) Full(c, L.Color_(I18n.T("관리자 권한이 필요합니다."), t.Warn));
                f.Controls.Add(c);
            }
        }

        // ═══════════ 메모리 (MemNow 기능) ═══════════
        void BuildMemory(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "메모리", "지금 메모리를 어디에 쓰고 있는지, 그리고 정리 · 자동 정리 프리셋 · 경고.");
            int w = T.Dpi(640);
            var card = new TCard("사용량");
            var big = new Label { AutoSize = true, Font = t.Huge, ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, T.Dpi(2)) };
            var sub = L.Text("", true);
            var bar = new StackBar(w);
            var spark = new Spark(w, T.Dpi(90)) { Margin = new Padding(0, T.Dpi(8), 0, 0) };
            Full(card, big); Full(card, sub); Full(card, bar); Full(card, spark);
            f.Controls.Add(card);

            var clean = new TCard("정리", Kit.IsAdmin ? "쓰지 않는 메모리를 비워 사용 가능 메모리를 늘립니다" : "관리자 권한이 필요합니다");
            var b1 = new TButton("가볍게", BtnKind.Normal, ""); var b2 = new TButton("대기 메모리 비우기", BtnKind.Normal, ""); var b3 = new TButton("모두 정리", BtnKind.Primary, "");
            var res = L.Text("", true);
            Full(clean, Actions(b1, b2, b3)); Full(clean, res);
            Full(clean, Sub("가볍게: 우선순위가 낮은 대기 메모리만 · 대기 메모리 비우기: 캐시해 둔 파일 데이터 전부 · 모두 정리: 작업 집합 · 수정된 메모리 · 대기 메모리 · 같은 페이지 합치기 (앱이 잠깐 느려질 수 있음)"));
            foreach (var b in new[] { b1, b2, b3 }) b.Enabled = Kit.IsAdmin;
            async void Run(bool ws, bool mod, bool sb, bool low, bool comb)
            {
                foreach (var x in new[] { b1, b2, b3 }) x.Enabled = false;
                res.Text = I18n.T("정리 중…");
                var r = await Task.Run(() => Mem.Clean(ws, mod, sb, low, comb, ws));
                if (res.IsDisposed) return;
                res.Text = r.Done.Length == 0 ? I18n.T("정리하지 못했습니다 (권한 확인)") : I18n.F("{0} 확보 · {1}", Kit.Size(r.Freed), string.Join(" · ", r.Done.Select(I18n.T)));
                foreach (var x in new[] { b1, b2, b3 }) x.Enabled = true;
                Monitor.Sample();
            }
            b1.Click += (s, e) => Run(false, false, true, true, false);
            b2.Click += (s, e) => Run(false, false, true, false, false);
            b3.Click += (s, e) => Run(true, true, true, false, true);
            f.Controls.Add(clean);

            var pc = new TCard("자동 정리 프리셋", "GOptiNow 가 켜져 있는 동안 (창을 닫아도 알림 영역에서 계속)");
            var seg = new TSegment(Presets.Names.Select(I18n.T).ToArray());
            int cur = Array.IndexOf(Presets.Ids, Presets.Current); seg.SelectedIndex = Math.Max(0, cur);
            var pd = L.Text(I18n.T(Presets.Descs[Math.Max(0, cur)]), true, 620);
            seg.SelectedIndexChanged += (s, e) => { Presets.Current = Presets.Ids[seg.SelectedIndex]; pd.Text = I18n.T(Presets.Descs[seg.SelectedIndex]); };
            seg.Enabled = Kit.IsAdmin || DevShot.On;
            Full(pc, seg); Full(pc, pd);
            f.Controls.Add(pc);

            var det = new TCard("자세히");
            var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, BackColor = Color.Transparent, Margin = Padding.Empty };
            var vals = new Dictionary<string, Label>();
            foreach (var k in new[] { "커밋", "캐시", "압축됨", "커널 (페이징 · 비페이징)", "프로세스", "스레드 · 핸들" })
            {
                grid.Controls.Add(new Label { Text = I18n.T(k), AutoSize = true, ForeColor = t.SubText, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(3), T.Dpi(14), T.Dpi(3)) });
                var v = new Label { AutoSize = true, ForeColor = t.Text, BackColor = Color.Transparent, Margin = new Padding(0, T.Dpi(3), T.Dpi(36), T.Dpi(3)) };
                grid.Controls.Add(v); vals[k] = v;
            }
            Full(det, grid);
            f.Controls.Add(det);

            void Update()
            {
                var s = Monitor.Status; if (s == null) return;
                big.Text = Kit.Size(s.InUse) + "  /  " + Kit.Size(s.Total);
                sub.Text = I18n.F("{0}% 사용 중 · 사용 가능 {1}", (int)Math.Round(s.UsedRatio * 100), Kit.Size(s.Available));
                bar.Total = s.Total; bar.Parts = MemParts(s); bar.Invalidate();
                lock (Procs.SysHist) spark.Values = Procs.SysHist.Select(x => s.Total > 0 ? x.used / (double)s.Total : 0).ToList();
                spark.Invalidate();
                vals["커밋"].Text = Kit.Size(s.CommitTotal) + " / " + Kit.Size(s.CommitLimit);
                vals["캐시"].Text = Kit.Size(s.Cache);
                vals["압축됨"].Text = s.Compressed >= 0 ? Kit.Size(s.Compressed) : "—";
                vals["커널 (페이징 · 비페이징)"].Text = Kit.Size(s.KernelPaged) + " · " + Kit.Size(s.KernelNonpaged);
                vals["프로세스"].Text = s.Processes.ToString("N0");
                vals["스레드 · 핸들"].Text = s.Threads.ToString("N0") + " · " + s.Handles.ToString("N0");
            }
            Update();
            _live = Update;
        }

        // ═══════════ 메모리 제한 ═══════════
        static string _newRuleExe; static int _newRuleMb = 1024;
        void BuildLimits(FlowLayoutPanel f)
        {
            var t = T.Cur;
            Header(f, "메모리 제한", "앱마다 메모리 상한이나 우선순위를 정합니다. GOptiNow 가 켜져 있는 동안 새로 실행되는 프로세스에도 자동으로 적용됩니다.");
            var add = new TCard("새 규칙");
            var exe = new TInput(T.Dpi(240)); exe.Box.Text = _newRuleExe ?? "";
            var mode = new TCombo(T.Dpi(260), I18n.T("작업 집합 상한 (부드럽게)"), I18n.T("커밋 하드 상한 (엄격)"), I18n.T("메모리 우선순위 낮춤"));
            mode.SelectedIndex = 0;
            var mb = new TNumber(64, 262144, 110) { Increment = 64 }; mb.Value = _newRuleMb;
            var ok = new TButton("추가", BtnKind.Primary, "");
            Row(add, "실행 파일", exe);
            Row(add, "방식", mode);
            Row(add, "상한 (MB)", mb);
            var hint = Sub("");
            void Hint() { hint.Text = I18n.T(mode.SelectedIndex == 0 ? "넘는 부분은 디스크 · 대기 목록으로 밀려납니다. 앱은 계속 동작하지만 느려질 수 있습니다." : mode.SelectedIndex == 1 ? "넘으면 그 앱의 메모리 할당이 실패합니다. 앱이 오류를 내거나 꺼질 수 있으니 조심해서 쓰세요." : "메모리가 모자랄 때 이 앱의 메모리부터 밀려납니다. 상한은 쓰지 않습니다."); mb.Enabled = mode.SelectedIndex != 2; }
            mode.SelectedIndexChanged += (s, e) => Hint(); Hint();
            Full(add, hint); Full(add, ok);
            ok.Click += (s, e) =>
            {
                string x = exe.Box.Text.Trim();
                if (x == "") { Dialogs.Info(this, "실행 파일 이름을 적으세요 (예: chrome.exe)."); return; }
                if (!x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) x += ".exe";
                Procs.Rules.RemoveAll(r => string.Equals(r.Exe, x, StringComparison.OrdinalIgnoreCase));
                Procs.Rules.Add(new Rule { Exe = x, Mode = new[] { "ws", "hard", "low" }[mode.SelectedIndex], Mb = (int)mb.Value });
                Procs.SaveRules(); _newRuleExe = null;
                Monitor.Sample(); RefreshPage();
            };
            add.Enabled = Kit.IsAdmin || DevShot.On;
            f.Controls.Add(add);
            var cur = new TCard("규칙", Procs.Rules.Count == 0 ? I18n.T("아직 규칙이 없습니다. 프로세스 페이지에서 오른쪽 클릭 → '메모리 제한 규칙 만들기' 로도 만들 수 있습니다.") : null);
            foreach (var r in Procs.Rules.ToList())
            {
                string desc = r.Mode == "hard" ? I18n.F("커밋 하드 상한 {0} MB", r.Mb) : r.Mode == "low" ? I18n.T("메모리 우선순위 낮춤") : I18n.F("작업 집합 상한 {0} MB", r.Mb);
                var del = new TButton("삭제", BtnKind.Normal, ""); var rr = r;
                del.Click += (s, e) => { Procs.Rules.Remove(rr); Procs.SaveRules(); RefreshPage(); };
                Full(cur, L.Row(Bold(r.Exe), L.Text(desc, true), del));
            }
            Full(cur, Sub("규칙은 다음에 프로세스가 실행될 때도 적용됩니다. 이미 걸린 하드 상한은 그 프로세스가 끝날 때까지 유지됩니다."));
            f.Controls.Add(cur);
        }

        // ═══════════ 설정 ═══════════
        void BuildMore(FlowLayoutPanel f)
        {
            var c = new TCard("알림 영역", "게임 프로필 · 자동 정리 프리셋 · 제한 규칙 · 메모리 경고는 GOptiNow 가 켜져 있을 때만 동작합니다");
            var tr = new TCheck("창을 닫으면 알림 영역에서 계속 실행 (프로필 · 프리셋 · 규칙 · 경고가 있을 때)") { Checked = TrayOn };
            tr.CheckedChanged += (s, e) => { Kit.Set("tray", tr.Checked); SyncTray(); };
            Full(c, tr);
            var al = new TCheck("메모리 경고 — 사용률이 기준을 넘거나 커밋이 한도에 가까우면 알림") { Checked = Alerts.On };
            var opts = Alerts.Choices.Contains(Alerts.Percent) ? Alerts.Choices : Alerts.Choices.Concat(new[] { Alerts.Percent }).OrderBy(x => x).ToArray();
            var pc = new TCombo(110, opts.Select(x => (object)(x + "%")).ToArray());
            pc.SelectedIndex = Math.Max(0, Array.IndexOf(opts, Alerts.Percent));
            pc.Enabled = al.Checked;
            al.CheckedChanged += (s, e) => { Alerts.On = al.Checked; pc.Enabled = al.Checked; };
            pc.SelectedIndexChanged += (s, e) => Alerts.Percent = opts[pc.SelectedIndex];
            Full(c, al);
            Full(c, L.Row(L.Text(I18n.T("기준"), false), pc));
            var auto = new TCheck("Windows 에 로그인하면 GOptiNow 를 알림 영역에서 시작") { Checked = AutoStart.On, Enabled = Kit.IsAdmin || DevShot.On };
            auto.CheckedChanged += (s, e) =>
            {
                if (auto.Checked == AutoStart.On) return;
                var err = AutoStart.Set(auto.Checked);
                if (err != null) { Dialogs.Error(this, I18n.T("Windows 로그인 때 자동 실행을 바꾸지 못했습니다.") + "\n\n" + err); auto.Checked = AutoStart.On; }
            };
            Full(c, auto);
            Full(c, Sub("자동 실행은 작업 스케줄러의 'GOptiNow' 작업으로 관리자 권한 요청 창 없이 켜지고, 창 없이 알림 영역에서 시작합니다. 끄면 작업을 지웁니다 (GOptiNow 를 지울 때도 지워짐)."));
            f.Controls.Add(c);

            var fr = new TCard("처음 설정", "모양 · 시작 · 게임 · 메모리 · 실험실을 차례로 고르는 안내");
            var again = new TButton("처음 설정 다시", BtnKind.Normal, ""); again.Click += (s, e) => RunSetup();
            Full(fr, again);
            Full(fr, Sub("처음 켰을 때 나온 설정 안내를 다시 엽니다. 보이는 값은 지금 설정이라 그대로 넘기면 아무것도 바뀌지 않습니다."));
            f.Controls.Add(fr);

            var b = new TCard("백업 · 옮기기", I18n.F("바꾸기 전 원래 값 {0}개 항목", Tweaks.All.Count(x => x.HasBackup)));
            var open = new TButton("백업 파일 위치 열기", BtnKind.Normal, ""); open.Click += (s, e) => { if (System.IO.File.Exists(Tweaks.BackupFile)) Kit.Reveal(Tweaks.BackupFile); else Kit.Open(Kit.DataDir); };
            var rv = new TButton("전부 되돌리기", BtnKind.Normal, ""); rv.Enabled = Tweaks.All.Any(x => x.HasBackup); rv.Click += (s, e) => RevertAllUi();
            var exp = new TButton("설정 내보내기…", BtnKind.Normal, "");
            exp.Click += (s, e) =>
            {
                using (var d = new SaveFileDialog { Filter = "GOptiNow (*.gopti.json)|*.gopti.json|JSON (*.json)|*.json", FileName = "GOptiNow-" + DateTime.Now.ToString("yyyyMMdd") + ".gopti.json", Title = I18n.T("설정 내보내기") })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try { Transfer.Export(d.FileName); Banner(I18n.F("내보냈습니다: 프로필 {0}개 · 규칙 {1}개", Game.Profiles.Count, Procs.Rules.Count), ("위치 열기", () => { Kit.Reveal(d.FileName); Banner(null); }, false), ("닫기", () => Banner(null), false)); }
                    catch (Exception ex) { Dialogs.Error(this, ex.Message); }
                }
            };
            var imp = new TButton("설정 가져오기…", BtnKind.Normal, "");
            imp.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = "GOptiNow (*.gopti.json;*.json)|*.gopti.json;*.json", Title = I18n.T("설정 가져오기") })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        var bd = Transfer.Read(d.FileName);
                        if (!Dialogs.Confirm(this, I18n.F("프로필 {0}개 · 메모리 제한 규칙 {1}개 · 설정 {2}개를 가져옵니다. 같은 실행 파일의 프로필 · 규칙은 바뀌고 나머지는 그대로 둡니다.", bd.Profiles.Count, bd.Rules.Count, bd.Settings.Count), "가져오기", "취소")) return;
                        var errs = Transfer.Apply(bd);
                        RefreshPage();
                        Banner(errs.Count == 0 ? I18n.T("가져왔습니다.") : I18n.F("가져왔습니다 · 일부 실패: {0}", string.Join(" / ", errs)), ("닫기", () => Banner(null), false));
                    }
                    catch (Exception ex) { Dialogs.Error(this, ex.Message); }
                }
            };
            Full(b, L.Row(open, rv));
            Full(b, L.Row(exp, imp));
            Full(b, Sub("GOptiNow 를 지우기 전에 '전부 되돌리기' 를 하면 Windows 가 원래 설정으로 돌아갑니다. 내보내기 파일에는 게임 프로필 · 메모리 제한 규칙 · 자동 정리 프리셋 · 경고 설정이 들어갑니다 (다른 PC 로 옮길 때)."));
            f.Controls.Add(b);

            var lc = new TCard("실험실", I18n.F("켜진 실험 기능 {0}개", Labs.ActiveCount));
            Full(lc, LabsRevertButton());
            Full(lc, Sub("모든 실험 기능을 끄고, 실험 기능이 바꾼 Windows 설정(레지스트리 · 전원 관리 옵션)을 바꾸기 전 값으로 되돌립니다. GOptiNow 를 지우기 전에 누르세요 (설치 프로그램의 '전부 삭제' 도 이것을 먼저 실행합니다)."));
            f.Controls.Add(lc);
        }

        /// <summary>실험 기능 켜기 · 끄기 (시스템 설정을 바꾸는 것은 경고 창, 앱 일시 정지는 확인). 취소 · 실패면 false</summary>
        internal static bool LabSwitch(IWin32Window owner, string lid, bool on)
        {
            if (on && Labs.SysTouch(lid) && !Dialogs.Confirm(owner, Labs.Warning(lid), "이해했고 켭니다", "취소", true, I18n.T("⚠ 시스템 설정을 바꿉니다"))) return false;
            if (on && lid == "suspend" && !Dialogs.Confirm(owner, I18n.T(Labs.Desc(lid)) + "\n\n" + I18n.T("멈춘 앱은 게임이 끝나면 다시 움직입니다. GOptiNow 가 갑자기 꺼지면 다음에 켤 때 다시 움직입니다. 켤까요?"), "켜기", "취소", true)) return false;
            var err = Labs.Set(lid, on);
            if (err != null) { Dialogs.Error(owner, err); return false; }
            return true;
        }

        TButton LabsRevertButton()
        {
            var btn = new TButton("실험실 › 모두 되돌리기", BtnKind.Normal, "");
            btn.Enabled = Labs.ActiveCount > 0;
            btn.Click += (s, e) =>
            {
                if (!Dialogs.Confirm(this, I18n.T("모든 실험 기능을 끄고, 실험 기능이 바꾼 Windows 설정을 바꾸기 전 값으로 되돌립니다."), "모두 되돌리기", "취소")) return;
                var errs = Labs.RevertAll();
                RefreshPage();
                Banner(errs.Count == 0 ? I18n.T("실험 기능을 모두 끄고 원래대로 되돌렸습니다. 레지스트리 값은 Windows 를 다시 시작하면 적용됩니다.") : I18n.F("일부를 되돌리지 못했습니다: {0}", string.Join(" / ", errs)), ("닫기", () => Banner(null), false));
            };
            return btn;
        }

        public override IEnumerable<KeyValuePair<string, Action>> DevDialogs(string page)
        {
            foreach (var d in base.DevDialogs(page)) yield return d;
            if (page == "settings") yield return new KeyValuePair<string, Action>("setup", () => Setup.Run(this));
        }

        // DevShot 용 예시
        public static void Demo()
        {
            _demo = true; Procs.DryRun = true; Game.DryRun = true;
            Monitor.Sample();
            var s = Monitor.Status; if (s.Standby < 0) { s.Standby = s.Available * 6 / 10; s.Free = s.Available - s.Standby; s.Modified = 300L << 20; s.Compressed = 420L << 20; }
            var rnd = new Random(3);
            lock (Procs.SysHist) { Procs.SysHist.Clear(); double v = 0.55; for (int i = 0; i < 300; i++) { v = Math.Max(0.3, Math.Min(0.9, v + (rnd.NextDouble() - 0.48) * 0.02)); Procs.SysHist.Add((DateTime.Now.AddSeconds(-600 + i * 2), (long)(v * s.Total), 0)); } }
            var d0 = DateTime.Now.Date;
            Sessions.Seed(new[] { new Session { Name = "ExampleGame", Start = d0.AddDays(-3).AddHours(20), End = d0.AddDays(-3).AddHours(22.4), Peak = 5200L << 20 }, new Session { Name = "ShooterX", Start = d0.AddDays(-1).AddHours(21), End = d0.AddDays(-1).AddHours(21.8), Peak = 3100L << 20 }, new Session { Name = "PuzzleQuest", Start = d0.AddHours(9), End = d0.AddHours(9.5), Peak = 900L << 20, Auto = true } });
            if (Game.Profiles.Count == 0) Game.Profiles = new List<Profile> { new Profile { Exe = "ExampleGame.exe", Prio = "high", Affinity = Cpu.AllMask & ~1L, Calm = true, Gpu = true }, new Profile { Exe = "ShooterX.exe", Prio = "abovenormal", Ifeo = true, Clean = false } };
        }
    }
}
