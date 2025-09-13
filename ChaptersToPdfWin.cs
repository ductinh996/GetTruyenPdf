// Convert ảnh
using ImageMagick;

// iText 9.3.0 (Layout)
using iText.IO.Image;
using iText.Kernel.Colors;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Layout;
using iText.Layout.Element;

using Microsoft.Playwright;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ChaptersToPdfWin
{
    public class MainForm : Form
    {
        // UI
        TextBox txtLinks, txtImgSelector, txtWorkdir, txtOutPrefix;
        NumericUpDown numConcurrency, numImgConcurrency, numDelayMin, numDelayMax, numTimeout, numMaxPageHeight, numGlobalHttpSlots, numRetry;
        CheckBox chkShowBrowser, chkCenterNarrow, chkWhiteBg, chkSpeedBlock, chkRespectServer;
        Button btnStart, btnPickWork, btnLoadFile, btnParseFromHtml;
        ProgressBar pbProgress; Label lblProgress; ListBox lstLog;

        // Throttle toàn cục
        SemaphoreSlim globalHttpSlots;
        string GlobalUA => "Mozilla/5.0 (Windows NT 10.0; Win64; x64) ChaptersToPDF-Friendly/1.0";

        public MainForm()
        {
            Text = "Chapters → 1 PDF cực dài (UserUnit) • iText 9.3.0";
            MinimumSize = new System.Drawing.Size(980, 780);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 10, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
            Controls.Add(root);

            // Row0: tiêu đề + nút
            var row0 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, AutoSize = true };
            row0.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row0.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row0.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var lbl0 = new Label { Text = "Danh sách link chương (mỗi dòng 1 link) — Tool đọc TỪ DƯỚI LÊN khi xuất PDF", AutoSize = true, Dock = DockStyle.Fill };
            btnLoadFile = new Button { Text = "Mở links.txt...", AutoSize = true };
            btnLoadFile.Click += (s, e) => LoadLinksFromFile();
            btnParseFromHtml = new Button { Text = "Dán HTML → Lấy href", AutoSize = true, Margin = new Padding(8, 0, 0, 0) };
            btnParseFromHtml.Click += (s, e) => ParseLinksFromHtmlClipboard();
            row0.Controls.Add(lbl0, 0, 0);
            row0.Controls.Add(btnLoadFile, 1, 0);
            row0.Controls.Add(btnParseFromHtml, 2, 0);
            root.Controls.Add(row0, 0, 0);

            // Row1: textbox links
            txtLinks = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
            root.Controls.Add(txtLinks, 0, 1);

            // Row2: selector ảnh
            var row2 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true };
            row2.Controls.Add(new Label { Text = "CSS selector ảnh trong trang chương:", AutoSize = true });
            txtImgSelector = new TextBox { Dock = DockStyle.Top, Text = "#chapter-detail img, .reading-detail img, .page-chapter img, .reading-content img" };
            row2.Controls.Add(txtImgSelector); root.Controls.Add(row2, 0, 2);

            // Row3: workdir
            var row3 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true };
            row3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); row3.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            txtWorkdir = new TextBox { Dock = DockStyle.Fill, Text = System.IO.Path.Combine(Environment.CurrentDirectory, "work") };
            btnPickWork = new Button { Text = "Chọn folder...", AutoSize = true };
            btnPickWork.Click += (s, e) => PickFolder(txtWorkdir);
            row3.Controls.Add(new Label { Text = "Thư mục tạm (lưu ảnh & links.txt):", AutoSize = true }, 0, 0);
            row3.SetColumnSpan(row3.Controls[row3.Controls.Count - 1], 2);
            row3.Controls.Add(txtWorkdir, 0, 1); row3.Controls.Add(btnPickWork, 1, 1);
            root.Controls.Add(row3, 0, 3);

            // Row4: prefix pdf
            var row4 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true };
            row4.Controls.Add(new Label { Text = "Tiền tố tên PDF (auto: <Tiêu đề> chap X–Y.pdf):", AutoSize = true });
            txtOutPrefix = new TextBox { Dock = DockStyle.Top, Text = System.IO.Path.Combine(Environment.CurrentDirectory, "Truyen_Dai") };
            row4.Controls.Add(txtOutPrefix); root.Controls.Add(row4, 0, 4);

            // Row5: params tải
            var row5 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 10, AutoSize = true };
            for (int i = 0; i < 10; i++) row5.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row5.Controls.Add(new Label { Text = "Chương song song:", AutoSize = true }, 0, 0);
            numConcurrency = new NumericUpDown { Minimum = 1, Maximum = 16, Value = 2, Width = 60 }; row5.Controls.Add(numConcurrency, 1, 0);
            row5.Controls.Add(new Label { Text = "Ảnh song song/chương:", AutoSize = true }, 2, 0);
            numImgConcurrency = new NumericUpDown { Minimum = 1, Maximum = 16, Value = 4, Width = 60 }; row5.Controls.Add(numImgConcurrency, 3, 0);
            row5.Controls.Add(new Label { Text = "Delay ảnh (ms):", AutoSize = true }, 4, 0);
            numDelayMin = new NumericUpDown { Minimum = 0, Maximum = 5000, Value = 150, Width = 70 }; row5.Controls.Add(numDelayMin, 5, 0);
            row5.Controls.Add(new Label { Text = "→", AutoSize = true }, 6, 0);
            numDelayMax = new NumericUpDown { Minimum = 0, Maximum = 5000, Value = 300, Width = 70 }; row5.Controls.Add(numDelayMax, 7, 0);
            row5.Controls.Add(new Label { Text = "Timeout (ms):", AutoSize = true }, 8, 0);
            numTimeout = new NumericUpDown { Minimum = 5000, Maximum = 120000, Value = 30000, Width = 90 }; row5.Controls.Add(numTimeout, 9, 0);
            root.Controls.Add(row5, 0, 5);

            // Row6: options
            var row6 = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
            chkShowBrowser = new CheckBox { Text = "Hiện Chromium (debug)" };
            chkCenterNarrow = new CheckBox { Text = "Canh giữa ảnh hẹp" };
            chkWhiteBg = new CheckBox { Text = "Nền trắng", Checked = true };
            chkSpeedBlock = new CheckBox { Text = "Chặn CSS/Font/Media", Checked = true };
            chkRespectServer = new CheckBox { Text = "Chế độ thân thiện server", Checked = true };
            row6.Controls.AddRange(new Control[] { chkShowBrowser, chkCenterNarrow, chkWhiteBg, chkSpeedBlock, chkRespectServer });
            row6.Controls.Add(new Label { Text = " | (tham khảo) Chiều cao trang (pt):" });
            numMaxPageHeight = new NumericUpDown { Minimum = 8000, Maximum = 20000, Value = 12000, Width = 90 };
            row6.Controls.Add(numMaxPageHeight);
            root.Controls.Add(row6, 0, 6);

            // Row7: throttle/retry
            var row7 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 6, AutoSize = true };
            for (int i = 0; i < 6; i++) row7.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row7.Controls.Add(new Label { Text = "Kết nối HTTP toàn cục:", AutoSize = true }, 0, 0);
            numGlobalHttpSlots = new NumericUpDown { Minimum = 1, Maximum = 32, Value = 6, Width = 70 }; row7.Controls.Add(numGlobalHttpSlots, 1, 0);
            row7.Controls.Add(new Label { Text = "Số lần retry:", AutoSize = true }, 2, 0);
            numRetry = new NumericUpDown { Minimum = 0, Maximum = 10, Value = 3, Width = 70 }; row7.Controls.Add(numRetry, 3, 0);
            root.Controls.Add(row7, 0, 7);

            // Row8: progress + start
            var row8 = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, AutoSize = true };
            row8.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row8.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row8.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pbProgress = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Value = 0 };
            lblProgress = new Label { Text = "0 / 0 (0%)", AutoSize = true };
            btnStart = new Button { Text = "Bắt đầu (1 PDF dài)", AutoSize = true };
            btnStart.Click += async (s, e) => await StartAsync();
            row8.Controls.Add(pbProgress, 0, 0); row8.Controls.Add(lblProgress, 1, 0); row8.Controls.Add(btnStart, 2, 0);
            root.Controls.Add(row8, 0, 8);

            // Row9: log
            lstLog = new ListBox { Dock = DockStyle.Fill };
            root.Controls.Add(lstLog, 0, 9);

            globalHttpSlots = new SemaphoreSlim((int)numGlobalHttpSlots.Value, (int)numGlobalHttpSlots.Maximum);
            numGlobalHttpSlots.ValueChanged += (s, e) =>
            {
                var v = (int)numGlobalHttpSlots.Value;
                globalHttpSlots = new SemaphoreSlim(v, v);
            };
        }

        // ===== Utils =====
        void Log(string s) { if (InvokeRequired) { BeginInvoke(new Action<string>(Log), s); return; } lstLog.Items.Add(s); lstLog.TopIndex = lstLog.Items.Count - 1; }
        void SetProgress(int value, int max)
        {
            if (InvokeRequired) { BeginInvoke(new Action<int, int>(SetProgress), value, max); return; }
            pbProgress.Maximum = Math.Max(1, max);
            pbProgress.Value = Math.Min(Math.Max(0, value), pbProgress.Maximum);
            var percent = (int)Math.Round(pbProgress.Value * 100.0 / pbProgress.Maximum);
            lblProgress.Text = $"{pbProgress.Value} / {pbProgress.Maximum} ({percent}%)";
        }
        void LoadLinksFromFile() { using var ofd = new OpenFileDialog { Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*" }; if (ofd.ShowDialog() == DialogResult.OK) txtLinks.Text = File.ReadAllText(ofd.FileName, Encoding.UTF8); }
        void PickFolder(TextBox target) { using var dlg = new FolderBrowserDialog(); if (dlg.ShowDialog() == DialogResult.OK) target.Text = dlg.SelectedPath; }

        // ==== Lấy URL từ href="..." (lọc /chapter-<số>/) & thao tác nút dán HTML ====
        static List<string> ExtractHrefs(string html)
        {
            var urls = new List<string>();
            if (string.IsNullOrWhiteSpace(html)) return urls;

            var rx = new Regex(@"href\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match m in rx.Matches(html))
            {
                var u = m.Groups[1].Value.Trim();
                if (!u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
                if (!Regex.IsMatch(u, @"/chapter-\d+/", RegexOptions.IgnoreCase)) continue; // chỉ lấy link chapter
                if (seen.Add(u)) urls.Add(u); // giữ thứ tự, loại trùng
            }
            return urls;
        }

        void ParseLinksFromHtmlClipboard()
        {
            try
            {
                if (!Clipboard.ContainsText())
                {
                    MessageBox.Show("Clipboard không có văn bản HTML/chuỗi.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var html = Clipboard.GetText(); // dán chuỗi giống anh gửi
                var urls = ExtractHrefs(html);

                if (urls.Count == 0)
                {
                    MessageBox.Show("Không tìm thấy URL chapter nào trong chuỗi.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                // giữ nguyên thứ tự từ trên xuống
                txtLinks.Text = string.Join(Environment.NewLine, urls);

                // lưu ra file để tool đọc
                Directory.CreateDirectory(txtWorkdir.Text);
                var outPath = System.IO.Path.Combine(txtWorkdir.Text, "links.txt");
                File.WriteAllLines(outPath, urls, Encoding.UTF8);

                Log($"Đã trích {urls.Count} link → {outPath}");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi parse HTML: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        static bool IsHttp(string u) =>
            !string.IsNullOrWhiteSpace(u) &&
            (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        static string SanitizeFileName(string name)
        {
            foreach (var c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Trim();
        }

        static int? ExtractChapterNumber(string url)
        {
            var m = Regex.Match(url, @"(?:chapter|chap)[^\d]*?(\d+)", RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var n)) return n;
            var m2 = Regex.Match(url, @"(\d+)(?:/)?$");
            if (m2.Success && int.TryParse(m2.Groups[1].Value, out var n2)) return n2;
            return null;
        }

        async Task EnsurePlaywrightInstalledAsync()
        {
            try { _ = await Playwright.CreateAsync(); }
            catch (Microsoft.Playwright.PlaywrightException)
            { Microsoft.Playwright.Program.Main(new[] { "install", "chromium" }); }
        }

        // ===== Magic bytes & Convert =====
        static string DetectExtByMagic(string path)
        {
            using var fs = File.OpenRead(path);
            Span<byte> h = stackalloc byte[12]; int n = fs.Read(h);
            if (n >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
            if (n >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return ".png";
            if (n >= 4 && h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46) return ".gif";
            if (n >= 12 && h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 && h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50) return ".webp";
            if (n >= 12 && h[4] == 0x66 && h[5] == 0x74 && h[6] == 0x79 && h[7] == 0x70) return ".avif";
            return ".bin";
        }
        static string EnsurePngOrJpeg(string path)
        {
            var extMagic = DetectExtByMagic(path);
            if (extMagic == ".jpg" || extMagic == ".png") return path;
            var outPath = System.IO.Path.ChangeExtension(path, ".png");
            using var img = new MagickImage(path);
            img.Strip(); img.ColorSpace = ColorSpace.sRGB;
            img.Write(outPath, MagickFormat.Png);
            return outPath;
        }

        // ===== Download ảnh (stream + retry + convert) =====
        async Task<bool> DownloadImageFriendlyAsync(HttpClient http, string imageUrl, string referer, string saveBase,
            int retries, int delayMinMs, int delayMaxMs, CancellationToken ct)
        {
            var rnd = new Random(unchecked(Environment.TickCount * 31 + Environment.CurrentManagedThreadId));
            int attempt = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                await globalHttpSlots.WaitAsync(ct);
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, imageUrl);
                    req.Headers.Referrer = new Uri(referer);
                    req.Headers.TryAddWithoutValidation("Accept", "image/jpeg,image/jpg,image/png,image/*;q=0.8,*/*;q=0.5");
                    req.Headers.UserAgent.ParseAdd(GlobalUA);
                    using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

                    if ((int)resp.StatusCode == 429 || (int)resp.StatusCode == 503)
                    {
                        TimeSpan wait = TimeSpan.FromSeconds(2 + attempt * 2);
                        if (resp.Headers.TryGetValues("Retry-After", out var vals) && int.TryParse(vals.FirstOrDefault(), out var s)) wait = TimeSpan.FromSeconds(Math.Max(2, s));
                        Log($"    · {resp.StatusCode} {imageUrl} → đợi {wait.TotalSeconds:N0}s rồi thử lại…");
                        await Task.Delay(wait, ct);
                    }
                    else
                    {
                        resp.EnsureSuccessStatusCode();
                        var tmpPath = saveBase + ".tmp";
                        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(tmpPath)!);
                        await using (var fs = File.Create(tmpPath, 81920, FileOptions.SequentialScan))
                        {
                            await (await resp.Content.ReadAsStreamAsync(ct)).CopyToAsync(fs, ct);
                        }

                        var realExt = DetectExtByMagic(tmpPath);
                        string rawPath = saveBase + realExt;
                        if (File.Exists(rawPath)) File.Delete(rawPath);
                        File.Move(tmpPath, rawPath);

                        string finalPath = EnsurePngOrJpeg(rawPath);
                        if (!string.Equals(finalPath, rawPath, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(rawPath); } catch { } }

                        int jitter = rnd.Next(Math.Min(delayMinMs, delayMaxMs), Math.Max(delayMinMs, delayMaxMs) + 1);
                        if (chkRespectServer.Checked && jitter > 0) await Task.Delay(jitter, ct);
                        return true;
                    }
                }
                catch (Exception) { /* retry */ }
                finally { globalHttpSlots.Release(); }

                attempt++; if (attempt > retries) return false;
                await Task.Delay(1000 * attempt, ct);
            }
        }

        // ===== MAIN =====
        async Task StartAsync()
        {
            btnStart.Enabled = false;
            try
            {
                // lấy links từ textbox (có thể vừa dán HTML → nút đã chắt lọc)
                var chapters = txtLinks.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(IsHttp).ToList();
                if (chapters.Count == 0)
                {
                    MessageBox.Show("Chưa có URL chương hợp lệ.", "Thiếu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                // đọc từ dưới lên khi xuất
                chapters.Reverse();
                Log($"Tổng số chương: {chapters.Count} (đọc từ dòng cuối lên)"); SetProgress(0, chapters.Count);

                var nums = chapters.Select(ExtractChapterNumber).Where(n => n.HasValue).Select(n => n.Value).ToList();
                int? minChap = nums.Count > 0 ? nums.Min() : null; int? maxChap = nums.Count > 0 ? nums.Max() : null;

                await EnsurePlaywrightInstalledAsync();
                string storyTitle = "Truyen";
                try
                {
                    var pw0 = await Playwright.CreateAsync();
                    await using var br0 = await pw0.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
                    var ctx0 = await br0.NewContextAsync(); var p0 = await ctx0.NewPageAsync();
                    await p0.GotoAsync(chapters.First(), new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 20000 });
                    storyTitle = await p0.EvaluateAsync<string>(@"() => { const pick=(...s)=>s.map(x=>document.querySelector(x)?.textContent?.trim()).find(Boolean); return pick('h1','.title','.post-title','.detail h1','.chapter-title')||document.title||'Truyen'; }");
                    await p0.CloseAsync(); await ctx0.CloseAsync();
                }
                catch { }
                storyTitle = SanitizeFileName(storyTitle);

                string autoPrefix = (minChap.HasValue && maxChap.HasValue) ? $"{storyTitle} chap {minChap}-{maxChap}" : $"{storyTitle} chap";
                if (string.IsNullOrWhiteSpace(txtOutPrefix.Text) || txtOutPrefix.Text.Trim().Equals(System.IO.Path.Combine(Environment.CurrentDirectory, "Truyen_Dai"), StringComparison.OrdinalIgnoreCase))
                    txtOutPrefix.Text = System.IO.Path.Combine(txtWorkdir.Text, autoPrefix);

                Directory.CreateDirectory(txtWorkdir.Text);
                string flatDir = System.IO.Path.Combine(txtWorkdir.Text, "_all");
                if (Directory.Exists(flatDir)) Directory.Delete(flatDir, true);
                Directory.CreateDirectory(flatDir);

                var handler = new SocketsHttpHandler
                {
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
                    MaxConnectionsPerServer = (int)numGlobalHttpSlots.Value,
                    KeepAlivePingPolicy = HttpKeepAlivePingPolicy.Always,
                    KeepAlivePingDelay = TimeSpan.FromSeconds(30),
                    KeepAlivePingTimeout = TimeSpan.FromSeconds(10),
                    EnableMultipleHttp2Connections = true
                };
                using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60) };

                var pw = await Playwright.CreateAsync();
                var browser = await pw.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = !chkShowBrowser.Checked });
                var ctx = await browser.NewContextAsync(new BrowserNewContextOptions { UserAgent = GlobalUA, ViewportSize = new ViewportSize { Width = 1280, Height = 1400 } });
                if (chkSpeedBlock.Checked)
                {
                    await ctx.RouteAsync("**/*", async route =>
                    {
                        var t = route.Request.ResourceType;
                        if (t == "document" || t == "script" || t == "xhr" || t == "fetch" || t == "image") await route.ContinueAsync(); else await route.AbortAsync();
                    });
                }

                var semChapters = new SemaphoreSlim((int)numConcurrency.Value, (int)numConcurrency.Value);
                int timeout = (int)numTimeout.Value, delayMin = (int)numDelayMin.Value, delayMax = (int)numDelayMax.Value, retries = (int)numRetry.Value;

                int globalIdx = 0, chaptersDone = 0;
                var chapterTasks = new List<Task>();
                var cts = new CancellationTokenSource();

                for (int i = 0; i < chapters.Count; i++)
                {
                    int chapNo = i + 1; string url = chapters[i];
                    await semChapters.WaitAsync();
                    chapterTasks.Add(Task.Run(async () =>
                    {
                        IPage page = null!;
                        try
                        {
                            page = await ctx.NewPageAsync();
                            Log($"[Chương {chapNo}] Mở: {url}");
                            await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = timeout });

                            await page.EvaluateAsync(@"async () => { const step=700; let sc=0; const el=document.scrollingElement||document.documentElement;
                                while(sc<el.scrollHeight - window.innerHeight - 10){ window.scrollBy(0,step); sc+=step; await new Promise(r=>setTimeout(r,120)); }}");

                            string selector = txtImgSelector.Text;
                            try { await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { Timeout = timeout }); } catch { }

                            var urls = await page.EvaluateAsync<string[]>(@"(sel) => { const a=[]; document.querySelectorAll(sel).forEach(img=>{
                                const s=img.currentSrc||img.src||img.getAttribute('data-src')||img.getAttribute('data-original')||img.getAttribute('data-lazy-src');
                                if(!s||/^data:/i.test(s)) return; try{ a.push(new URL(s, location.origin).toString()); }catch{} }); return a; }", selector);

                            Log($"[Chương {chapNo}] Ảnh: {urls.Length}");
                            var semImages = new SemaphoreSlim((int)numImgConcurrency.Value, (int)numImgConcurrency.Value);
                            var imgTasks = new List<Task>();
                            foreach (var u in urls)
                            {
                                await semImages.WaitAsync();
                                imgTasks.Add(Task.Run(async () =>
                                {
                                    try
                                    {
                                        int idxNow = Interlocked.Increment(ref globalIdx);
                                        string saveBase = System.IO.Path.Combine(flatDir, $"{idxNow:000000}");
                                        bool ok = await DownloadImageFriendlyAsync(http, u, new Uri(url).GetLeftPart(UriPartial.Authority), saveBase, retries, delayMin, delayMax, cts.Token);
                                        if (!ok) Log($"    ! Bỏ qua sau {retries} lần: {u}");
                                    }
                                    catch (Exception ex) { Log($"    ! Lỗi ảnh ({u}): {ex.Message}"); }
                                    finally { semImages.Release(); }
                                }));
                            }
                            await Task.WhenAll(imgTasks);
                        }
                        catch (Exception ex) { Log($"[Chương {chapNo}] Lỗi: {ex.Message}"); }
                        finally
                        {
                            try { if (page != null) await page.CloseAsync(); } catch { }
                            semChapters.Release();
                            int done = Interlocked.Increment(ref chaptersDone);
                            SetProgress(done, chapters.Count);
                        }
                    }));
                }
                await Task.WhenAll(chapterTasks);

                // === GHÉP THÀNH 1 FILE, 1 TRANG SIÊU DÀI (UserUnit) ===
                Log("Xuất 1 PDF dài…");
                string outPdf = txtOutPrefix.Text + ".pdf";
                MakeOneUltraLongPdf_UserUnit(flatDir, outPdf, centerNarrowImages: chkCenterNarrow.Checked, whiteBackground: chkWhiteBg.Checked);
                Log($"✅ XONG! {outPdf}");

                await ctx.CloseAsync(); await browser.CloseAsync();
            }
            catch (Exception ex) { Log("Lỗi tổng: " + ex.Message); }
            finally { btnStart.Enabled = true; }
        }

        // ===== GHÉP 1 FILE • 1 TRANG RẤT DÀI (UserUnit) =====
        static void MakeOneUltraLongPdf_UserUnit(string imagesFolder, string outPdf, bool centerNarrowImages, bool whiteBackground)
        {
            const double PX_TO_PT = 72.0 / 96.0;   // 96dpi → pt
            var filesIn = Directory.GetFiles(imagesFolder)
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                            f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.Ordinal).ToArray();
            if (filesIn.Length == 0) throw new Exception("Không tìm thấy ảnh để ghép PDF.");

            // PASS 1: lấy bề rộng lớn nhất & tổng chiều cao (pt gốc)
            int maxWpx = 0; double totalHeightPt = 0;
            foreach (var f in filesIn)
            {
                ImageData id;
                try { id = ImageDataFactory.Create(f); }
                catch { id = ImageDataFactory.Create(EnsurePngOrJpeg(f)); }

                int wpx = (int)Math.Round(id.GetWidth());
                int hpx = (int)Math.Round(id.GetHeight());
                if (wpx > maxWpx) maxWpx = wpx;
                totalHeightPt += hpx * PX_TO_PT;
            }
            if (maxWpx <= 0 || totalHeightPt <= 0) throw new Exception("Không xác định được kích thước ảnh.");

            double pageWidthPt = maxWpx * PX_TO_PT;

            // UserUnit: để pageHeightShown ≤ 14400 pt nhưng thực tế dài = totalHeightPt
            const double MAX_PT = 14400.0;
            double userUnit = Math.Max(1.0, Math.Ceiling(totalHeightPt / MAX_PT)); // 1,2,3,...
            double pageHeightShown = totalHeightPt / userUnit; // ≤ 14400
            if (pageHeightShown < 10) pageHeightShown = 10;
            if (pageWidthPt > MAX_PT)
            {
                double need = Math.Ceiling(pageWidthPt / MAX_PT);
                userUnit = Math.Max(userUnit, need);
                pageWidthPt = pageWidthPt / userUnit;
                pageHeightShown = totalHeightPt / userUnit;
            }

            // Writer: PDF ≥ 1.6 để dùng UserUnit
            var writer = new PdfWriter(
                outPdf,
                new WriterProperties()
                    .SetCompressionLevel(9)
                    .SetPdfVersion(PdfVersion.PDF_1_6)
            );
            var pdf = new PdfDocument(writer);

            var pageSize = new PageSize((float)pageWidthPt, (float)pageHeightShown);
            var page = pdf.AddNewPage(pageSize);

            // Gán UserUnit trực tiếp vào từ điển trang
            page.GetPdfObject().Put(PdfName.UserUnit, new iText.Kernel.Pdf.PdfNumber((float)userUnit));

            var doc = new Document(pdf, pageSize);
            doc.SetMargins(0, 0, 0, 0);

            if (whiteBackground)
            {
                var canvas = new PdfCanvas(page);
                canvas.SaveState();
                canvas.SetFillColor(new DeviceRgb(255, 255, 255));
                canvas.Rectangle(0, 0, (float)pageWidthPt, (float)pageHeightShown);
                canvas.Fill();
                canvas.RestoreState();
            }

            // PASS 2: dán ảnh (toạ độ & size đã chia theo userUnit)
            double cursorYTop = pageHeightShown;
            foreach (var path in filesIn)
            {
                ImageData id;
                try { id = ImageDataFactory.Create(path); }
                catch { id = ImageDataFactory.Create(EnsurePngOrJpeg(path)); }

                double wpt = id.GetWidth() * PX_TO_PT / userUnit;
                double hpt = id.GetHeight() * PX_TO_PT / userUnit;

                double x = (centerNarrowImages && wpt < pageWidthPt) ? (pageWidthPt - wpt) / 2.0 : 0.0;
                double yBottom = cursorYTop - hpt;

                var img = new iText.Layout.Element.Image(id).ScaleAbsolute((float)wpt, (float)hpt).SetFixedPosition(1, (float)x, (float)yBottom);
                doc.Add(img);

                cursorYTop -= hpt;
            }

            doc.Close(); pdf.Close();
        }
    }
}
