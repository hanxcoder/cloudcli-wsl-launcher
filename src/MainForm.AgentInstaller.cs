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
    partial class MainForm
    {
        static string AgentName(string key)
        {
            switch (key)
            {
                case "claude": return "Claude Code";
                case "codex": return "Codex CLI";
                case "cursor": return "Cursor CLI";
                case "opencode": return "OpenCode";
                default: return null;
            }
        }

        Form agentWindow;

        async Task ShowAgentInstallerAsync(string title)
        {
            if (agentWindow != null)
            {
                if (agentWindow.WindowState == FormWindowState.Minimized) agentWindow.WindowState = FormWindowState.Normal;
                agentWindow.Activate();
                return;
            }
            var dialog = new Form
            {
                Text = title,
                Icon = Icon,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                AutoScaleMode = AutoScaleMode.Dpi
            };
            Screen targetScreen = Visible ? Screen.FromControl(this) : Screen.FromPoint(Cursor.Position);
            FitWindowToScreen(dialog, 500, 380, 0, 0, true, targetScreen);
            dialog.DpiChanged += delegate (object sender, DpiChangedEventArgs e)
            {
                if (dialog.IsDisposed) return;
                FitWindowToScreen(dialog, 500, 380, 0, 0, true, Screen.FromControl(dialog), e.DeviceDpiNew);
            };
            var loading = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                ForeColor = LightText,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(NativeUiFontName(), 10.5F),
                Text = T("正在加载…", "正在載入…", "Loading…")
            };
            var view = new WebView2
            {
                BackColor = Color.White,
                DefaultBackgroundColor = Color.White,
                Bounds = dialog.ClientRectangle,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Visible = false,
                CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = Path.Combine(AppDir, "data", "webview2") }
            };
            Process install = null;
            bool busy = false;
            dialog.Controls.Add(view);
            dialog.Controls.Add(loading);
            loading.BringToFront();
            dialog.FormClosed += delegate
            {
                agentWindow = null;
                if (install != null)
                    try { install.StandardInput.Close(); } catch { }
            };
            agentWindow = dialog;
            var distroTask = Task.Run(delegate { return ListDistros(); });
            dialog.Show();
            try
            {
                await view.EnsureCoreWebView2Async(null);
                if (dialog.IsDisposed) return;
                view.CoreWebView2.Settings.AreDevToolsEnabled = false;
                view.CoreWebView2.Settings.IsStatusBarEnabled = false;
                view.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
                var distros = await distroTask;
                if (dialog.IsDisposed) return;
                bool allowInitialPage = true;
                view.CoreWebView2.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e)
                {
                    e.Cancel = !allowInitialPage || !(e.Uri == "about:blank" || e.Uri.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase));
                    if (!e.Cancel) allowInitialPage = false;
                };
                view.CoreWebView2.NavigationCompleted += delegate
                {
                    if (dialog.IsDisposed) return;
                    view.Bounds = dialog.ClientRectangle;
                    view.Visible = true;
                    view.BringToFront();
                    loading.Visible = false;
                    view.Focus();
                };
                view.CoreWebView2.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                view.CoreWebView2.WebMessageReceived += async delegate(object sender, CoreWebView2WebMessageReceivedEventArgs e)
                {
                    if (busy || allowInitialPage || !(e.Source == "about:blank" || e.Source.StartsWith("data:", StringComparison.OrdinalIgnoreCase))) return;
                    string message;
                    try { message = e.TryGetWebMessageAsString(); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; }
                    var parts = message.Split('|');
                    if (parts.Length != 2 || !distros.Contains(parts[0]) ||
                        AgentName(parts[1]) == null) return;
                    busy = true;
                    string result;
                    try
                    {
                        string distro = parts[0];
                        string node = await Task.Run(delegate { string ignored; return FindNode(distro, false, out ignored, true); });
                        if (dialog.IsDisposed) return;
                        var psi = new ProcessStartInfo("wsl.exe", DistroArgument(distro) + " --exec " + QuoteArgument(node)
                            + " ./launcher-service.cjs install-agent " + parts[1]) {
                            WorkingDirectory = AppDir, UseShellExecute = false, CreateNoWindow = true,
                            RedirectStandardInput = true };
                        install = Process.Start(psi);
                        bool finished = await Task.Run(delegate { return install.WaitForExit(600000); });
                        if (!finished)
                        {
                            install.StandardInput.Close();
                            throw new TimeoutException(T("安装超时。", "安裝逾時。", "Installation timed out."));
                        }
                        if (install.ExitCode != 0)
                            throw new InvalidOperationException(T("安装未完成，请查看详细原因： logs/ai-cli-install.log。",
                                "安裝未完成，請查看詳細原因： logs/ai-cli-install.log。",
                                "Installation did not finish. See logs/ai-cli-install.log.") + " (" + install.ExitCode + ")");
                        result = T("工具已就绪。请在 CloudCLI 的首次引导或设置中登录。", "工具已就緒。請在 CloudCLI 的初次設定或設定頁登入。",
                            "Ready. Sign in from CloudCLI onboarding or settings.");
                        if (ownedServer != null)
                            result += "\n" + T("请从托盘退出并重新打开 CloudCLI，使更改生效。", "請從通知區域結束並重新開啟 CloudCLI，讓變更生效。",
                                "Exit CloudCLI from the tray and reopen it to apply the change.");
                        else if (connected || setupMode == "connect")
                            result += "\n" + T("请确认自管服务的 PATH 包含工具和 Node 所在目录，然后重启该服务。", "請確認自管服務的 PATH 包含工具與 Node 所在目錄，然後重新啟動該服務。",
                                "Include the tool and Node directories in your service PATH, then restart that service.");
                    }
                    catch (Exception err) { result = err.Message; Log("AI CLI setup: " + result); }
                    finally
                    {
                        if (install != null) { install.Dispose(); install = null; }
                        busy = false;
                    }
                    if (!dialog.IsDisposed) view.CoreWebView2.PostWebMessageAsString(result);
                };
                var options = new StringBuilder();
                foreach (string d in distros)
                    options.Append("<option").Append(d == setupDistro ? " selected>" : ">").Append(Html(d)).Append("</option>");
                string subtitle = T("选择 WSL 发行版，一键安装或更新 AI 编程工具", "選擇 WSL 發行版，一鍵安裝或更新 AI 程式開發工具", "Choose a WSL distribution to install or update AI coding CLIs");
                string distroLabel = T("WSL 发行版", "WSL 發行版", "WSL distribution");
                string action = T("安装或更新", "安裝或更新", "Install or update");
                string waitText = T("正在安装或更新，请稍候…", "正在安裝或更新，請稍候…", "Installing or updating, please wait...");
                string initialResult = distros.Count == 0
                    ? Html(T("请先配置 WSL 发行版。", "請先設定 WSL 發行版。", "Set up a WSL distribution first."))
                    : "";
                view.NavigateToString("<!DOCTYPE html><html lang=\"" + LangName() + "\"><head><meta charset=\"utf-8\"><style>" + @"
                    * { box-sizing: border-box; margin: 0; padding: 0; }
                    button, input, select, textarea, pre { font-family: inherit; }
                    html, body {
                        height: 100%;
                        background: #ffffff;
                        color: #111827;
                        font-family: " + CssUiFontFamily() + @";
                        -webkit-font-smoothing: antialiased;
                        overflow: hidden;
                        user-select: none;
                    }
                    .panel {
                        height: 100%;
                        padding: 20px 24px;
                        display: flex;
                        flex-direction: column;
                    }
                    .subtitle {
                        font-size: 13px;
                        color: #4b5563;
                        line-height: 1.5;
                        margin-bottom: 16px;
                    }
                    .field-row {
                        display: flex;
                        align-items: center;
                        justify-content: space-between;
                        gap: 12px;
                        padding-bottom: 16px;
                        border-bottom: 1px solid #e5e7eb;
                    }
                    .field-label { font-size: 13px; font-weight: 600; color: #111827; }
                    .distro-select {
                        min-width: 170px;
                        max-width: 240px;
                        height: 34px;
                        padding: 0 10px;
                        border-radius: 6px;
                        border: 1px solid #d1d5db;
                        background: #ffffff;
                        color: #111827;
                        font-size: 13px;
                        outline: none;
                        transition: border-color 0.15s ease, box-shadow 0.15s ease;
                    }
                    .distro-select:focus {
                        border-color: #2563eb;
                        box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.15);
                    }
                    .distro-select:disabled { opacity: 0.55; cursor: not-allowed; }
                    .distro-select option { background: #ffffff; color: #111827; }
                    .section-title {
                        font-size: 13px;
                        font-weight: 600;
                        color: #111827;
                        margin: 16px 0 10px;
                    }
                    .agent-grid {
                        display: grid;
                        grid-template-columns: 1fr 1fr;
                        gap: 10px;
                    }
                    .agent-btn {
                        height: 40px;
                        padding: 0 14px;
                        border-radius: 6px;
                        border: 1px solid #d1d5db;
                        background: #f9fafb;
                        color: #111827;
                        font-size: 13.5px;
                        font-weight: 500;
                        cursor: pointer;
                        transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease, transform 0.08s ease, box-shadow 0.15s ease;
                    }
                    .agent-btn:hover:not(:disabled) {
                        background: #eff6ff;
                        border-color: #2563eb;
                        color: #1d4ed8;
                    }
                    .agent-btn:active:not(:disabled) { transform: scale(0.985); }
                    .agent-btn:focus-visible {
                        outline: none;
                        border-color: #2563eb;
                        box-shadow: 0 0 0 3px rgba(37, 99, 235, 0.15);
                    }
                    .agent-btn:disabled { opacity: 0.5; cursor: not-allowed; }
                    .wait { display: none; margin-top: 16px; }
                    .wait.show { display: block; }
                    .wait-head {
                        display: flex;
                        align-items: center;
                        justify-content: space-between;
                        gap: 10px;
                        margin-bottom: 8px;
                    }
                    .wait-text { font-size: 12.5px; color: #4b5563; }
                    .wait-timer {
                        font-size: 12px;
                        font-family: ui-monospace, 'Cascadia Mono', Consolas, monospace;
                        font-variant-numeric: tabular-nums;
                        color: #1d4ed8;
                        flex-shrink: 0;
                    }
                    .subbar {
                        height: 4px;
                        border-radius: 999px;
                        background: rgba(15, 23, 42, 0.08);
                        overflow: hidden;
                    }
                    .subbar-fill {
                        height: 100%;
                        width: 38%;
                        border-radius: 999px;
                        background: linear-gradient(90deg, transparent, #3b82f6, #60a5fa, transparent);
                        animation: subslide 1.35s ease-in-out infinite;
                    }
                    @keyframes subslide {
                        0% { transform: translateX(-110%); }
                        100% { transform: translateX(280%); }
                    }
                    .result {
                        margin-top: 14px;
                        padding: 10px 12px;
                        border-radius: 6px;
                        background: #f9fafb;
                        border: 1px solid #e5e7eb;
                        font-size: 12.5px;
                        line-height: 1.55;
                        color: #374151;
                        white-space: pre-wrap;
                        overflow-wrap: anywhere;
                        user-select: text;
                        max-height: 90px;
                        overflow-y: auto;
                    }
                    .result:empty { display: none; }
                    @media (max-height: 350px) {
                        html, body { overflow-y: auto; }
                        .panel { height: auto; padding: 14px 18px; }
                    }
                    </style></head><body>
                    <main class=""panel"">
                        <p class=""subtitle"">" + Html(subtitle) + @"</p>
                        <div class=""field-row"">
                            <label class=""field-label"" for=""d"">" + Html(distroLabel) + @"</label>
                            <select id=""d"" class=""distro-select"">" + options + @"</select>
                        </div>
                        <div class=""section-title"">" + Html(action) + @"</div>
                        <div class=""agent-grid"" id=""agents"">
                            <button type=""button"" class=""agent-btn"" value=""claude"">Claude Code</button>
                            <button type=""button"" class=""agent-btn"" value=""cursor"">Cursor CLI</button>
                            <button type=""button"" class=""agent-btn"" value=""opencode"">OpenCode</button>
                            <button type=""button"" class=""agent-btn"" value=""codex"">Codex CLI</button>
                        </div>
                        <div class=""wait"" id=""wait"">
                            <div class=""wait-head"">
                                <span class=""wait-text"">" + Html(waitText) + @"</span>
                                <span class=""wait-timer"" id=""elapsed"">00:00</span>
                            </div>
                            <div class=""subbar""><div class=""subbar-fill""></div></div>
                        </div>
                        <pre role=""status"" class=""result"" id=""result"">" + initialResult + @"</pre>
                    </main><script>
                    var d = document.getElementById('d'),
                        agents = document.getElementById('agents'),
                        btns = agents.querySelectorAll('button'),
                        wait = document.getElementById('wait'),
                        elapsed = document.getElementById('elapsed'),
                        result = document.getElementById('result'),
                        busy = false,
                        timer = null;
                    function setDisabled(flag) {
                        d.disabled = flag;
                        var dis = flag || !d.value;
                        for (var i = 0; i < btns.length; i++) btns[i].disabled = dis;
                    }
                    function fmt(sec) {
                        var m = Math.floor(sec / 60), s = sec % 60;
                        return (m < 10 ? '0' : '') + m + ':' + (s < 10 ? '0' : '') + s;
                    }
                    setDisabled(false);
                    d.onchange = function() { if (!busy) setDisabled(false); };
                    agents.onclick = function(e) {
                        var btn = e.target.closest('button');
                        if (!btn || btn.disabled || busy || !d.value) return;
                        busy = true;
                        setDisabled(true);
                        result.textContent = '';
                        wait.classList.add('show');
                        var start = Date.now();
                        var tick = function() { elapsed.textContent = fmt(Math.floor((Date.now() - start) / 1000)); };
                        tick();
                        timer = setInterval(tick, 1000);
                        chrome.webview.postMessage(d.value + '|' + btn.value);
                    };
                    chrome.webview.addEventListener('message', function(e) {
                        clearInterval(timer);
                        timer = null;
                        busy = false;
                        wait.classList.remove('show');
                        result.textContent = e.data;
                        setDisabled(false);
                    });
                    </script></body></html>");
            }
            catch (Exception err)
            {
                if (dialog.IsDisposed) return;
                Log("AI CLI window: " + err.Message);
                dialog.Controls.Clear();
                view.Dispose();
                loading.Dispose();
                dialog.Controls.Add(new Label { Dock = DockStyle.Fill, BackColor = Color.White, ForeColor = LightText, Font = new Font(NativeUiFontName(), 10.5F), TextAlign = ContentAlignment.MiddleCenter,
                    Text = T("无法打开安装页面，请检查 WebView2 Runtime。", "無法開啟安裝頁面，請檢查 WebView2 Runtime。",
                        "Could not open the installer page. Check the WebView2 Runtime.") });
            }
        }
    }
}
