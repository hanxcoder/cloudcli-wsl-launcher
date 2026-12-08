using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace CloudCLI
{
    partial class MainForm : Form
    {
        // 0 = English, 1 = 简体中文, 2 = 繁體中文；可用 CLOUDCLI_LANG=en|zh-CN|zh-TW 强制
        static readonly int Lang = DetectLang();

        static int DetectLang()
        {
            string forced = (Environment.GetEnvironmentVariable("CLOUDCLI_LANG") ?? "").Trim().ToLowerInvariant();
            if (forced.Length > 0) return ParseLang(forced);
            return ParseLang((CultureInfo.CurrentUICulture.Name ?? "").ToLowerInvariant());
        }

        static int ParseLang(string tag)
        {
            if (tag.StartsWith("zh"))
            {
                if (tag.Contains("tw") || tag.Contains("hk") || tag.Contains("mo") || tag.Contains("hant")) return 2;
                return 1;
            }
            return 0;
        }

        static string LangName()
        {
            if (Lang == 1) return "zh-CN";
            if (Lang == 2) return "zh-TW";
            return "en-US";
        }

        static string T(string cn, string tw, string en)
        {
            if (Lang == 1) return cn;
            if (Lang == 2) return tw;
            return en;
        }

        static string NativeUiFontName()
        {
            if (Lang == 1) return "Microsoft YaHei UI";
            if (Lang == 2) return "Microsoft JhengHei UI";
            return "Segoe UI";
        }

        static string CssUiFontFamily()
        {
            if (Lang == 1) return "'Microsoft YaHei UI', 'Segoe UI', system-ui, sans-serif";
            if (Lang == 2) return "'Microsoft JhengHei UI', 'Segoe UI', system-ui, sans-serif";
            return "'Segoe UI Variable', 'Segoe UI', system-ui, -apple-system, sans-serif";
        }
        int Port = 3001;
        IPAddress serverAddress = IPAddress.Loopback;
        string Url { get { return LoopbackUrl(serverAddress); } }
        string setupMode;
        string setupDistro;
        string SetupFile { get { return Path.Combine(AppDir, "data", "setup.txt"); } }
        string LaunchCacheFile { get { return Path.Combine(AppDir, "data", "launch-cache.txt"); } }
        string ThemeFile { get { return Path.Combine(AppDir, "data", "theme.txt"); } }
        static readonly Color LightBg = Color.FromArgb(246, 244, 239);
        static readonly Color LightText = Color.FromArgb(55, 65, 81);
        Color startupBg = LightBg;

        static bool IsDarkColor(Color c)
        {
            return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) < 128;
        }

        static string CssRgb(Color c)
        {
            return string.Format(CultureInfo.InvariantCulture, "rgb({0},{1},{2})", c.R, c.G, c.B);
        }

        Color LoadStartupBg()
        {
            try
            {
                if (File.Exists(ThemeFile))
                {
                    string[] parts = File.ReadAllText(ThemeFile).Trim().Split(',');
                    byte r, g, b;
                    if (parts.Length == 3
                        && byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out r)
                        && byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out g)
                        && byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
                    {
                        return Color.FromArgb(r, g, b);
                    }
                }
            }
            catch { }
            return LightBg;
        }

        void UpdateStartupBg(Color c)
        {
            BackColor = c;
            if (status != null && !status.IsDisposed)
            {
                status.BackColor = c;
                status.ForeColor = IsDarkColor(c) ? Color.Gainsboro : LightText;
            }
            if (web != null && !web.IsDisposed)
            {
                web.BackColor = c;
                web.DefaultBackgroundColor = c;
            }
            if (c.R == startupBg.R && c.G == startupBg.G && c.B == startupBg.B && File.Exists(ThemeFile)) return;
            startupBg = c;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile));
                string temp = ThemeFile + ".tmp";
                File.WriteAllText(temp, c.R.ToString(CultureInfo.InvariantCulture) + ","
                    + c.G.ToString(CultureInfo.InvariantCulture) + ","
                    + c.B.ToString(CultureInfo.InvariantCulture));
                if (File.Exists(ThemeFile)) File.Replace(temp, ThemeFile, null);
                else File.Move(temp, ThemeFile);
            }
            catch { }
        }

        static bool IsValidCachedNode(string value)
        {
            return !string.IsNullOrEmpty(value) && (value == "node" || IsSafeUnixPath(value)
                || (value.StartsWith("./data/runtime/") && value.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) < 0));
        }

        bool TryLoadLaunchCache(out string distro, out string node, out string cloudCliPath)
        {
            distro = null;
            node = null;
            cloudCliPath = null;
            try
            {
                if (!File.Exists(LaunchCacheFile)) return false;
                var lines = File.ReadAllLines(LaunchCacheFile);
                if (lines.Length != 5 && lines.Length != 6) return false;
                if (lines[0] != setupMode || lines[1] != (setupDistro ?? "")) return false;
                string d = lines[2].Trim();
                string n = lines[3].Trim();
                string c = lines[4].Trim();
                if (!IsValidDistroName(d) || !IsValidCachedNode(n)) return false;
                if (c.Length > 0 && !IsSafeUnixPath(c)) return false;
                distro = d;
                node = n;
                cloudCliPath = c.Length > 0 ? c : null;
                return true;
            }
            catch { return false; }
        }

        void SaveLaunchCache(string distro, string node, string cloudCliPath)
        {
            try
            {
                if (string.IsNullOrEmpty(setupMode) || string.IsNullOrEmpty(distro) || string.IsNullOrEmpty(node)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(LaunchCacheFile));
                string temp = LaunchCacheFile + ".tmp";
                File.WriteAllLines(temp, new[] { setupMode, setupDistro ?? "", distro, node, cloudCliPath ?? "" });
                if (File.Exists(LaunchCacheFile)) File.Replace(temp, LaunchCacheFile, null);
                else File.Move(temp, LaunchCacheFile);
            }
            catch { }
        }

        void LoadSetup()
        {
            if (!File.Exists(SetupFile)) return;
            var lines = File.ReadAllLines(SetupFile);
            int port;
            if ((lines.Length != 2 && lines.Length != 3) || !int.TryParse(lines[1], out port) || port < 1 || port > 65535) return;
            if (lines[0] != "auto" && lines[0] != "existing" && lines[0] != "connect") return;
            string distro = null;
            if (lines.Length == 3)
            {
                string d = lines[2].Trim();
                if (d.Length > 0)
                {
                    if (!IsValidDistroName(d)) return;
                    if (lines[0] == "existing") distro = d;
                }
            }
            setupMode = lines[0];
            Port = port;
            setupDistro = distro;
        }

        void SaveSetup()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SetupFile));
            string temp = SetupFile + ".tmp";
            string[] payload = (setupMode == "existing" && !string.IsNullOrEmpty(setupDistro))
                ? new[] { setupMode, Port.ToString(CultureInfo.InvariantCulture), setupDistro }
                : new[] { setupMode, Port.ToString(CultureInfo.InvariantCulture) };
            File.WriteAllLines(temp, payload);
            if (File.Exists(SetupFile)) File.Replace(temp, SetupFile, null);
            else File.Move(temp, SetupFile);
        }

        bool webReady;
        bool showingInternalPage;
        bool showingProgressPage;
        bool directLaunch;
        string cachedDistro, cachedNode, cachedCli;
        bool setupSubmitting;
        readonly string[] stepStates = new string[4];
        readonly string[] stepDetails = new string[4];
        readonly int[] stepPercents = new[] { -1, -1, -1, -1 };
        sealed class WslUserChoice { public bool Skip; public string Username; public string Password; }
        TaskCompletionSource<WslUserChoice> wslUserTcs;
        Task<bool> webViewInitTask;

        Task<bool> EnsureWebViewAsync()
        {
            if (webReady && web != null && web.CoreWebView2 != null) return Task.FromResult(true);
            return webViewInitTask ?? (webViewInitTask = InitWebViewCoreAsync());
        }

        async Task<bool> InitWebViewCoreAsync()
        {
            if (webReady && web != null && web.CoreWebView2 != null) return true;

            string runtimeVersion = null;
            try { runtimeVersion = CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch { }
            if (string.IsNullOrEmpty(runtimeVersion))
            {
                Log("webview2 runtime missing");
                SetStatus(T("缺少 WebView2 Runtime，无法显示界面。", "缺少 WebView2 Runtime，無法顯示介面。", "Install the Microsoft Edge WebView2 Runtime to display CloudCLI."));
                PromptInstallRuntime();
                return false;
            }
            Log("webview2 runtime: " + runtimeVersion);

            try
            {
                string profile = Path.Combine(AppDir, "data", "webview2");
                string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CloudCLI", "webview2");
                try
                {
                    if (!Directory.Exists(profile) && Directory.Exists(legacy))
                    {
                        Log("migrating webview2 data from " + legacy);
                        CopyDir(legacy, profile);
                    }
                }
                catch (Exception ex) { Log("migrate failed: " + ex.Message); }
                Directory.CreateDirectory(profile);

                web = new WebView2();
                web.BackColor = startupBg;
                web.DefaultBackgroundColor = startupBg;
                web.Bounds = ClientRectangle;
                web.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                web.Visible = false;
                web.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = profile };
                Controls.Add(web);

                await web.EnsureCoreWebView2Async(null);
                if (exiting) return false;
                web.CoreWebView2.Settings.AreDevToolsEnabled = false;
                web.CoreWebView2.Settings.IsStatusBarEnabled = false;
                web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                string preCss = "html,body{background:" + CssRgb(startupBg) + ";color-scheme:" + (IsDarkColor(startupBg) ? "dark" : "light") + "}";
                await web.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(
                    "if(location.protocol==='http:'){var bg=null,done=false,docObs=null,lastBg=null,tId=null;" +
                    "var addBg=function(){var r=document.documentElement;if(!r||bg||done)return;bg=document.createElement('style');bg.id='__ccli_bg';bg.textContent='" + preCss + "';r.appendChild(bg);};" +
                    "var clearBg=function(){done=true;if(docObs){docObs.disconnect();docObs=null;}if(bg&&bg.parentNode){bg.parentNode.removeChild(bg);bg=null;}};" +
                    "if(document.documentElement){addBg();}else{docObs=new MutationObserver(function(){if(document.documentElement)addBg();});docObs.observe(document,{childList:true});}" +
                    "var pickBg=function(){var r=document.documentElement,b=document.body,root=document.getElementById('root');" +
                    "var els=[b,r,root&&root.firstElementChild];" +
                    "for(var i=0;i<els.length;i++){if(!els[i])continue;var cs=getComputedStyle(els[i]).backgroundColor;" +
                    "var m=cs&&cs.match(/rgba?\\((\\d+),\\s*(\\d+),\\s*(\\d+)(?:,\\s*([\\d.]+))?\\)/);" +
                    "if(m&&(m[4]===undefined||parseFloat(m[4])>0.05))return m[1]+','+m[2]+','+m[3];}return null;};" +
                    "var report=function(){var v=pickBg();if(v&&v!==lastBg){lastBg=v;chrome.webview.postMessage('theme:'+v);}};" +
                    "var sched=function(){clearTimeout(tId);tId=setTimeout(report,320);};" +
                    "var init=function(){var r=document.documentElement;if(!r)return;addBg();" +
                    "var s=document.createElement('style');s.textContent='input::-ms-reveal,input::-ms-clear{display:none!important}';(document.head||r).appendChild(s);" +
                    "var mo=new MutationObserver(sched);mo.observe(r,{attributes:true,attributeFilter:['class','data-theme','style']});" +
                    "if(document.body)mo.observe(document.body,{attributes:true,attributeFilter:['class','data-theme','style']});" +
                    "var root=document.getElementById('root');" +
                    "if(root&&root.childNodes.length===0){var settled=false;var finish=function(){if(!settled){settled=true;ro.disconnect();clearBg();report();setTimeout(report,350);}};" +
                    "var ro=new MutationObserver(function(){if(root.childNodes.length>0)requestAnimationFrame(finish);});ro.observe(root,{childList:true});setTimeout(finish,400);}" +
                    "else{requestAnimationFrame(function(){clearBg();report();setTimeout(report,350);});}};" +
                    "if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',init,{once:true});else init();}");
                if (exiting) return false;
                web.CoreWebView2.NewWindowRequested += delegate (object s, CoreWebView2NewWindowRequestedEventArgs e)
                {
                    e.Handled = true;
                    Uri target;
                    if (Uri.TryCreate(e.Uri, UriKind.Absolute, out target)
                        && (target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps))
                    {
                        try { Process.Start(target.AbsoluteUri); } catch { }
                    }
                };
                web.CoreWebView2.NavigationCompleted += delegate (object s2, CoreWebView2NavigationCompletedEventArgs ev)
                {
                    if (showingInternalPage && showingProgressPage)
                    {
                        SyncProgressToWeb();
                    }
                    else if (!showingInternalPage)
                    {
                        if (ev.IsSuccess) Log("navigation completed successfully");
                        else Log("navigation failed: " + ev.WebErrorStatus);
                    }
                    RevealWebView();
                };
                web.CoreWebView2.WebMessageReceived += async delegate (object s, CoreWebView2WebMessageReceivedEventArgs ev)
                {
                    try { await HandleWebMessageAsync(ev); }
                    catch (Exception e) { Log("web message failed: " + e); }
                };
                webReady = true;
                if (!connected && !exiting && showingProgressPage) ShowProgress("");
                return true;
            }
            catch (Exception e)
            {
                if (exiting) return false;
                Log("webview failed: " + e);
                SetStatus(T("WebView2 初始化失败：", "WebView2 初始化失敗：", "Could not initialize WebView2: ") + e.Message);
                PromptInstallRuntime();
                return false;
            }
        }

        async Task HandleWebMessageAsync(CoreWebView2WebMessageReceivedEventArgs ev)
        {
            if (exiting) return;
            string message;
            try { message = ev.TryGetWebMessageAsString(); }
            catch { return; }
            if (string.IsNullOrEmpty(message)) return;
            if (!showingInternalPage && message.StartsWith("theme:")
                && ev.Source != null && ev.Source.StartsWith(Url, StringComparison.OrdinalIgnoreCase))
            {
                string[] rgb = message.Substring("theme:".Length).Split(',');
                byte r, g, b;
                if (rgb.Length == 3
                    && byte.TryParse(rgb[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out r)
                    && byte.TryParse(rgb[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out g)
                    && byte.TryParse(rgb[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
                {
                    UpdateStartupBg(Color.FromArgb(r, g, b));
                }
                return;
            }
            if (connected || !showingInternalPage) return;

            var pendingUser = wslUserTcs;
            if (pendingUser != null)
            {
                if (message == "wsluser-skip")
                {
                    wslUserTcs = null;
                    pendingUser.TrySetResult(new WslUserChoice { Skip = true });
                    return;
                }
                if (message.StartsWith("wsluser|"))
                {
                    string rest = message.Substring("wsluser|".Length);
                    int sep = rest.IndexOf('|');
                    if (sep <= 0) return;
                    string user = rest.Substring(0, sep);
                    string pass = rest.Substring(sep + 1);
                    if (!Regex.IsMatch(user, "^[a-z_][a-z0-9_-]{0,31}$") || user == "root") return;
                    if (string.IsNullOrEmpty(pass) || pass.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0) return;
                    wslUserTcs = null;
                    pendingUser.TrySetResult(new WslUserChoice { Username = user, Password = pass });
                    return;
                }
            }

            if (setupSubmitting) return;

            string[] parts = message.Split('|');
            if ((parts.Length < 3 || parts.Length > 5) || parts[0] != "submit") return;
            string mode = parts[1];
            int chosenPort;
            if (mode != "auto" && mode != "existing" && mode != "connect") return;
            if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out chosenPort) || chosenPort < 1 || chosenPort > 65535) return;
            string chosenDistro = parts.Length >= 4 ? parts[3].Trim() : "";
            if (chosenDistro.Length > 0 && !IsValidDistroName(chosenDistro)) return;

            var agents = parts.Length == 5 && parts[4].Length > 0 ? parts[4].Split(',') : new string[0];
            if (agents.Length > 4 || (mode != "auto" && agents.Length > 0)) return;
            var unique = new System.Collections.Generic.HashSet<string>();
            foreach (string agent in agents)
                if (AgentName(agent) == null || !unique.Add(agent)) return;
            setupSubmitting = true;
            setupMode = mode;
            setupDistro = (mode == "existing" && chosenDistro.Length > 0) ? chosenDistro : null;
            Port = mode == "auto" ? 3001 : chosenPort;
            try
            {
                await StartFromWindowAsync(true, agents);
            }
            finally
            {
                setupSubmitting = false;
            }
        }


        enum PortState { Available, CloudCli, Occupied, Unreachable }
        static string AppDir;
        static string LogPath;
        static readonly object LogLock = new object();

        WebView2 web;
        Label status;

        NotifyIcon tray;
        ContextMenuStrip trayMenu;
        System.Windows.Forms.Timer serviceMonitor;
        Process ownedServer;
        bool connected;
        bool exiting;
        int failedChecks;

        public MainForm()
        {
            AppDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string logDir = Path.Combine(AppDir, "logs");
            try { Directory.CreateDirectory(logDir); } catch { }
            LogPath = Path.Combine(logDir, "launcher.log");
            lock (LogLock)
            {
                try
                {
                    if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 2 * 1024 * 1024)
                    {
                        File.Delete(LogPath + ".1");
                        File.Move(LogPath, LogPath + ".1");
                    }
                }
                catch (Exception e) { Log("could not rotate log: " + e.Message); }
            }
            Log("--- window start --- lang=" + LangName());
            startupBg = LoadStartupBg();

            Text = "CloudCLI";
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = startupBg;
            FitWindowToScreen(this, 1440, 900, 860, 580, false, Screen.FromPoint(Cursor.Position));

            try
            {
                string ico = Path.Combine(AppDir, "icon.ico");
                if (File.Exists(ico)) Icon = new Icon(ico);
            }
            catch { }

            status = new Label();
            status.Text = T("正在启动 CloudCLI…", "正在啟動 CloudCLI…", "Starting CloudCLI...");
            status.ForeColor = IsDarkColor(startupBg) ? Color.Gainsboro : LightText;
            status.BackColor = startupBg;
            status.TextAlign = ContentAlignment.MiddleCenter;
            status.Dock = DockStyle.Fill;
            status.Font = new Font(NativeUiFontName(), 12F);
            Controls.Add(status);

            KeyPreview = true;
            KeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F5 && web != null && web.CoreWebView2 != null && !showingInternalPage)
                {
                    web.CoreWebView2.Reload();
                    e.Handled = true;
                }
            };
            float menuFontSize = Lang == 0 ? 10f : 9.5f;
            trayMenuFont = new Font(NativeUiFontName(), menuFontSize, FontStyle.Regular, GraphicsUnit.Point);
            string agentLabel = T("安装 AI 编程工具", "安裝 AI 程式開發工具", "Install AI coding CLIs");
            string openLabel = T("打开 CloudCLI", "開啟 CloudCLI", "Open CloudCLI");
            string exitLabel = T("退出", "結束", "Quit");
            trayMenuRenderer = new TrayMenuRenderer();

            trayMenu = new TrayMenuPopup
            {
                AutoSize = true,
                Font = trayMenuFont,
                ShowCheckMargin = false,
                ShowImageMargin = false,
                Renderer = trayMenuRenderer
            };
            trayStatusHeader = CreateTrayStatusHeader(FormatTrayStatus());
            trayMenu.Items.Add(trayStatusHeader);
            trayMenu.Items.Add(new TraySeparator { AutoSize = false });
            trayMenu.Items.Add(CreateTrayMenuItem(agentLabel, async delegate { await ShowAgentInstallerAsync(agentLabel); }, hasChevron: true));
            trayMenu.Items.Add(CreateTrayMenuItem(openLabel, delegate { OpenWindow(); }));
            trayMenu.Items.Add(CreateTrayMenuItem(exitLabel, delegate { ExitLauncher(); }));
            RefreshTrayMenuBeforeOpen();
            trayMenu.Opening += delegate { RefreshTrayMenuBeforeOpen(); };
            trayMenu.SizeChanged += delegate { ApplyTrayMenuRegion(); };
            tray = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = "CloudCLI", ContextMenuStrip = trayMenu, Visible = true };
            tray.MouseClick += delegate (object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) OpenWindow();
            };

            serviceMonitor = new System.Windows.Forms.Timer { Interval = 5000 };
            serviceMonitor.Tick += async delegate { await CheckServiceAsync(); };
            Shown += async delegate
            {
                try
                {
                    try { LoadSetup(); }
                    catch (Exception e) { Log("could not read setup: " + e); }
                    if (setupMode == null)
                    {
                        await ShowSetupAsync(null);
                        return;
                    }
                    var webTask = EnsureWebViewAsync();
                    if (webTask.IsCompleted && !webTask.Result) return;
                    await StartFromWindowAsync(false, new string[0]);
                    await webTask;
                }
                catch (Exception e) { Log("window startup failed: " + e); }
            };
        }

        void OpenWindow()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        void ExitLauncher()
        {
            exiting = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && connected && !exiting)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            exiting = true;
            var pendingUser = wslUserTcs;
            if (pendingUser != null) pendingUser.TrySetCanceled();
            if (agentWindow != null && !agentWindow.IsDisposed) agentWindow.Close();
            serviceMonitor.Dispose();
            tray.Visible = false;
            tray.Dispose();
            trayMenu.Dispose();
            if (trayMenuFont != null) trayMenuFont.Dispose();
            StopOwnedServer();
            base.OnFormClosed(e);
        }

        async Task ShowPage()
        {
            UpdateStep(3, "active", T("正在加载 CloudCLI 界面…", "正在載入 CloudCLI 介面…", "Loading CloudCLI…"));
            if (!await EnsureWebViewAsync() || exiting) return;
            showingInternalPage = false;
            showingProgressPage = false;
            web.CoreWebView2.Navigate(Url);
            Log("navigated to " + Url);
        }

        static string RuntimePromptText()
        {
            if (Lang == 1) return "CloudCLI 需要 Microsoft Edge WebView2 Runtime。是否打开微软的下载页面？";
            if (Lang == 2) return "CloudCLI 需要 Microsoft Edge WebView2 Runtime。要前往 Microsoft 的下載頁面嗎？";
            return "CloudCLI requires the Microsoft Edge WebView2 Runtime. Open the Microsoft download page?";
        }

        void PromptInstallRuntime()
        {
            DialogResult r = MessageBox.Show(this, RuntimePromptText(), "CloudCLI", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r == DialogResult.Yes)
            {
                try { Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703"); }
                catch (Exception e) { Log("open download page failed: " + e.Message); }
            }
        }

        void SetStatus(string text)
        {
            try
            {
                Action apply = delegate
                {
                    status.Text = text;
                    if (webReady && showingInternalPage && web != null && web.CoreWebView2 != null)
                    {
                        web.CoreWebView2.ExecuteScriptAsync("window.__setStatus && window.__setStatus('" + JsEscape(text) + "');");
                    }
                    else
                    {
                        status.Visible = true;
                        status.BringToFront();
                    }
                };
                if (InvokeRequired) BeginInvoke(apply);
                else apply();
            }
            catch { }
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from))
            {
                try { File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true); } catch { }
            }
            foreach (string d in Directory.GetDirectories(from))
            {
                CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
            }
        }

        static void Log(string m)
        {
            lock (LogLock)
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("s") + "  " + m + "\r\n"); } catch { }
        }
    }
}