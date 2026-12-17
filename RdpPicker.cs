// RdpPicker — 원격 데스크톱(mstsc) 접속 때 쓸 모니터를 그림으로 골라서 들어가는 런처.
// 번호는 mstsc /l 과 같은 0부터 시작하는 번호(Screen.AllScreens 순서)를 쓴다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RdpPicker
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            // mstsc /l 의 좌표는 실제 픽셀이라 Per-Monitor V2 로 맞춘다
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { SetProcessDPIAware(); } catch { } }

            // 테스트용: RdpPicker.exe --make <.rdp 또는 주소> <id,id,...(맨 앞이 주 모니터)> <출력경로>
            if (args.Length == 4 && args[0] == "--make")
            {
                var ids = args[2].Split(',').Select(int.Parse).ToList();
                string path = Launcher.Build(args[1], ids, ids[0]);
                File.WriteAllText(args[3], path);
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // 테스트용: RdpPicker.exe --shot <png 경로>  → 창을 그려서 저장하고 종료
            if (args.Length == 2 && args[0] == "--shot")
            {
                var f = new MainForm(); f.Show(); Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height)); bmp.Save(args[1]);
                }
                return 0;
            }
            Application.Run(new MainForm());
            return 0;
        }
    }

    static class Settings
    {
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RdpPicker"); } }
        public static string FilePath { get { return Path.Combine(Dir, "settings.json"); } }
        public static string LastRdp = "", Address = "";
        public static List<int> Monitors = new List<int>();
        public static int Primary = -1;
        public static List<string> ExtraRdps = new List<string>();

        static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\""); }
        static string Str(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Replace(m.Groups[1].Value, "\\\\(.)", "$1") : "";
        }
        public static void Load()
        {
            try
            {
                string j = File.ReadAllText(FilePath, Encoding.UTF8);
                LastRdp = Str(j, "lastRdp"); Address = Str(j, "address");
                var m = Regex.Match(j, "\"monitors\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (m.Success) Monitors = Regex.Matches(m.Groups[1].Value, "-?\\d+").Cast<Match>().Select(x => int.Parse(x.Value)).ToList();
                var p = Regex.Match(j, "\"primary\"\\s*:\\s*(-?\\d+)");
                if (p.Success) Primary = int.Parse(p.Groups[1].Value);
                var e = Regex.Match(j, "\"extraRdps\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (e.Success) ExtraRdps = Regex.Matches(e.Groups[1].Value, "\"((?:[^\"\\\\]|\\\\.)*)\"").Cast<Match>()
                    .Select(x => Regex.Replace(x.Groups[1].Value, "\\\\(.)", "$1")).ToList();
            }
            catch { }
        }
        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var sb = new StringBuilder("{\n");
                sb.AppendFormat("  \"lastRdp\": \"{0}\",\n  \"address\": \"{1}\",\n", Esc(LastRdp), Esc(Address));
                sb.AppendFormat("  \"monitors\": [{0}],\n  \"primary\": {1},\n", string.Join(", ", Monitors), Primary);
                sb.AppendFormat("  \"extraRdps\": [{0}]\n}}\n", string.Join(", ", ExtraRdps.Select(x => "\"" + Esc(x) + "\"")));
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }

    static class Launcher
    {
        // rdpOrAddr: 존재하는 .rdp 경로면 그 파일 기반, 아니면 접속 주소로 취급
        public static string Build(string rdpOrAddr, List<int> ids, int primary)
        {
            var screens = Screen.AllScreens;
            var order = new List<int> { primary };
            order.AddRange(ids.Where(i => i != primary));

            var lines = new List<string>();
            string baseName = "direct";
            if (File.Exists(rdpOrAddr))
            {
                lines.AddRange(ReadRdp(rdpOrAddr).Replace("\r\n", "\n").Split('\n'));
                baseName = Path.GetFileNameWithoutExtension(rdpOrAddr);
            }
            else
            {
                lines.Add("full address:s:" + rdpOrAddr.Trim());
            }
            lines.RemoveAll(l => l.Trim().Length == 0 || Regex.IsMatch(l, "^(use multimon|selectedmonitors|screen mode id|winposstr|prompt for credentials|signature|signscope):", RegexOptions.IgnoreCase));
            lines.Add("screen mode id:i:2");
            lines.Add("prompt for credentials:i:1"); // 자격 증명 입력창에서 "기억"을 선택해 저장하는 방식
            if (order.Count == 1)
            {
                lines.Add("use multimon:i:0");
                if (order[0] < screens.Length)
                {
                    var b = screens[order[0]].Bounds; // 전체화면은 창이 놓인 모니터에서 열린다
                    lines.Add(string.Format("winposstr:s:0,3,{0},{1},{2},{3}", b.Left + 50, b.Top + 50, b.Left + 850, b.Top + 650));
                }
            }
            else
            {
                lines.Add("use multimon:i:1");
                lines.Add("selectedmonitors:s:" + string.Join(",", order));
            }

            foreach (var old in Directory.GetFiles(Path.GetTempPath(), "RdpPicker_*.rdp"))
                try { if ((DateTime.Now - File.GetLastWriteTime(old)).TotalHours > 6) File.Delete(old); } catch { }
            string tmp = Path.Combine(Path.GetTempPath(), "RdpPicker_" + Regex.Replace(baseName, "[^\\w.-]", "_") + ".rdp");
            File.WriteAllText(tmp, string.Join("\r\n", lines) + "\r\n", new UnicodeEncoding(false, true));
            Sign(tmp);
            return tmp;
        }

        // ---- 서명: 이 앱이 만든 임시 .rdp 만 자체 서명 인증서(CN=RdpPicker, CurrentUser)로 서명 → '알 수 없는 게시자' 경고 완화 ----
        const string CertSubject = "CN=RdpPicker";
        public static X509Certificate2 FindCert()
        {
            var st = new X509Store(StoreName.My, StoreLocation.CurrentUser); st.Open(OpenFlags.ReadOnly);
            try { foreach (var c in st.Certificates) if (c.Subject == CertSubject && c.HasPrivateKey && c.NotAfter > DateTime.Now) return c; }
            finally { st.Close(); }
            return null;
        }
        public static bool IsTrusted(X509Certificate2 c)
        {
            return c != null && Has(StoreName.Root, c) && Has(StoreName.TrustedPublisher, c);
        }
        static bool Has(StoreName n, X509Certificate2 c)
        {
            var st = new X509Store(n, StoreLocation.CurrentUser); st.Open(OpenFlags.ReadOnly);
            try { return st.Certificates.Find(X509FindType.FindByThumbprint, c.Thumbprint, false).Count > 0; } finally { st.Close(); }
        }
        public static bool Sign(string rdp)
        {
            var c = FindCert(); if (c == null) return false;
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "rdpsign.exe"), "/sha256 " + c.Thumbprint + " \"" + rdp + "\"")
                { CreateNoWindow = true, UseShellExecute = false };
                using (var p = Process.Start(psi)) { p.WaitForExit(15000); return p.ExitCode == 0; }
            }
            catch { return false; }
        }
        // "처음 설정": 인증서 만들기(없으면) + 내 계정의 신뢰할 수 있는 루트/게시자에 등록. 루트 등록 때 윈도우가 "예/아니요"를 한 번 묻는다.
        public static string Setup()
        {
            var c = FindCert();
            if (c == null)
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"New-SelfSignedCertificate -Type Custom -Subject '" + CertSubject +
                    "' -KeyUsage DigitalSignature -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256 -CertStoreLocation Cert:\\CurrentUser\\My -NotAfter (Get-Date).AddYears(5) -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3') | Out-Null\"")
                { CreateNoWindow = true, UseShellExecute = false };
                using (var p = Process.Start(psi)) p.WaitForExit(60000);
                c = FindCert();
                if (c == null) return "인증서를 만들지 못했어요.";
            }
            var pub = new X509Certificate2(c.RawData); // 공개키만
            foreach (var n in new[] { StoreName.TrustedPublisher, StoreName.Root })
            {
                if (Has(n, c)) continue;
                var st = new X509Store(n, StoreLocation.CurrentUser); st.Open(OpenFlags.ReadWrite);
                try { st.Add(pub); } catch (Exception) { return "신뢰 등록이 취소됐어요(" + n + ")."; } finally { st.Close(); }
            }
            return IsTrusted(c) ? "설정 완료. 이제 접속 때마다 자동 서명돼요." : "설정이 덜 됐어요.";
        }

        // 고른 .rdp 의 full address (직접 입력이면 입력값 그대로)
        public static string AddressOf(string rdpOrAddr)
        {
            if (!File.Exists(rdpOrAddr)) return rdpOrAddr.Trim();
            var m = Regex.Match(ReadRdp(rdpOrAddr), "^full address:s:(.*?)\\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        // Documents\Default.rdp 의 모니터 관련 줄만 교체(나머지 줄은 그대로). 처음 한 번 Default.rdp.bak 으로 백업.
        public static string ApplyToDefaultRdp(List<int> ids, int primary)
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Default.rdp");
            if (!File.Exists(path)) File.WriteAllText(path, "", new UnicodeEncoding(false, true));
            if (!File.Exists(path + ".bak")) File.Copy(path, path + ".bak");
            var screens = Screen.AllScreens;
            var order = new List<int> { primary };
            order.AddRange(ids.Where(i => i != primary));

            var lines = ReadRdp(path).Replace("\r\n", "\n").Split('\n').ToList();
            lines.RemoveAll(l => l.Trim().Length == 0 || Regex.IsMatch(l, "^(use multimon|selectedmonitors|screen mode id|winposstr):", RegexOptions.IgnoreCase));
            lines.Add("screen mode id:i:2");
            if (order.Count == 1)
            {
                lines.Add("use multimon:i:0");
                if (order[0] < screens.Length)
                {
                    var b = screens[order[0]].Bounds; // 전체화면은 창이 놓인 모니터에서 열린다
                    lines.Add(string.Format("winposstr:s:0,3,{0},{1},{2},{3}", b.Left + 50, b.Top + 50, b.Left + 850, b.Top + 650));
                }
            }
            else
            {
                lines.Add("use multimon:i:1");
                lines.Add("selectedmonitors:s:" + string.Join(",", order));
            }
            var attr = File.GetAttributes(path);
            File.SetAttributes(path, FileAttributes.Normal); // Default.rdp 는 숨김 파일이라 쓰려면 잠깐 풀어야 한다
            try { File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UnicodeEncoding(false, true)); }
            finally { File.SetAttributes(path, attr); }
            return path;
        }

        static string ReadRdp(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch { return Encoding.Default.GetString(b); }
        }
    }

    class MonitorPanel : Panel
    {
        public HashSet<int> Selected = new HashSet<int>();
        public int Primary = -1;
        public event EventHandler Changed;
        Screen[] screens = Screen.AllScreens;
        Rectangle virt;
        float scale; Point origin;

        public MonitorPanel() { DoubleBuffered = true; ResizeRedraw = true; Cursor = Cursors.Hand; }
        public void Refresh2() { screens = Screen.AllScreens; Invalidate(); }

        Rectangle Rc(int i)
        {
            var b = screens[i].Bounds;
            return new Rectangle(origin.X + (int)((b.X - virt.X) * scale), origin.Y + (int)((b.Y - virt.Y) * scale),
                (int)(b.Width * scale) - 4, (int)(b.Height * scale) - 4);
        }
        void DoLayout()
        {
            int l = screens.Min(s => s.Bounds.Left), t = screens.Min(s => s.Bounds.Top);
            int r = screens.Max(s => s.Bounds.Right), bt = screens.Max(s => s.Bounds.Bottom);
            virt = new Rectangle(l, t, r - l, bt - t);
            scale = Math.Min((Width - 24f) / virt.Width, (Height - 24f) / virt.Height);
            origin = new Point((int)((Width - virt.Width * scale) / 2), (int)((Height - virt.Height * scale) / 2));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Color.FromArgb(30, 30, 34));
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            DoLayout();
            using (var big = new Font("Segoe UI", 26, FontStyle.Bold)) using (var small = new Font("Segoe UI", 10))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                for (int i = 0; i < screens.Length; i++)
                {
                    var r = Rc(i); bool on = Selected.Contains(i);
                    using (var br = new SolidBrush(on ? Color.FromArgb(40, 110, 200) : Color.FromArgb(70, 70, 76))) g.FillRectangle(br, r);
                    using (var pen = new Pen(i == Primary ? Color.Gold : (on ? Color.FromArgb(120, 180, 255) : Color.Gray), i == Primary ? 4 : 2)) g.DrawRectangle(pen, r);
                    var top = new RectangleF(r.X, r.Y, r.Width, r.Height * 0.6f);
                    g.DrawString((i == Primary ? "★ " : "") + i, big, on ? Brushes.White : Brushes.Silver, top, sf);
                    var b = screens[i].Bounds;
                    string info = b.Width + " x " + b.Height + (screens[i].Primary ? "  (윈도우 주 모니터)" : "") + (on ? "" : "\n꺼짐");
                    g.DrawString(info, small, on ? Brushes.White : Brushes.Silver, new RectangleF(r.X, r.Y + r.Height * 0.55f, r.Width, r.Height * 0.4f), sf);
                }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            DoLayout();
            for (int i = 0; i < screens.Length; i++)
                if (Rc(i).Contains(e.Location))
                {
                    if (e.Button == MouseButtons.Right) { Selected.Add(i); Primary = i; }
                    else if (Selected.Contains(i)) { Selected.Remove(i); if (Primary == i) Primary = Selected.Count > 0 ? Selected.Min() : -1; }
                    else { Selected.Add(i); if (Primary < 0) Primary = i; }
                    Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); return;
                }
        }
        public bool Adjacent()
        {
            var ids = Selected.ToList(); if (ids.Count < 2) return true;
            var seen = new HashSet<int> { ids[0] }; var q = new Queue<int>(); q.Enqueue(ids[0]);
            while (q.Count > 0)
            {
                int a = q.Dequeue();
                foreach (int b in ids) if (!seen.Contains(b) && Touch(screens[a].Bounds, screens[b].Bounds)) { seen.Add(b); q.Enqueue(b); }
            }
            return seen.Count == ids.Count;
        }
        static bool Touch(Rectangle a, Rectangle b)
        {
            bool h = (a.Right == b.Left || b.Right == a.Left) && Math.Min(a.Bottom, b.Bottom) > Math.Max(a.Top, b.Top);
            bool v = (a.Bottom == b.Top || b.Bottom == a.Top) && Math.Min(a.Right, b.Right) > Math.Max(a.Left, b.Left);
            return h || v;
        }
    }

    class MainForm : Form
    {
        const string DirectLabel = "(주소 직접 입력)";
        MonitorPanel panel = new MonitorPanel();
        ComboBox combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        TextBox addr = new TextBox();
        Label warn = new Label { ForeColor = Color.Firebrick, AutoSize = false };
        Label hint = new Label { ForeColor = Color.DimGray, AutoSize = false, Text = "왼쪽 클릭: 켜기/끄기   오른쪽 클릭: ★ 주 모니터(원격 작업표시줄) 지정" };
        List<string> files = new List<string>();

        public MainForm()
        {
            Text = "RdpPicker — 원격 접속 모니터 고르기"; ClientSize = new Size(760, 520); MinimumSize = new Size(560, 460);
            Font = new Font("Segoe UI", 9.5f); StartPosition = FormStartPosition.CenterScreen;
            Settings.Load();

            panel.Dock = DockStyle.Top; panel.Height = 270; Controls.Add(panel);
            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) }; Controls.Add(host); host.BringToFront();

            hint.SetBounds(12, 4, 730, 20);
            var l1 = new Label { Text = "접속 대상", Left = 12, Top = 34, Width = 70 };
            combo.SetBounds(86, 30, 520, 26); combo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            var browse = new Button { Text = "찾아보기…", Left = 614, Top = 29, Width = 130, Height = 28, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var l2 = new Label { Text = "주소", Left = 12, Top = 68, Width = 70 };
            addr.SetBounds(86, 64, 658, 26); addr.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; addr.Text = Settings.Address;
            warn.SetBounds(12, 100, 730, 22); warn.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            var go = new Button { Text = "접속", Left = 12, Top = 128, Width = 200, Height = 40, Font = new Font("Segoe UI", 11, FontStyle.Bold) };
            var ids = new Button { Text = "mstsc 번호 보기 (mstsc /l)", Left = 224, Top = 128, Width = 220, Height = 40 };
            var setup = new Button { Text = "처음 설정 (게시자 신뢰)", Left = 456, Top = 128, Width = 200, Height = 40, Visible = false };
            host.Controls.AddRange(new Control[] { hint, l1, combo, browse, l2, addr, warn, go, ids, setup });
            setup.Click += delegate { MessageBox.Show(Launcher.Setup() + "\n(윈도우가 인증서 설치를 물으면 '예')"); CheckWarn(); };

            LoadFiles();
            combo.SelectedIndexChanged += delegate { addr.Enabled = combo.SelectedIndex == 0; };
            combo.SelectedIndex = Math.Max(0, files.IndexOf(Settings.LastRdp) + 1);
            addr.Enabled = combo.SelectedIndex == 0;

            foreach (int i in Settings.Monitors) if (i >= 0 && i < Screen.AllScreens.Length) panel.Selected.Add(i);
            if (panel.Selected.Count == 0) panel.Selected.Add(Math.Max(0, Array.FindIndex(Screen.AllScreens, s => s.Primary)));
            panel.Primary = panel.Selected.Contains(Settings.Primary) ? Settings.Primary : panel.Selected.Min();
            panel.Changed += delegate { CheckWarn(); };
            CheckWarn();

            browse.Click += delegate
            {
                using (var d = new OpenFileDialog { Filter = "원격 데스크톱 파일 (*.rdp)|*.rdp" })
                    if (d.ShowDialog() == DialogResult.OK)
                    {
                        if (!Settings.ExtraRdps.Contains(d.FileName)) Settings.ExtraRdps.Add(d.FileName);
                        LoadFiles(); combo.SelectedIndex = files.IndexOf(d.FileName) + 1;
                    }
            };
            ids.Click += delegate { try { Process.Start("mstsc.exe", "/l"); } catch (Exception ex) { MessageBox.Show(ex.Message); } };
            go.Click += delegate { Connect(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate
            {
                panel.Selected.RemoveWhere(i => i >= Screen.AllScreens.Length); panel.Refresh2(); CheckWarn();
            };
        }

        void LoadFiles()
        {
            files.Clear();
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            foreach (var d in new[] { docs, desk })
                try { files.AddRange(Directory.GetFiles(d, "*.rdp")); } catch { }
            files.AddRange(Settings.ExtraRdps.Where(File.Exists));
            files = files.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => Path.GetFileName(f)).ToList();
            combo.Items.Clear(); combo.Items.Add(DirectLabel);
            foreach (var f in files) combo.Items.Add(Path.GetFileName(f) + "   —   " + Path.GetDirectoryName(f));
        }

        void CheckWarn()
        {
            warn.Text = panel.Selected.Count == 0 ? "모니터를 하나 이상 고르세요."
                : !panel.Adjacent() ? "⚠ 고른 모니터가 서로 붙어 있지 않아요. mstsc가 거절하거나 이상하게 나올 수 있어요."
                : "";
        }

        void Connect()
        {
            if (panel.Selected.Count == 0) { MessageBox.Show("모니터를 하나 이상 고르세요."); return; }
            string target;
            if (combo.SelectedIndex == 0)
            {
                target = addr.Text.Trim();
                if (target.Length == 0) { MessageBox.Show("접속할 주소를 입력하세요."); return; }
            }
            else target = files[combo.SelectedIndex - 1];

            Settings.LastRdp = combo.SelectedIndex == 0 ? "" : target; Settings.Address = addr.Text.Trim();
            Settings.Monitors = panel.Selected.OrderBy(i => i).ToList(); Settings.Primary = panel.Primary;
            Settings.Save();
            try
            {
                string address = Launcher.AddressOf(target);
                if (address.Length == 0) { MessageBox.Show("이 .rdp 에서 full address 를 찾지 못했어요."); return; }
                Launcher.ApplyToDefaultRdp(Settings.Monitors, panel.Primary);
                Process.Start("mstsc.exe", "/v:" + address); // 파일 인자 없이 → Default.rdp 설정을 쓴다(게시자 경고 없음)
            }
            catch (Exception ex) { MessageBox.Show("접속 실패: " + ex.Message); }
        }
    }
}
