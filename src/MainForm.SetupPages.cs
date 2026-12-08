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
        async Task ShowSetupAsync(string error)
        {
            var distroTask = Task.Run(delegate { return ListDistros(5000); });
            bool ready = await EnsureWebViewAsync();
            var distros = await distroTask;
            if (exiting || !ready) return;
            ShowSetup(error, distros);
        }

        void RevealWebView()
        {
            if (exiting || web == null || web.IsDisposed) return;
            if (!web.Visible)
            {
                web.Bounds = ClientRectangle;
                web.Visible = true;
            }
            web.BringToFront();
            status.Visible = false;
            web.Focus();
        }

        void ShowSetup(string error, System.Collections.Generic.IList<string> distros = null)
        {
            if (!webReady || web == null || web.CoreWebView2 == null)
            {
                SetStatus(error ?? T("缺少 WebView2 Runtime，无法显示设置界面。", "缺少 WebView2 Runtime，無法顯示設定介面。", "WebView2 Runtime is required to display setup."));
                return;
            }
            showingInternalPage = true;
            showingProgressPage = false;
            web.CoreWebView2.NavigateToString(BuildSetupHtml(error, distros));
            if (web.Visible) web.Focus();
        }

        void ResetProgress()
        {
            for (int i = 0; i < stepStates.Length; i++)
            {
                stepStates[i] = "pending";
                stepDetails[i] = "";
                stepPercents[i] = -1;
            }
        }

        void ShowProgress(string initialDetail)
        {
            if (directLaunch)
            {
                stepStates[3] = "active";
                stepDetails[3] = T("正在启动 CloudCLI…", "正在啟動 CloudCLI…", "Starting CloudCLI…");
            }
            else if (string.IsNullOrEmpty(stepStates[0]) || stepStates[0] == "pending")
            {
                stepStates[0] = "active";
                stepDetails[0] = initialDetail ?? "";
            }
            showingProgressPage = true;
            if (!webReady || web == null || web.CoreWebView2 == null)
            {
                SetStatus(initialDetail);
                return;
            }
            showingInternalPage = true;
            web.CoreWebView2.NavigateToString(BuildProgressHtml());
        }

        void ShowWslUserSetup(string distro, string error)
        {
            if (!webReady || web == null || web.CoreWebView2 == null) return;
            showingInternalPage = true;
            showingProgressPage = false;
            web.CoreWebView2.NavigateToString(BuildWslUserHtml(distro, error));
            if (web.Visible) web.Focus();
        }

        string BuildWslUserHtml(string distro, string error)
        {
            string title = T("创建 WSL Linux 用户", "建立 WSL Linux 使用者", "Create WSL Linux user");
            string subtitle = string.Format(T(
                "发行版 {0} 已安装完成，目前仅有 root 账户。请设置一个日常使用的 Linux 用户名和密码（之后可直接用它管理代码与登录工具）。",
                "發行版 {0} 已安裝完成，目前僅有 root 帳戶。請設定一個日常使用的 Linux 使用者名稱與密碼。",
                "Distribution {0} is installed and currently only has root. Create a standard Linux user account to run CloudCLI and your coding CLIs."), distro);
            string userLabel = T("Linux 用户名", "Linux 使用者名稱", "Linux username");
            string userHint = T("小写字母或下划线开头，支持小写字母、数字、- 和 _", "小寫字母或底線開頭，支援小寫字母、數字、- 與 _", "Start with a-z or _; lowercase letters, digits, - and _");
            string userErrText = T("请输入有效的 Linux 用户名（不能为 root）", "請輸入有效的 Linux 使用者名稱（不可為 root）", "Enter a valid Linux username (cannot be root)");
            string passLabel = T("密码", "密碼", "Password");
            string passConfirmLabel = T("确认密码", "確認密碼", "Confirm password");
            string passErrText = T("密码不能为空", "密碼不可為空", "Password is required");
            string mismatchText = T("两次输入的密码不一致", "兩次輸入的密碼不一致", "Passwords do not match");
            string submitText = T("创建用户并继续", "建立使用者並繼續", "Create user & continue");
            string creatingText = T("正在创建…", "正在建立…", "Creating…");
            string skipText = T("跳过，暂用 root 继续", "略過，暫以 root 繼續", "Skip (continue as root)");

            string errorHtml = "";
            if (!string.IsNullOrEmpty(error))
            {
                errorHtml = @"<div class=""alert"" role=""alert"">
                    <svg class=""alert-icon"" width=""18"" height=""18"" viewBox=""0 0 24 24"" fill=""none"">
                        <circle cx=""12"" cy=""12"" r=""9.5"" stroke=""#f87171"" stroke-width=""1.8""/>
                        <path d=""M12 7.5V12.5"" stroke=""#f87171"" stroke-width=""1.8"" stroke-linecap=""round""/>
                        <circle cx=""12"" cy=""16.2"" r=""1"" fill=""#f87171""/>
                    </svg>
                    <div class=""alert-text"">" + Html(error) + @"</div>
                </div>";
            }

            return "<!DOCTYPE html><html lang=\"" + LangName() + "\"><head><meta charset=\"utf-8\">"
                + "<style>" + SharedCss() + @"
                .card {
                    margin: auto;
                    width: 100%;
                    max-width: 480px;
                    background: var(--surface);
                    border: 1px solid var(--border);
                    border-radius: 20px;
                    padding: 30px;
                    box-shadow: 0 24px 64px rgba(0, 0, 0, 0.55), 0 1px 0 rgba(255, 255, 255, 0.04) inset;
                }
                .header {
                    display: flex;
                    align-items: center;
                    gap: 14px;
                    margin-bottom: 18px;
                }
                .logo {
                    width: 44px;
                    height: 44px;
                    border-radius: 12px;
                    background: linear-gradient(145deg, rgba(59, 130, 246, 0.2), rgba(99, 102, 241, 0.08));
                    border: 1px solid rgba(96, 165, 250, 0.28);
                    display: flex;
                    align-items: center;
                    justify-content: center;
                    flex-shrink: 0;
                }
                .title { font-size: 19px; font-weight: 600; color: var(--text); letter-spacing: -0.01em; }
                .subtitle { font-size: 13px; color: var(--text-secondary); line-height: 1.5; margin-bottom: 20px; }
                .alert {
                    display: flex;
                    align-items: flex-start;
                    gap: 10px;
                    background: var(--danger-bg);
                    border: 1px solid var(--danger-border);
                    border-radius: 12px;
                    padding: 12px 14px;
                    margin-bottom: 18px;
                }
                .alert-icon { flex-shrink: 0; margin-top: 1px; }
                .alert-text {
                    font-size: 13px;
                    line-height: 1.55;
                    color: var(--danger-text);
                    user-select: text;
                    word-break: break-word;
                }
                .fields { display: flex; flex-direction: column; gap: 14px; }
                .field { display: flex; flex-direction: column; gap: 6px; }
                .label { font-size: 13px; font-weight: 500; color: var(--text); }
                .hint { font-size: 11.5px; color: var(--text-muted); }
                .input {
                    width: 100%;
                    height: 40px;
                    padding: 0 12px;
                    border-radius: 10px;
                    border: 1px solid var(--border-strong);
                    background: #0d0e12;
                    color: var(--text);
                    font-size: 14px;
                    outline: none;
                    transition: border-color 0.15s ease, box-shadow 0.15s ease;
                }
                .input:focus {
                    border-color: var(--accent);
                    box-shadow: 0 0 0 3px rgba(59, 130, 246, 0.18);
                }
                .input.invalid {
                    border-color: #ef4444;
                    box-shadow: 0 0 0 3px rgba(239, 68, 68, 0.18);
                }
                .err { display: none; font-size: 12px; color: var(--danger-text); }
                .err.show { display: block; }
                .actions { margin-top: 22px; display: flex; flex-direction: column; gap: 10px; }
                .btn {
                    width: 100%;
                    height: 42px;
                    border: none;
                    border-radius: 12px;
                    background: var(--accent);
                    color: #fff;
                    font-size: 14px;
                    font-weight: 600;
                    cursor: pointer;
                    transition: background 0.15s ease, opacity 0.15s ease;
                }
                .btn:hover:not(:disabled) { background: var(--accent-hover); }
                .btn:disabled { opacity: 0.6; cursor: not-allowed; }
                .btn-ghost {
                    width: 100%;
                    height: 36px;
                    border: 1px solid var(--border);
                    border-radius: 10px;
                    background: transparent;
                    color: var(--text-secondary);
                    font-size: 13px;
                    cursor: pointer;
                    transition: background 0.15s ease, color 0.15s ease;
                }
                .btn-ghost:hover:not(:disabled) { background: rgba(255, 255, 255, 0.04); color: var(--text); }
                .btn-ghost:disabled { opacity: 0.5; cursor: not-allowed; }
                </style></head><body>
                <main class=""card"">
                    <div class=""header"">
                        <div class=""logo"">" + LogoSvg() + @"</div>
                        <h1 class=""title"">" + Html(title) + @"</h1>
                    </div>
                    <p class=""subtitle"">" + Html(subtitle) + @"</p>
                    " + errorHtml + @"
                    <div class=""fields"">
                        <div class=""field"">
                            <label class=""label"" for=""uInput"">" + Html(userLabel) + @"</label>
                            <input class=""input"" id=""uInput"" type=""text"" placeholder=""ubuntu"" autocomplete=""off"" spellcheck=""false"" />
                            <div class=""hint"">" + Html(userHint) + @"</div>
                            <div class=""err"" id=""uErr"">" + Html(userErrText) + @"</div>
                        </div>
                        <div class=""field"">
                            <label class=""label"" for=""pInput"">" + Html(passLabel) + @"</label>
                            <input class=""input"" id=""pInput"" type=""password"" />
                            <div class=""err"" id=""pErr"">" + Html(passErrText) + @"</div>
                        </div>
                        <div class=""field"">
                            <label class=""label"" for=""p2Input"">" + Html(passConfirmLabel) + @"</label>
                            <input class=""input"" id=""p2Input"" type=""password"" />
                            <div class=""err"" id=""p2Err"">" + Html(mismatchText) + @"</div>
                        </div>
                    </div>
                    <div class=""actions"">
                        <button class=""btn"" id=""createBtn"" type=""button"">" + Html(submitText) + @"</button>
                        <button class=""btn-ghost"" id=""skipBtn"" type=""button"">" + Html(skipText) + @"</button>
                    </div>
                </main>
                <script>
                    var uInput = document.getElementById('uInput');
                    var pInput = document.getElementById('pInput');
                    var p2Input = document.getElementById('p2Input');
                    var uErr = document.getElementById('uErr');
                    var pErr = document.getElementById('pErr');
                    var p2Err = document.getElementById('p2Err');
                    var createBtn = document.getElementById('createBtn');
                    var skipBtn = document.getElementById('skipBtn');
                    var busy = false;

                    function validUser() {
                        var u = (uInput.value || '').trim();
                        return /^[a-z_][a-z0-9_-]{0,31}$/.test(u) && u !== 'root';
                    }

                    uInput.addEventListener('input', function() {
                        var ok = validUser();
                        uInput.classList.toggle('invalid', !ok);
                        uErr.classList.toggle('show', !ok);
                    });

                    function submitUser() {
                        if (busy) return;
                        var u = (uInput.value || '').trim();
                        var p = pInput.value || '';
                        var p2 = p2Input.value || '';
                        var okU = validUser();
                        var okP = p.length > 0 && p.indexOf('\n') === -1 && p.indexOf('\r') === -1;
                        var okP2 = p === p2;
                        uInput.classList.toggle('invalid', !okU);
                        uErr.classList.toggle('show', !okU);
                        pInput.classList.toggle('invalid', !okP);
                        pErr.classList.toggle('show', !okP);
                        p2Input.classList.toggle('invalid', !okP2);
                        p2Err.classList.toggle('show', !okP2);
                        if (!okU) { uInput.focus(); return; }
                        if (!okP) { pInput.focus(); return; }
                        if (!okP2) { p2Input.focus(); return; }
                        busy = true;
                        createBtn.disabled = true;
                        skipBtn.disabled = true;
                        createBtn.textContent = '" + JsEscape(creatingText) + @"';
                        window.chrome.webview.postMessage('wsluser|' + u + '|' + p);
                    }

                    createBtn.addEventListener('click', submitUser);
                    skipBtn.addEventListener('click', function() {
                        if (busy) return;
                        busy = true;
                        createBtn.disabled = true;
                        skipBtn.disabled = true;
                        window.chrome.webview.postMessage('wsluser-skip');
                    });
                    document.addEventListener('keydown', function(e) {
                        if (e.key === 'Enter' && e.target.tagName !== 'BUTTON') { e.preventDefault(); submitUser(); }
                    });
                    uInput.focus();
                </script></body></html>";
        }

        void UpdateStep(int index, string state, string detail)
        {
            if (index < 0 || index >= stepStates.Length) return;
            try
            {
                Action apply = delegate
                {
                    stepStates[index] = state ?? "pending";
                    stepDetails[index] = detail ?? "";
                    if (stepStates[index] == "done" || stepStates[index] == "error" || stepStates[index] == "pending")
                        stepPercents[index] = -1;
                    if (!string.IsNullOrEmpty(detail)) status.Text = detail;
                    if (webReady && showingInternalPage && showingProgressPage && web != null && web.CoreWebView2 != null)
                    {
                        web.CoreWebView2.ExecuteScriptAsync("window.__setStep && window.__setStep("
                            + index.ToString(CultureInfo.InvariantCulture) + ",'"
                            + JsEscape(stepStates[index]) + "','" + JsEscape(stepDetails[index]) + "');");
                    }
                };
                if (InvokeRequired) BeginInvoke(apply);
                else apply();
            }
            catch { }
        }

        void UpdateStepProgress(int index, int percent)
        {
            if (index < 0 || index >= stepPercents.Length) return;
            try
            {
                Action apply = delegate
                {
                    stepPercents[index] = percent;
                    if (webReady && showingInternalPage && showingProgressPage && web != null && web.CoreWebView2 != null)
                    {
                        web.CoreWebView2.ExecuteScriptAsync("window.__setStepProgress && window.__setStepProgress("
                            + index.ToString(CultureInfo.InvariantCulture) + ","
                            + percent.ToString(CultureInfo.InvariantCulture) + ");");
                    }
                };
                if (InvokeRequired) BeginInvoke(apply);
                else apply();
            }
            catch { }
        }

        void SyncProgressToWeb()
        {
            if (!webReady || !showingInternalPage || !showingProgressPage || web == null || web.CoreWebView2 == null) return;
            var sb = new StringBuilder();
            for (int i = 0; i < stepStates.Length; i++)
            {
                sb.Append("window.__setStep && window.__setStep(")
                  .Append(i.ToString(CultureInfo.InvariantCulture)).Append(",'")
                  .Append(JsEscape(stepStates[i] ?? "pending")).Append("','")
                  .Append(JsEscape(stepDetails[i] ?? "")).Append("');");
                if (stepPercents[i] != -1)
                {
                    sb.Append("window.__setStepProgress && window.__setStepProgress(")
                      .Append(i.ToString(CultureInfo.InvariantCulture)).Append(",")
                      .Append(stepPercents[i].ToString(CultureInfo.InvariantCulture)).Append(");");
                }
            }
            web.CoreWebView2.ExecuteScriptAsync(sb.ToString());
        }

        static string JsEscape(string value)
        {
            if (value == null) return "";
            return value.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "").Replace("\n", "\\n").Replace("</", "<\\/");
        }

        static string Html(string value)
        {
            return WebUtility.HtmlEncode(value ?? "");
        }

        static string SharedCss(bool dark = false, string bgOverride = null)
        {
            string darkBg = string.IsNullOrEmpty(bgOverride) ? "#141414" : bgOverride;
            string css = @"
                :root {
                    color-scheme: " + (dark ? "dark" : "light") + @";
                    --bg: " + (dark ? darkBg : "#f6f4ef") + @";
                    --surface: " + (dark ? "#1b1c20" : "#ffffff") + @";
                    --surface-hover: " + (dark ? "#22242a" : "#f9fafb") + @";
                    --surface-active: " + (dark ? "#171e2b" : "#eff6ff") + @";
                    --border: " + (dark ? "rgba(255, 255, 255, 0.09)" : "rgba(15, 23, 42, 0.10)") + @";
                    --border-strong: " + (dark ? "rgba(255, 255, 255, 0.18)" : "rgba(15, 23, 42, 0.20)") + @";
                    --accent: " + (dark ? "#3b82f6" : "#2563eb") + @";
                    --accent-hover: " + (dark ? "#2563eb" : "#1d4ed8") + @";
                    --accent-soft: " + (dark ? "rgba(59, 130, 246, 0.14)" : "rgba(37, 99, 235, 0.10)") + @";
                    --text: " + (dark ? "#f3f4f6" : "#111827") + @";
                    --text-secondary: " + (dark ? "#9ca3af" : "#4b5563") + @";
                    --text-muted: #6b7280;
                    --danger-bg: " + (dark ? "rgba(239, 68, 68, 0.10)" : "rgba(239, 68, 68, 0.08)") + @";
                    --danger-border: " + (dark ? "rgba(239, 68, 68, 0.32)" : "rgba(239, 68, 68, 0.30)") + @";
                    --danger-text: " + (dark ? "#fca5a5" : "#b91c1c") + @";
                    --radius: 14px;
                }
                * { box-sizing: border-box; margin: 0; padding: 0; }
                button, input, select, textarea, pre { font-family: inherit; }
                html {
                    height: 100%;
                    background: var(--bg);
                }
                body {
                    min-height: 100%;
                    background: var(--bg);
                    color: var(--text);
                    font-family: " + CssUiFontFamily() + @";
                    -webkit-font-smoothing: antialiased;
                    user-select: none;
                    display: flex;
                    flex-direction: column;
                    padding: 24px;
                    background-image:
                        radial-gradient(640px 320px at 50% 0%, " + (dark ? "rgba(59, 130, 246, 0.12)" : "rgba(59, 130, 246, 0.08)") + @", transparent 70%),
                        radial-gradient(480px 280px at 85% 100%, " + (dark ? "rgba(99, 102, 241, 0.07)" : "rgba(99, 102, 241, 0.05)") + @", transparent 70%);
                }
                @media (max-height: 700px) { body { padding: 14px; } html .card { padding: 22px; } }
            ";
            if (!dark)
            {
                css += @"
                html .card { box-shadow: 0 20px 50px rgba(15, 23, 42, 0.08), 0 1px 3px rgba(15, 23, 42, 0.05); }
                html .input, html .port-input, html .distro-select { background: #f9fafb; }
                html .distro-select option { background: #ffffff; color: #111827; }
                html .bar-track, html .subbar { background: rgba(15, 23, 42, 0.08); }
                html .slider { background: rgba(15, 23, 42, 0.22); }
                html .option, html .pill, html .agent-checks label { background: rgba(15, 23, 42, 0.03); }
                html .btn-ghost:hover:not(:disabled) { background: rgba(15, 23, 42, 0.05); }
                html .badge, html .step-meta { color: #1d4ed8; }
                html .agent-checks label:has(input:checked) { color: #1e40af; }
                ";
            }
            return css;
        }

        static string LogoSvg(bool dark = false)
        {
            string border = dark ? "#60a5fa" : "#2563eb";
            string prompt = dark ? "#f3f4f6" : "#1e293b";
            return "<svg width=\"26\" height=\"26\" viewBox=\"0 0 24 24\" fill=\"none\" aria-hidden=\"true\">"
                + "<rect x=\"2.5\" y=\"3.5\" width=\"19\" height=\"17\" rx=\"4.5\" stroke=\"" + border + "\" stroke-width=\"1.7\"/>"
                + "<path d=\"M7.5 9.5L10.5 12L7.5 14.5\" stroke=\"" + prompt + "\" stroke-width=\"1.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>"
                + "<path d=\"M12.5 14.5H16.5\" stroke=\"" + border + "\" stroke-width=\"1.8\" stroke-linecap=\"round\"/>"
                + "</svg>";
        }

        string BuildProgressHtml()
        {
            string heading = directLaunch
                ? T("正在启动 CloudCLI", "正在啟動 CloudCLI", "Starting CloudCLI")
                : T("正在部署并启动 CloudCLI", "正在部署並啟動 CloudCLI", "Deploying and starting CloudCLI");
            string subheading = directLaunch
                ? T("正在连接服务，请稍候", "正在連線至服務，請稍候", "Connecting to the service, please wait")
                : setupMode == "auto"
                ? T("自动检查并准备所需运行环境，请稍候", "自動檢查並準備所需執行環境，請稍候", "Automatically checking and preparing your environment")
                : T("正在连接并检查 WSL 服务状态", "正在連線並檢查 WSL 服務狀態", "Connecting and verifying your WSL service");
            string[] titles = new[]
            {
                T("检查并准备 WSL 环境", "檢查並準備 WSL 環境", "Check & prepare WSL"),
                T("检查并准备 Node.js 22+ 与 npm", "檢查並準備 Node.js 22+ 與 npm", "Check & prepare Node.js 22+ & npm"),
                T("检查并准备 CloudCLI", "檢查並準備 CloudCLI", "Check & prepare CloudCLI"),
                T("启动服务并连接界面", "啟動服務並連線介面", "Start service & connect")
            };

            var stepsHtml = new StringBuilder();
            for (int i = directLaunch ? 3 : 0; i < titles.Length; i++)
            {
                string state = string.IsNullOrEmpty(stepStates[i]) ? "pending" : stepStates[i];
                string detail = stepDetails[i] ?? "";
                stepsHtml.Append("<div class=\"step ").Append(state).Append("\" id=\"step-").Append(i).Append("\">")
                    .Append("<div class=\"step-icon\" aria-hidden=\"true\">")
                    .Append("<span class=\"icon-pending\"></span>")
                    .Append("<span class=\"icon-active\"></span>")
                    .Append("<svg class=\"icon-done\" width=\"14\" height=\"14\" viewBox=\"0 0 24 24\" fill=\"none\"><path d=\"M5 12.5L10 17.5L19 7\" stroke=\"currentColor\" stroke-width=\"2.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/></svg>")
                    .Append("<svg class=\"icon-error\" width=\"14\" height=\"14\" viewBox=\"0 0 24 24\" fill=\"none\"><path d=\"M7 7L17 17M17 7L7 17\" stroke=\"currentColor\" stroke-width=\"2.4\" stroke-linecap=\"round\"/></svg>")
                    .Append("</div>")
                    .Append("<div class=\"step-body\">")
                    .Append("<div class=\"step-title-row\">")
                    .Append("<div class=\"step-title\">").Append(Html(titles[i])).Append("</div>")
                    .Append("<div class=\"step-meta\" id=\"step-meta-").Append(i).Append("\"></div>")
                    .Append("</div>")
                    .Append("<div class=\"step-detail\" id=\"step-detail-").Append(i).Append("\">").Append(Html(detail)).Append("</div>")
                    .Append("<div class=\"subbar\" id=\"subbar-").Append(i).Append("\"><div class=\"subbar-fill\" id=\"subbar-fill-").Append(i).Append("\"></div></div>")
                    .Append("</div></div>");
            }

            bool dark = IsDarkColor(startupBg);
            return "<!DOCTYPE html><html lang=\"" + LangName() + "\"><head><meta charset=\"utf-8\">"
                + "<style>" + SharedCss(dark, dark ? CssRgb(startupBg) : null) + @"
                .card {
                    margin: auto;
                    width: 100%;
                    max-width: 520px;
                    background: var(--surface);
                    border: 1px solid var(--border);
                    border-radius: 20px;
                    padding: 30px;
                    box-shadow: 0 24px 64px rgba(0, 0, 0, 0.55), 0 1px 0 rgba(255, 255, 255, 0.04) inset;
                }
                .header {
                    display: flex;
                    align-items: center;
                    gap: 14px;
                    margin-bottom: 18px;
                }
                .logo {
                    width: 44px;
                    height: 44px;
                    border-radius: 12px;
                    background: linear-gradient(145deg, rgba(59, 130, 246, 0.2), rgba(99, 102, 241, 0.08));
                    border: 1px solid rgba(96, 165, 250, 0.28);
                    display: flex;
                    align-items: center;
                    justify-content: center;
                    flex-shrink: 0;
                }
                .title { font-size: 19px; font-weight: 600; color: var(--text); letter-spacing: -0.01em; }
                .subtitle { font-size: 13px; color: var(--text-secondary); margin-top: 3px; }
                .bar-track {
                    height: 4px;
                    border-radius: 999px;
                    background: rgba(255, 255, 255, 0.07);
                    overflow: hidden;
                    margin-bottom: 20px;
                }
                .bar-fill {
                    height: 100%;
                    width: 10%;
                    border-radius: 999px;
                    background: linear-gradient(90deg, #3b82f6, #60a5fa);
                    transition: width 0.28s ease;
                }
                .steps {
                    display: flex;
                    flex-direction: column;
                    gap: 8px;
                }
                .step {
                    display: flex;
                    align-items: flex-start;
                    gap: 12px;
                    padding: 11px 14px;
                    border-radius: 12px;
                    border: 1px solid transparent;
                    transition: background 0.18s ease, border-color 0.18s ease, opacity 0.18s ease;
                }
                .step.pending { opacity: 0.52; }
                .step.active {
                    background: var(--surface-active);
                    border-color: rgba(59, 130, 246, 0.36);
                    opacity: 1;
                }
                .step.done { opacity: 0.92; }
                .step.error {
                    background: var(--danger-bg);
                    border-color: var(--danger-border);
                    opacity: 1;
                }
                .step-icon {
                    width: 22px;
                    height: 22px;
                    margin-top: 1px;
                    display: flex;
                    align-items: center;
                    justify-content: center;
                    flex-shrink: 0;
                }
                .icon-pending, .icon-active, .icon-done, .icon-error { display: none; }
                .step.pending .icon-pending {
                    display: block;
                    width: 10px;
                    height: 10px;
                    border-radius: 50%;
                    border: 2px solid var(--text-muted);
                }
                .step.active .icon-active {
                    display: block;
                    width: 18px;
                    height: 18px;
                    border: 2.2px solid rgba(96, 165, 250, 0.25);
                    border-top-color: #60a5fa;
                    border-radius: 50%;
                    animation: spin 0.8s linear infinite;
                }
                .step.done .icon-done {
                    display: block;
                    color: #34d399;
                }
                .step.error .icon-error {
                    display: block;
                    color: #f87171;
                }
                @keyframes spin { to { transform: rotate(360deg); } }
                .step-body { flex: 1; min-width: 0; }
                .step-title-row {
                    display: flex;
                    align-items: center;
                    justify-content: space-between;
                    gap: 10px;
                }
                .step-title { font-size: 13.8px; font-weight: 500; color: var(--text); }
                .step-meta {
                    font-size: 11.5px;
                    font-family: ui-monospace, 'Cascadia Mono', Consolas, monospace;
                    font-variant-numeric: tabular-nums;
                    color: #93c5fd;
                    flex-shrink: 0;
                }
                .step-meta:empty { display: none; }
                .step-detail {
                    font-size: 12.2px;
                    color: var(--text-secondary);
                    margin-top: 3px;
                    line-height: 1.45;
                    user-select: text;
                    word-break: break-word;
                }
                .step-detail:empty { display: none; }
                .step.error .step-detail { color: var(--danger-text); }
                .subbar {
                    display: none;
                    height: 4px;
                    border-radius: 999px;
                    background: rgba(255, 255, 255, 0.08);
                    overflow: hidden;
                    margin-top: 8px;
                }
                .subbar.show { display: block; }
                .subbar-fill {
                    height: 100%;
                    width: 0%;
                    border-radius: 999px;
                    background: linear-gradient(90deg, #3b82f6, #60a5fa);
                    transition: width 0.25s ease;
                }
                .subbar-fill.indeterminate {
                    width: 38%;
                    background: linear-gradient(90deg, transparent, #3b82f6, #60a5fa, transparent);
                    animation: subslide 1.35s ease-in-out infinite;
                }
                @keyframes subslide {
                    0% { transform: translateX(-110%); }
                    100% { transform: translateX(280%); }
                }
                </style></head><body>
                <main class=""card"">
                    <div class=""header"">
                        <div class=""logo"">" + LogoSvg(dark) + @"</div>
                        <div>
                            <h1 class=""title"">" + Html(heading) + @"</h1>
                            <div class=""subtitle"">" + Html(subheading) + @"</div>
                        </div>
                    </div>
                    <div class=""bar-track""><div class=""bar-fill"" id=""barFill""></div></div>
                    <div class=""steps"">" + stepsHtml.ToString() + @"</div>
                </main>
                <script>
                    var stepPct = [-1, -1, -1, -1];
                    var stepStartTs = {};

                    function formatElapsed(ms) {
                        var sec = Math.max(0, Math.floor(ms / 1000));
                        var m = Math.floor(sec / 60);
                        var s = sec % 60;
                        return (m < 10 ? '0' : '') + m + ':' + (s < 10 ? '0' : '') + s;
                    }

                    function renderMeta(idx) {
                        var el = document.getElementById('step-' + idx);
                        var meta = document.getElementById('step-meta-' + idx);
                        if (!el || !meta) return;
                        if (!el.classList.contains('active')) {
                            meta.textContent = '';
                            return;
                        }
                        var p = stepPct[idx];
                        var parts = [];
                        if (p >= 0 && p <= 100) parts.push(p + '%');
                        if (stepStartTs[idx]) parts.push(formatElapsed(Date.now() - stepStartTs[idx]));
                        meta.textContent = parts.join(' · ');
                    }

                    function refreshBar() {
                        var steps = document.querySelectorAll('.step');
                        var score = 0;
                        for (var i = 0; i < steps.length; i++) {
                            if (steps[i].classList.contains('done')) score += 1;
                            else if (steps[i].classList.contains('active')) {
                                var p = stepPct[Number(steps[i].id.substring(5))];
                                score += (p >= 0 && p <= 100) ? (0.15 + 0.8 * (p / 100)) : 0.45;
                            }
                        }
                        var pct = Math.max(8, Math.min(100, Math.round((score / steps.length) * 100)));
                        var fill = document.getElementById('barFill');
                        if (fill) fill.style.width = pct + '%';
                    }

                    window.__setStep = function(idx, state, detail) {
                        var el = document.getElementById('step-' + idx);
                        var d = document.getElementById('step-detail-' + idx);
                        if (!el) return;
                        var nextState = state || 'pending';
                        el.className = 'step ' + nextState;
                        if (d) d.textContent = detail || '';
                        if (nextState !== 'active') {
                            stepPct[idx] = -1;
                            delete stepStartTs[idx];
                            var bar = document.getElementById('subbar-' + idx);
                            if (bar) bar.classList.remove('show');
                        } else if (!stepStartTs[idx]) {
                            stepStartTs[idx] = Date.now();
                        }
                        renderMeta(idx);
                        refreshBar();
                    };

                    window.__setStepProgress = function(idx, pct) {
                        var bar = document.getElementById('subbar-' + idx);
                        var fill = document.getElementById('subbar-fill-' + idx);
                        if (!bar || !fill) return;
                        stepPct[idx] = pct;
                        if (pct === -1) {
                            bar.classList.remove('show');
                            fill.classList.remove('indeterminate');
                            fill.style.width = '0%';
                        } else if (pct === -2) {
                            if (!stepStartTs[idx]) stepStartTs[idx] = Date.now();
                            bar.classList.add('show');
                            fill.classList.add('indeterminate');
                            fill.style.width = '';
                        } else {
                            var clamped = Math.max(0, Math.min(100, pct));
                            if (!stepStartTs[idx]) stepStartTs[idx] = Date.now();
                            bar.classList.add('show');
                            fill.classList.remove('indeterminate');
                            fill.style.width = clamped + '%';
                        }
                        renderMeta(idx);
                        refreshBar();
                    };

                    window.__setStatus = function(t) {
                        var active = document.querySelector('.step.active .step-detail');
                        if (active) active.textContent = t || '';
                    };

                    setInterval(function() {
                        for (var i = 0; i < 4; i++) renderMeta(i);
                    }, 1000);
                    refreshBar();
                </script></body></html>";
        }

        string BuildSetupHtml(string error, System.Collections.Generic.IList<string> distros = null)
        {
            bool isAuto = setupMode == null || setupMode == "auto";
            bool startWhenOffline = setupMode != "connect";
            string title = T("设置 CloudCLI", "設定 CloudCLI", "Set up CloudCLI");
            string subtitle = T(
                "选择启动方式，连接 WSL 中的 CloudCLI 服务",
                "選擇啟動方式，連線至 WSL 中的 CloudCLI 服務",
                "Choose how to connect to CloudCLI in WSL");
            string autoTitle = T("帮我配置并启动", "自動設定並啟動", "Set it up for me");
            string recommended = T("推荐", "推薦", "Recommended");
            string autoDesc = T(
                "全自动检查并准备运行环境：缺少 WSL 时引导安装，缺少 Node.js 22+ 或 CloudCLI 时自动安装到启动器独立目录。",
                "全自動檢查並準備執行環境：缺少 WSL 時引導安裝，缺少 Node.js 22+ 或 CloudCLI 時自動安裝到啟動器獨立目錄。",
                "Automatically checks and prepares WSL (guiding installation if missing), an isolated Node.js 22+ runtime if needed, and CloudCLI in the launcher's folder.");
            string customTitle = T("自定义或使用已有部署", "自訂設定或使用現有部署", "Customize or use an existing setup");
            string customDesc = T(
                "指定自定义本机端口，或直接连接你自己管理的 CloudCLI 服务。",
                "指定自訂本機連接埠，或直接連線至你自行管理的 CloudCLI 服務。",
                "Use a custom local port or connect directly to a service you manage yourself.");
            string portLabel = T("本机端口", "本機連接埠", "Local port");
            string portHint = T("范围 1 – 65535", "範圍 1 – 65535", "Range 1 – 65535");
            string portErrText = T("请输入 1 到 65535 之间的有效端口号", "請輸入 1 到 65535 之間的有效連接埠號碼", "Enter a valid port number between 1 and 65535");
            string distroLabel = T("WSL 发行版", "WSL 發行版", "WSL distribution");
            string distroHint = T("检测到多个发行版，可指定运行环境", "偵測到多個發行版，可指定執行環境", "Multiple distributions found; choose one");
            string startLabel = T(
                "服务未运行时，自动启动 WSL 中已安装的 CloudCLI",
                "服務未執行時，自動啟動 WSL 裡已安裝的 CloudCLI",
                "Start the installed CloudCLI in WSL if the service is offline");
            string continueText = directLaunch
                ? T("重新配置", "重新設定", "Reconfigure")
                : T("继续", "繼續", "Continue");
            string startingText = T("正在启动…", "正在啟動…", "Starting…");
            string footerHint = T(
                "首次连接成功后会自动记住你的选择",
                "首次連線成功後會自動記住你的選擇",
                "Your choice will be saved after a successful connection");

            string distroRowHtml = "";
            if (distros != null && (distros.Count >= 2 || (!string.IsNullOrEmpty(setupDistro) && distros.Count >= 1)))
            {
                var opts = new StringBuilder();
                string defaultText = string.Format(T("默认（{0}）", "預設（{0}）", "Default ({0})"), distros[0]);
                opts.Append("<option value=\"\">").Append(Html(defaultText)).Append("</option>");
                foreach (string d in distros)
                {
                    bool sel = !string.IsNullOrEmpty(setupDistro) && string.Equals(d, setupDistro, StringComparison.OrdinalIgnoreCase);
                    opts.Append("<option value=\"").Append(Html(d)).Append("\"")
                        .Append(sel ? " selected" : "").Append(">")
                        .Append(Html(d)).Append("</option>");
                }
                distroRowHtml = @"
                                <div class=""field-row"" id=""distroRow"">
                                    <div>
                                        <div class=""field-label"">" + Html(distroLabel) + @"</div>
                                        <div class=""field-hint"">" + Html(distroHint) + @"</div>
                                    </div>
                                    <select class=""distro-select"" id=""distroSelect"">" + opts.ToString() + @"</select>
                                </div>";
            }

            string errorHtml = "";
            if (!string.IsNullOrEmpty(error))
            {
                errorHtml = @"<div class=""alert"" role=""alert"">
                    <svg class=""alert-icon"" width=""18"" height=""18"" viewBox=""0 0 24 24"" fill=""none"">
                        <circle cx=""12"" cy=""12"" r=""9.5"" stroke=""#f87171"" stroke-width=""1.8""/>
                        <path d=""M12 7.5V12.5"" stroke=""#f87171"" stroke-width=""1.8"" stroke-linecap=""round""/>
                        <circle cx=""12"" cy=""16.2"" r=""1"" fill=""#f87171""/>
                    </svg>
                    <div class=""alert-text"">" + Html(error) + @"</div>
                </div>";
            }

            return "<!DOCTYPE html><html lang=\"" + LangName() + "\"><head><meta charset=\"utf-8\">"
                + "<style>" + SharedCss() + @"
                .card {
                    margin: auto;
                    width: 100%;
                    max-width: 540px;
                    background: var(--surface);
                    border: 1px solid var(--border);
                    border-radius: 20px;
                    padding: 32px;
                    box-shadow: 0 24px 64px rgba(0, 0, 0, 0.55), 0 1px 0 rgba(255, 255, 255, 0.04) inset;
                }
                .header {
                    display: flex;
                    align-items: center;
                    gap: 14px;
                    margin-bottom: 24px;
                }
                .logo {
                    width: 44px;
                    height: 44px;
                    border-radius: 12px;
                    background: linear-gradient(145deg, rgba(59, 130, 246, 0.2), rgba(99, 102, 241, 0.08));
                    border: 1px solid rgba(96, 165, 250, 0.28);
                    display: flex;
                    align-items: center;
                    justify-content: center;
                    flex-shrink: 0;
                }
                .title {
                    font-size: 20px;
                    font-weight: 600;
                    letter-spacing: -0.01em;
                    color: var(--text);
                }
                .subtitle {
                    font-size: 13px;
                    color: var(--text-secondary);
                    margin-top: 3px;
                }
                .alert {
                    display: flex;
                    align-items: flex-start;
                    gap: 10px;
                    background: var(--danger-bg);
                    border: 1px solid var(--danger-border);
                    border-radius: 12px;
                    padding: 12px 14px;
                    margin-bottom: 20px;
                }
                .alert-icon { flex-shrink: 0; margin-top: 1px; }
                .alert-text {
                    font-size: 13px;
                    line-height: 1.55;
                    color: var(--danger-text);
                    user-select: text;
                    word-break: break-word;
                }
                .options {
                    display: flex;
                    flex-direction: column;
                    gap: 12px;
                }
                .option {
                    border: 1px solid var(--border);
                    border-radius: var(--radius);
                    padding: 16px 18px;
                    background: rgba(255, 255, 255, 0.015);
                    cursor: pointer;
                    transition: border-color 0.16s ease, background 0.16s ease, box-shadow 0.16s ease;
                }
                .option:hover {
                    background: var(--surface-hover);
                    border-color: var(--border-strong);
                }
                .option.selected {
                    background: var(--surface-active);
                    border-color: rgba(59, 130, 246, 0.65);
                    box-shadow: 0 0 0 1px rgba(59, 130, 246, 0.25);
                }
                .opt-head {
                    display: flex;
                    align-items: center;
                    gap: 12px;
                }
                .radio {
                    width: 18px;
                    height: 18px;
                    border-radius: 50%;
                    border: 2px solid var(--text-muted);
                    display: flex;
                    align-items: center;
                    justify-content: center;
                    flex-shrink: 0;
                    transition: border-color 0.15s ease;
                }
                .option.selected .radio {
                    border-color: var(--accent);
                }
                .radio::after {
                    content: '';
                    width: 8px;
                    height: 8px;
                    border-radius: 50%;
                    background: var(--accent);
                    transform: scale(0);
                    transition: transform 0.15s ease;
                }
                .option.selected .radio::after {
                    transform: scale(1);
                }
                .opt-title-row {
                    display: flex;
                    align-items: center;
                    gap: 8px;
                    flex-wrap: wrap;
                    flex: 1;
                }
                .opt-title {
                    font-size: 14.5px;
                    font-weight: 600;
                    color: var(--text);
                }
                .badge {
                    font-size: 11px;
                    font-weight: 600;
                    padding: 2px 8px;
                    border-radius: 999px;
                    background: var(--accent-soft);
                    color: #93c5fd;
                    border: 1px solid rgba(96, 165, 250, 0.25);
                }
                .pill {
                    font-size: 11px;
                    font-family: ui-monospace, 'Cascadia Mono', Consolas, monospace;
                    padding: 2px 7px;
                    border-radius: 6px;
                    background: rgba(255, 255, 255, 0.05);
                    color: var(--text-secondary);
                    margin-left: auto;
                }
                .opt-desc {
                    font-size: 12.8px;
                    line-height: 1.55;
                    color: var(--text-secondary);
                    margin-top: 8px;
                    padding-left: 30px;
                }
                .custom-fields {
                    margin-top: 14px;
                    padding-top: 14px;
                    padding-left: 30px;
                    border-top: 1px solid var(--border);
                    display: none;
                    flex-direction: column;
                    gap: 14px;
                }
                .option.selected .custom-fields {
                    display: flex;
                }
                .agent-checks {
                    display: flex;
                    flex-wrap: wrap;
                    gap: 8px 10px;
                }
                .agent-checks label {
                    display: inline-flex;
                    align-items: center;
                    justify-content: center;
                    gap: 8px;
                    height: 36px;
                    padding: 0 14px 0 10px;
                    border-radius: 9px;
                    border: 1px solid var(--border);
                    background: rgba(255, 255, 255, 0.03);
                    font-size: 13px;
                    font-weight: 500;
                    line-height: 1;
                    white-space: nowrap;
                    color: var(--text);
                    cursor: pointer;
                    transition: background 0.15s ease, border-color 0.15s ease, box-shadow 0.15s ease, transform 0.08s ease;
                }
                .agent-checks label span {
                    display: inline-block;
                    line-height: 1;
                    padding-bottom: 2px;
                }
                .agent-checks label:hover {
                    background: var(--surface-hover);
                    border-color: var(--border-strong);
                }
                .agent-checks label:active {
                    transform: scale(0.985);
                }
                .agent-checks label:has(input:checked) {
                    background: var(--accent-soft);
                    border-color: rgba(96, 165, 250, 0.5);
                    color: #fff;
                }
                .agent-checks label:has(input:focus-visible) {
                    border-color: var(--accent);
                    box-shadow: 0 0 0 3px rgba(59, 130, 246, 0.18);
                }
                .agent-checks input {
                    appearance: none;
                    -webkit-appearance: none;
                    width: 16px;
                    height: 16px;
                    flex-shrink: 0;
                    border-radius: 4px;
                    border: 2px solid var(--text-muted);
                    background-color: rgba(255, 255, 255, 0.02);
                    background-origin: border-box;
                    background-position: center;
                    background-repeat: no-repeat;
                    background-size: 12px 12px;
                    cursor: pointer;
                    transition: background-color 0.15s ease, border-color 0.15s ease;
                }
                .agent-checks label:hover input:not(:checked) {
                    border-color: var(--text-secondary);
                }
                .agent-checks input:focus {
                    outline: none;
                }
                .agent-checks input:checked {
                    background-color: var(--accent);
                    border-color: var(--accent);
                    background-image: url(""data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 12 12'%3E%3Cpath d='M2.5 6.3L4.9 8.6L9.5 3.4' fill='none' stroke='%23ffffff' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'/%3E%3C/svg%3E"");
                }
                .field-row {
                    display: flex;
                    align-items: center;
                    justify-content: space-between;
                    gap: 12px;
                }
                .field-label {
                    font-size: 13px;
                    color: var(--text);
                    font-weight: 500;
                }
                .field-hint {
                    font-size: 11.5px;
                    color: var(--text-muted);
                    margin-top: 2px;
                }
                .port-input {
                    width: 124px;
                    height: 36px;
                    padding: 0 12px;
                    border-radius: 9px;
                    border: 1px solid var(--border-strong);
                    background: #0d0e12;
                    color: var(--text);
                    font-size: 14px;
                    font-family: ui-monospace, 'Cascadia Mono', Consolas, monospace;
                    text-align: right;
                    outline: none;
                    transition: border-color 0.15s ease, box-shadow 0.15s ease;
                }
                .port-input:focus {
                    border-color: var(--accent);
                    box-shadow: 0 0 0 3px rgba(59, 130, 246, 0.18);
                }
                .port-input.invalid {
                    border-color: #ef4444;
                    box-shadow: 0 0 0 3px rgba(239, 68, 68, 0.18);
                }
                .port-err {
                    display: none;
                    font-size: 12px;
                    color: var(--danger-text);
                    margin-top: -8px;
                }
                .port-err.show { display: block; }
                .field-row.disabled { opacity: 0.45; }
                .distro-select {
                    min-width: 150px;
                    max-width: 210px;
                    height: 36px;
                    padding: 0 10px;
                    border-radius: 9px;
                    border: 1px solid var(--border-strong);
                    background: #0d0e12;
                    color: var(--text);
                    font-size: 13px;
                    outline: none;
                    transition: border-color 0.15s ease, box-shadow 0.15s ease;
                }
                .distro-select:focus {
                    border-color: var(--accent);
                    box-shadow: 0 0 0 3px rgba(59, 130, 246, 0.18);
                }
                .distro-select option {
                    background: #15161a;
                    color: #f3f4f6;
                }
                .toggle-row {
                    display: flex;
                    align-items: center;
                    justify-content: space-between;
                    gap: 14px;
                    cursor: pointer;
                }
                .toggle-text {
                    font-size: 13px;
                    line-height: 1.45;
                    color: var(--text-secondary);
                }
                .switch {
                    position: relative;
                    width: 40px;
                    height: 22px;
                    flex-shrink: 0;
                }
                .switch input {
                    opacity: 0;
                    width: 0;
                    height: 0;
                }
                .slider {
                    position: absolute;
                    inset: 0;
                    background: rgba(255, 255, 255, 0.14);
                    border-radius: 999px;
                    transition: background 0.18s ease;
                }
                .slider::before {
                    content: '';
                    position: absolute;
                    width: 16px;
                    height: 16px;
                    left: 3px;
                    top: 3px;
                    border-radius: 50%;
                    background: #fff;
                    transition: transform 0.18s ease;
                }
                .switch input:checked + .slider {
                    background: var(--accent);
                }
                .switch input:checked + .slider::before {
                    transform: translateX(18px);
                }
                .actions {
                    margin-top: 24px;
                    display: flex;
                    flex-direction: column;
                    gap: 10px;
                }
                .btn {
                    width: 100%;
                    height: 44px;
                    border: none;
                    border-radius: 12px;
                    background: var(--accent);
                    color: #fff;
                    font-size: 14.5px;
                    font-weight: 600;
                    cursor: pointer;
                    display: flex;
                    align-items: center;
                    justify-content: center;
                    gap: 8px;
                    transition: background 0.15s ease, transform 0.08s ease, opacity 0.15s ease;
                }
                .btn:hover:not(:disabled) { background: var(--accent-hover); }
                .btn:active:not(:disabled) { transform: scale(0.992); }
                .btn:disabled { opacity: 0.6; cursor: not-allowed; }
                .footer-hint {
                    text-align: center;
                    font-size: 12px;
                    color: var(--text-muted);
                }
                </style></head><body>
                <main class=""card"">
                    <div class=""header"">
                        <div class=""logo"">" + LogoSvg() + @"</div>
                        <div>
                            <h1 class=""title"">" + Html(title) + @"</h1>
                            <div class=""subtitle"">" + Html(subtitle) + @"</div>
                        </div>
                    </div>
                    " + errorHtml + @"
                    <div class=""options"" role=""radiogroup"">
                        <div class=""option" + (isAuto ? " selected" : "") + @""" id=""optAuto"" tabindex=""0"" role=""radio"" aria-checked=""" + (isAuto ? "true" : "false") + @""">
                            <div class=""opt-head"">
                                <div class=""radio""></div>
                                <div class=""opt-title-row"">
                                    <span class=""opt-title"">" + Html(autoTitle) + @"</span>
                                    <span class=""badge"">" + Html(recommended) + @"</span>
                                    <span class=""pill"">:3001</span>
                                </div>
                            </div>
                            <div class=""opt-desc"">" + Html(autoDesc) + @"</div>
                            <div class=""custom-fields""><div class=""field-hint"">" + Html(T("可选，每个额外约需 1–2 分钟", "選用，每項約需額外 1–2 分鐘", "Optional, allow an extra 1–2 minutes per tool")) + @"</div>
                                <div class=""agent-checks""><label><input type=""checkbox"" value=""claude""><span>Claude Code</span></label>
                                <label><input type=""checkbox"" value=""cursor""><span>Cursor CLI</span></label>
                                <label><input type=""checkbox"" value=""opencode""><span>OpenCode</span></label></div>
                            </div>
                        </div>
                        <div class=""option" + (!isAuto ? " selected" : "") + @""" id=""optCustom"" tabindex=""0"" role=""radio"" aria-checked=""" + (!isAuto ? "true" : "false") + @""">
                            <div class=""opt-head"">
                                <div class=""radio""></div>
                                <div class=""opt-title-row"">
                                    <span class=""opt-title"">" + Html(customTitle) + @"</span>
                                </div>
                            </div>
                            <div class=""opt-desc"">" + Html(customDesc) + @"</div>
                            <div class=""custom-fields"" id=""customFields"">
                                <div class=""field-row"">
                                    <div>
                                        <div class=""field-label"">" + Html(portLabel) + @"</div>
                                        <div class=""field-hint"">" + Html(portHint) + @"</div>
                                    </div>
                                    <input class=""port-input"" id=""portInput"" type=""number"" min=""1"" max=""65535"" value=""" + Port.ToString(CultureInfo.InvariantCulture) + @""" />
                                </div>
                                <div class=""port-err"" id=""portErr"">" + Html(portErrText) + @"</div>" + distroRowHtml + @"
                                <label class=""toggle-row"" id=""startRow"">
                                    <span class=""toggle-text"">" + Html(startLabel) + @"</span>
                                    <span class=""switch"">
                                        <input type=""checkbox"" id=""startCheck""" + (startWhenOffline ? " checked" : "") + @" />
                                        <span class=""slider""></span>
                                    </span>
                                </label>
                            </div>
                        </div>
                    </div>
                    <div class=""actions"">
                        <button class=""btn"" id=""submitBtn"" type=""button"">
                            <span id=""btnLabel"">" + Html(continueText) + @"</span>
                            <svg width=""16"" height=""16"" viewBox=""0 0 24 24"" fill=""none"">
                                <path d=""M5 12H19M13 6L19 12L13 18"" stroke=""currentColor"" stroke-width=""2"" stroke-linecap=""round"" stroke-linejoin=""round""/>
                            </svg>
                        </button>
                        <div class=""footer-hint"">" + Html(footerHint) + @"</div>
                    </div>
                </main>
                <script>
                    var mode = '" + (isAuto ? "auto" : "custom") + @"';
                    var submitting = false;
                    var optAuto = document.getElementById('optAuto');
                    var optCustom = document.getElementById('optCustom');
                    var portInput = document.getElementById('portInput');
                    var portErr = document.getElementById('portErr');
                    var startCheck = document.getElementById('startCheck');
                    var distroSelect = document.getElementById('distroSelect');
                    var distroRow = document.getElementById('distroRow');
                    var submitBtn = document.getElementById('submitBtn');
                    var btnLabel = document.getElementById('btnLabel');

                    function syncDistroState() {
                        if (!distroSelect || !distroRow) return;
                        var en = !!startCheck.checked;
                        distroSelect.disabled = !en;
                        distroRow.classList.toggle('disabled', !en);
                    }

                    function selectMode(next) {
                        mode = next;
                        var a = mode === 'auto';
                        optAuto.classList.toggle('selected', a);
                        optCustom.classList.toggle('selected', !a);
                        optAuto.setAttribute('aria-checked', String(a));
                        optCustom.setAttribute('aria-checked', String(!a));
                        if (a) {
                            portInput.classList.remove('invalid');
                            portErr.classList.remove('show');
                        }
                    }

                    function validatePort() {
                        var raw = (portInput.value || '').trim();
                        if (!/^\d+$/.test(raw)) return null;
                        var n = Number(raw);
                        if (!Number.isInteger(n) || n < 1 || n > 65535) return null;
                        return n;
                    }

                    optAuto.addEventListener('click', function() { selectMode('auto'); });
                    optCustom.addEventListener('click', function(e) {
                        selectMode('custom');
                        if (e.target === optCustom) portInput.focus();
                    });
                    optAuto.addEventListener('keydown', function(e) {
                        if (e.target !== optAuto) return;
                        if (e.key === ' ' || e.key === 'Enter') { e.preventDefault(); selectMode('auto'); }
                    });
                    optCustom.addEventListener('keydown', function(e) {
                        if (e.key === ' ' || e.key === 'Enter') { e.preventDefault(); selectMode('custom'); }
                    });
                    document.getElementById('customFields').addEventListener('click', function(e) {
                        e.stopPropagation();
                    });
                    portInput.addEventListener('input', function() {
                        var valid = validatePort() !== null;
                        portInput.classList.toggle('invalid', !valid);
                        portErr.classList.toggle('show', !valid);
                    });
                    startCheck.addEventListener('change', syncDistroState);
                    syncDistroState();

                    function submit() {
                        if (submitting) return;
                        var resolvedMode = mode === 'auto' ? 'auto' : (startCheck.checked ? 'existing' : 'connect');
                        var resolvedPort = 3001;
                        if (mode !== 'auto') {
                            var p = validatePort();
                            if (p === null) {
                                portInput.classList.add('invalid');
                                portErr.classList.add('show');
                                portInput.focus();
                                return;
                            }
                            resolvedPort = p;
                        }
                        var resolvedDistro = (resolvedMode === 'existing' && distroSelect) ? (distroSelect.value || '') : '';
                        submitting = true;
                        submitBtn.disabled = true;
                        btnLabel.textContent = '" + JsEscape(startingText) + @"';
                        var agents = resolvedMode === 'auto' ? Array.from(optAuto.querySelectorAll('input:checked'), el => el.value).join(',') : '';
                        window.chrome.webview.postMessage('submit|' + resolvedMode + '|' + resolvedPort + '|' + resolvedDistro + '|' + agents);
                    }

                    submitBtn.addEventListener('click', submit);
                    document.addEventListener('keydown', function(e) {
                        if (e.key === 'Enter' && document.activeElement !== optAuto && document.activeElement !== optCustom) {
                            e.preventDefault();
                            submit();
                        }
                    });
                </script></body></html>";
        }
    }
}
