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
        async Task StartFromWindowAsync(bool configure, string[] agents)
        {
            string initialText = T("正在启动 CloudCLI…", "正在啟動 CloudCLI…", "Starting CloudCLI…");
            directLaunch = !configure && agents.Length == 0 && setupMode != "connect"
                && TryLoadLaunchCache(out cachedDistro, out cachedNode, out cachedCli);
            ResetProgress();
            showingProgressPage = false;
            if (configure || agents.Length > 0) ShowProgress("");
            else SetStatus(initialText);
            await BootAsync(configure, agents);
            if (!connected && !exiting) await ShowSetupAsync(status.Text);
        }
        void StopOwnedServer()
        {
            if (ownedServer == null) return;

            // EOF on the control pipe tells the WSL supervisor to stop its own child.
            try { ownedServer.StandardInput.Close(); }
            catch (IOException e) { Log("could not close server control pipe: " + e.Message); }
            finally
            {
                ownedServer.Dispose();
                ownedServer = null;
            }
        }

        async Task CheckServiceAsync()
        {
            try
            {
                serviceMonitor.Stop();
                if (ownedServer != null)
                {
                    if (ownedServer.HasExited) ExitLauncher();
                }
                else
                {
                    PortState state = await Task.Run(delegate { return Probe(serverAddress); });
                    if (exiting) return;

                    failedChecks = state == PortState.CloudCli ? 0 : failedChecks + 1;
                    if (failedChecks >= 2) ExitLauncher();
                }
            }
            catch (Exception e) { Log("service check failed: " + e); }
            finally { if (!exiting) serviceMonitor.Start(); }
        }

        async Task BootAsync(bool configure, string[] agents)
        {
            int activeStep = directLaunch ? 3 : 0;
            try
            {
                PortState state = await Task.Run(delegate { return Probe(setupMode == "connect" ? 2500 : 350); });
                if (exiting) return;
                if (setupMode != "connect" && state == PortState.Unreachable)
                {
                    state = await Task.Run(delegate { return Probe(2500); });
                    if (exiting) return;
                }
                if (state != PortState.Available && state != PortState.CloudCli) throw PortCheckError(state);

                if (state == PortState.Available)
                {
                    if (setupMode == "connect") throw new InvalidOperationException(T(
                        "请先启动已有的 CloudCLI 服务，然后重试。", "請先啟動現有的 CloudCLI 服務，再試一次。",
                        "Start your CloudCLI service, then try again."));
                    if (!showingProgressPage) ShowProgress("");
                    await StartServerAsync(agents, delegate (int step) { activeStep = step; });
                }
                else
                {
                    Log("using existing CloudCLI server");
                    string skipped = T("已跳过（复用现有服务）", "已略過（共用現有服務）", "Skipped (using running service)");
                    UpdateStep(0, "done", skipped);
                    UpdateStep(1, "done", skipped);
                    UpdateStep(2, "done", skipped);
                }
                if (agents.Length > 0 && ownedServer == null && !exiting)
                    tray.ShowBalloonTip(5000, "CloudCLI", T("已连接运行中的服务。请从托盘安装所选 AI 工具。", "已連線至執行中的服務。請從通知區域安裝所選 AI 工具。", "Connected to a running service. Install the selected AI tools from the tray."), ToolTipIcon.Info);
                if (configure && !exiting) SaveSetup();
            }
            catch (Exception e)
            {
                if (exiting) return;
                StopOwnedServer();
                Log("boot failed: " + e);
                UpdateStep(activeStep, "error", e.Message);
                SetStatus(T("启动失败：", "啟動失敗：", "Startup failed: ") + e.Message
                    + (directLaunch ? T(" 请点击“重新配置”修复启动环境。", " 請點擊「重新設定」修復啟動環境。", " Click Reconfigure to repair the launch environment.") : ""));
                return;
            }

            if (exiting) return;
            connected = true;
            serviceMonitor.Start();
            await ShowPage();
        }

        async Task StartServerAsync(string[] agents, Action<int> setActiveStep)
        {
            if (directLaunch)
            {
                Log("direct launch from cache: distro=" + cachedDistro + " node=" + cachedNode + " cli=" + cachedCli);
                setActiveStep(3);
                try
                {
                    await LaunchAndWaitServerAsync(cachedDistro, cachedNode, cachedCli, agents, setActiveStep);
                    return;
                }
                catch (Exception e)
                {
                    if (exiting) return;
                    StopOwnedServer();
                    Log("cached launch failed; rediscovering inside WSL: " + e.Message);
                }
                try { File.Delete(LaunchCacheFile); }
                catch (Exception e) { Log("could not clear launch cache: " + e.Message); }
                directLaunch = false;
                ResetProgress();
                ShowProgress("");
            }

            setActiveStep(0);
            UpdateStep(0, "active", T("正在检测已安装的 WSL 发行版…", "正在偵測已安裝的 WSL 發行版…", "Detecting WSL distribution…"));
            var distros = await Task.Run(delegate { return ListDistros(); });
            if (exiting) return;
            string distro = null;
            if (setupMode == "existing" && !string.IsNullOrEmpty(setupDistro))
            {
                foreach (string d in distros)
                {
                    if (string.Equals(d, setupDistro, StringComparison.OrdinalIgnoreCase))
                    {
                        distro = d;
                        break;
                    }
                }
                if (distro == null)
                {
                    throw new InvalidOperationException(string.Format(T(
                        "未找到你选择的 WSL 发行版“{0}”。请重新选择一个可用发行版，或确认该发行版已安装。",
                        "找不到你選擇的 WSL 發行版「{0}」。請重新選擇可用的發行版，或確認該發行版已安裝。",
                        "The selected WSL distribution \"{0}\" was not found. Choose an available distribution or check that it is installed."), setupDistro));
                }
            }
            else
            {
                distro = distros.Count > 0 ? distros[0] : null;
            }
            bool? knownNeedsUser = null;
            if (distro == null)
            {
                if (setupMode == "auto")
                {
                    distro = await InstallWslAsync();
                }
                else
                {
                    throw new InvalidOperationException(T(
                        "未找到可用的 WSL 发行版。请先安装并初始化一个发行版，然后重试，或选择“帮我配置并启动”。",
                        "找不到可用的 WSL 發行版。請先安裝發行版並完成初次設定，再試一次，或選擇「自動設定並啟動」。",
                        "No WSL distribution was found. Install a distribution and complete its first-run setup, or choose Set it up for me."));
                }
            }
            else if (setupMode == "auto")
            {
                bool ready = false;
                bool needsUser = false;
                await Task.Run(delegate { CheckWslReadyAndNeedsUser(distro, out ready, out needsUser); });
                if (exiting) return;
                if (!ready)
                {
                    throw new InvalidOperationException(string.Format(T(
                        "检测到 WSL 发行版 {0}，但尚无法执行 Linux 命令。请先在终端完成该发行版的首次初始化（创建用户名和密码），或重启电脑后再重试。",
                        "偵測到 WSL 發行版 {0}，但尚無法執行 Linux 命令。請先在終端機完成該發行版的初次設定（建立使用者名稱與密碼），或重新啟動電腦後再試。",
                        "Detected WSL distribution {0}, but it is not ready to run Linux commands yet. Complete its first-run user setup in a terminal (or reboot Windows) and try again."), distro));
                }
                knownNeedsUser = needsUser;
            }
            Log("distro: " + distro);
            string createdUser = null;
            if (setupMode == "auto")
            {
                createdUser = await EnsureWslUserAsync(distro, knownNeedsUser);
                if (exiting) return;
            }
            UpdateStep(0, "done", createdUser != null
                ? string.Format(T("已就绪（{0} · 用户 {1}）", "已就緒（{0} · 使用者 {1}）", "Ready ({0} · user {1})"), distro, createdUser)
                : string.Format(T("已就绪（{0}）", "已就緒（{0}）", "Ready ({0})"), distro));

            setActiveStep(1);
            UpdateStep(1, "active", T("正在检查 WSL 中的 Node.js 22+ 与 npm…", "正在檢查 WSL 中的 Node.js 22+ 與 npm…", "Checking Node.js 22+ and npm in WSL…"));
            var discovery = Stopwatch.StartNew();
            string cloudCliPath = null;
            string node = await Task.Run(delegate
            {
                string detectedCli;
                string foundNode = FindNode(distro, setupMode == "auto", out detectedCli, setupMode == "auto");
                cloudCliPath = detectedCli;
                return foundNode;
            });
            if (exiting) return;
            if (node == null)
            {
                node = await InstallManagedNodeAsync(distro);
                if (exiting) return;
            }
            Log("Selected Node.js after " + discovery.ElapsedMilliseconds + " ms: " + node);
            if (!string.IsNullOrEmpty(cloudCliPath)) Log("Detected CloudCLI path: " + cloudCliPath);
            UpdateStep(1, "done", node == "node"
                ? T("已就绪（系统 PATH 中的 Node.js）", "已就緒（系統 PATH 中的 Node.js）", "Ready (Node.js on PATH)")
                : string.Format(T("已就绪（{0}）", "已就緒（{0}）", "Ready ({0})"), node));

            setActiveStep(2);
            UpdateStep(2, "active", T("正在检查 WSL 中的 CloudCLI…", "正在檢查 WSL 中的 CloudCLI…", "Checking CloudCLI in WSL…"));
            await LaunchAndWaitServerAsync(distro, node, cloudCliPath, agents, setActiveStep);
        }

        async Task LaunchAndWaitServerAsync(string distro, string node, string cloudCliPath, string[] agents, Action<int> setActiveStep)
        {
            string launcherArgs = DistroArgument(distro)
                + " --exec " + QuoteArgument(node) + " ./launcher-service.cjs " + (directLaunch ? "direct" : setupMode) + " " + Port
                + (!string.IsNullOrEmpty(cloudCliPath) ? " " + QuoteArgument(cloudCliPath) : (agents.Length > 0 ? " -" : ""))
                + (agents.Length > 0 ? " " + string.Join(" ", agents) : "");
            var processInfo = new ProcessStartInfo("wsl.exe", launcherArgs)
            {
                WorkingDirectory = AppDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            ownedServer = Process.Start(processInfo);
            int phaseLimitSeconds = 120;
            long phaseStartTicks = Stopwatch.GetTimestamp();
            int serverStarting = 0;
            Task progressReader = ReadServerProgressAsync(ownedServer, setActiveStep, delegate (int seconds)
            {
                Volatile.Write(ref phaseLimitSeconds, seconds);
                Interlocked.Exchange(ref phaseStartTicks, Stopwatch.GetTimestamp());
            }, delegate { Volatile.Write(ref serverStarting, 1); }, delegate(string cli) { cloudCliPath = cli; });

            var startup = Stopwatch.StartNew();
            PortState state = PortState.Available;
            while (startup.Elapsed < TimeSpan.FromSeconds(720 + agents.Length * 620))
            {
                double phaseElapsedSec = (Stopwatch.GetTimestamp() - Interlocked.Read(ref phaseStartTicks)) / (double)Stopwatch.Frequency;
                if (phaseElapsedSec >= Volatile.Read(ref phaseLimitSeconds)) break;

                if (Volatile.Read(ref serverStarting) != 0 || progressReader.IsCompleted)
                {
                    state = await Task.Run(delegate { return Probe(250); });
                    if (exiting) return;
                }

                if (ownedServer.HasExited)
                {
                    try { await progressReader; } catch { }
                    if (state != PortState.CloudCli)
                    {
                        state = await Task.Run(delegate { return Probe(250); });
                        if (exiting) return;
                    }
                    int exitCode = ownedServer.ExitCode;
                    StopOwnedServer();
                    if (state == PortState.CloudCli)
                    {
                        UpdateStep(2, "done", T("CloudCLI 已就绪", "CloudCLI 已就緒", "CloudCLI ready"));
                        return;
                    }
                    if (exitCode == -1)
                    {
                        Log("wsl.exe could not start the distribution: " + distro);
                        throw new InvalidOperationException(T("WSL 未能启动发行版：", "WSL 無法啟動發行版：",
                            "WSL could not start the distribution: ") + distro);
                    }
                    if (setupMode == "auto" && exitCode == 79)
                        throw new InvalidOperationException(T("CloudCLI 安装失败。请查看启动器目录下的 logs/server.log。",
                            "無法安裝 CloudCLI。請查看啟動器目錄下的 logs/server.log。", "CloudCLI installation failed. Check logs/server.log in the launcher folder."));
                    if (exitCode == 77)
                        throw new InvalidOperationException(T("未找到 CloudCLI 本体。请先自行安装，或选择“帮我配置并启动”。",
                            "找不到 CloudCLI。請先自行安裝，或選擇「自動設定並啟動」。",
                            "CloudCLI is missing. Install it yourself or choose Set it up for me."));
                    if (exitCode == 80)
                        throw new InvalidOperationException(T("已找到兼容的 Node.js，但此安装缺少 npm。请修复该 Node.js 安装后重试。",
                            "已找到相容的 Node.js，但缺少 npm。請修復這個 Node.js 安裝後再試一次。",
                            "A compatible Node.js was found, but npm is missing. Repair this Node.js installation and try again."));
                    Log("CloudCLI exited during startup: " + exitCode);
                    throw new InvalidOperationException(T(
                        "CloudCLI 在启动过程中退出了。请查看启动器目录下的 logs/server.log。",
                        "CloudCLI 在啟動時結束。請查看啟動器目錄下的 logs/server.log。",
                        "CloudCLI exited during startup. Check logs/server.log in the launcher folder."));
                }
                if (state == PortState.CloudCli)
                {
                    if (!string.IsNullOrEmpty(cloudCliPath)) SaveLaunchCache(distro, node, cloudCliPath);
                    Log("server ready after " + startup.ElapsedMilliseconds + " ms");
                    UpdateStep(2, "done", T("CloudCLI 已就绪", "CloudCLI 已就緒", "CloudCLI ready"));
                    return;
                }
                await Task.Delay(Volatile.Read(ref serverStarting) != 0 ? 150 : 100);
                if (exiting) return;
            }
            Log("server NOT ready after " + (int)startup.Elapsed.TotalSeconds + "s");
            throw new Exception(T("等待服务启动超时。请查看日志 logs\\launcher.log 与 logs\\server.log", "等候服務啟動逾時。請查看記錄檔 logs\\launcher.log 與 logs\\server.log", "Timed out waiting for CloudCLI to start. Check logs\\launcher.log and logs\\server.log"));
        }

        async Task ReadServerProgressAsync(Process server, Action<int> setActiveStep, Action<int> beginPhase, Action onServerStarting, Action<string> onCliPath)
        {
            if (server == null) return;
            try
            {
                string line;
                while ((line = await server.StandardOutput.ReadLineAsync()) != null)
                {
                    if (exiting) break;
                    line = line.Trim();
                    if (line.StartsWith("PROGRESS:cli_path:"))
                    {
                        string cli = line.Substring("PROGRESS:cli_path:".Length);
                        if (IsSafeUnixPath(cli)) onCliPath(cli);
                    }
                    else if (line == "PROGRESS:checking_cli")
                    {
                        setActiveStep(2);
                        UpdateStep(2, "active", T("正在检查已安装的 CloudCLI…", "正在檢查已安裝的 CloudCLI…", "Checking installed CloudCLI…"));
                    }
                    else if (line == "PROGRESS:installing_cli")
                    {
                        beginPhase(600);
                        setActiveStep(2);
                        UpdateStep(2, "active", T("正在通过 npm 安装 CloudCLI 到 WSL 独立目录（首次可能需要 3–5 分钟）…", "正在透過 npm 安裝 CloudCLI 到 WSL 獨立目錄（首次可能需要 3–5 分鐘）…", "Installing CloudCLI via npm into WSL isolated folder (may take 3–5 minutes)…"));
                        UpdateStepProgress(2, -2);
                    }
                    else if (line.StartsWith("PROGRESS:agent:"))
                    {
                        var fields = line.Split(':');
                        if (fields.Length != 5 || AgentName(fields[2]) == null) continue;
                        beginPhase(620); // npm gets 600 seconds, then the supervisor records the result.
                        UpdateStep(2, "active", string.Format(T("正在安装 {0}（{1}/{2}）…", "正在安裝 {0}（{1}/{2}）…", "Installing {0} ({1}/{2})…"), AgentName(fields[2]), fields[3], fields[4]));
                        UpdateStepProgress(2, -2);
                    }
                    else if (line.StartsWith("PROGRESS:agent_failed:"))
                        Log(line + " (see logs/ai-cli-install.log)");
                    else if (line == "PROGRESS:verifying_cli")
                    {
                        beginPhase(120);
                        setActiveStep(2);
                        UpdateStep(2, "active", T("正在校验 CloudCLI 可执行文件…", "正在驗證 CloudCLI 執行檔…", "Verifying CloudCLI executable…"));
                    }
                    else if (line == "PROGRESS:starting_server")
                    {
                        beginPhase(120);
                        if (onServerStarting != null) onServerStarting();
                        UpdateStep(2, "done", T("CloudCLI 已就绪", "CloudCLI 已就緒", "CloudCLI ready"));
                        setActiveStep(3);
                        UpdateStep(3, "active", T("正在启动 CloudCLI 服务…", "正在啟動 CloudCLI 服務…", "Starting CloudCLI server…"));
                    }
                }
            }
            catch { }
        }

        string LoopbackUrl(IPAddress address)
        {
            string host = address.AddressFamily == AddressFamily.InterNetworkV6 ? "[::1]" : "127.0.0.1";
            return "http://" + host + (Port == 80 ? "" : ":" + Port.ToString(CultureInfo.InvariantCulture)) + "/";
        }

        PortState Probe(int connectTimeoutMs = 2500)
        {
            int timeout = connectTimeoutMs > 0 ? connectTimeoutMs : 2500;
            if (!Socket.OSSupportsIPv6)
            {
                serverAddress = IPAddress.Loopback;
                return Probe(IPAddress.Loopback, timeout);
            }

            int ipv6Timeout = Math.Min(timeout, 1000);
            var ipv4Task = Task.Run(delegate { return Probe(IPAddress.Loopback, timeout); });
            var ipv6Task = Task.Run(delegate { return Probe(IPAddress.IPv6Loopback, ipv6Timeout); });
            ipv4Task.ContinueWith(t => { var observed = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            ipv6Task.ContinueWith(t => { var observed = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);

            int first = Task.WaitAny(ipv4Task, ipv6Task);
            if (first == 0 && ipv4Task.Result == PortState.CloudCli)
            {
                serverAddress = IPAddress.Loopback;
                return PortState.CloudCli;
            }
            if (first == 1 && ipv6Task.Result == PortState.CloudCli)
            {
                serverAddress = IPAddress.IPv6Loopback;
                return PortState.CloudCli;
            }

            Task.WaitAll(ipv4Task, ipv6Task);
            var ipv4 = ipv4Task.Result;
            var ipv6 = ipv6Task.Result;
            if (ipv4 == PortState.CloudCli)
            {
                serverAddress = IPAddress.Loopback;
                return PortState.CloudCli;
            }
            if (ipv6 == PortState.CloudCli)
            {
                serverAddress = IPAddress.IPv6Loopback;
                return PortState.CloudCli;
            }

            serverAddress = IPAddress.Loopback;
            // Managed servers bind IPv4. An unresponsive IPv6 loopback must not block startup.
            return ipv6 == PortState.Occupied ? ipv6 : ipv4;
        }

        PortState Probe(IPAddress address, int connectTimeoutMs = 2000)
        {
            using (var client = new TcpClient(address.AddressFamily))
            {
                try
                {
                    var connection = client.ConnectAsync(address, Port);
                    connection.ContinueWith(t => { var observed = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    if (!connection.Wait(connectTimeoutMs))
                        return PortState.Unreachable;
                }
                catch (AggregateException e)
                {
                    var socketError = e.GetBaseException() as SocketException;
                    return socketError != null && socketError.SocketErrorCode == SocketError.ConnectionRefused
                        ? PortState.Available : PortState.Unreachable;
                }
            }

            try
            {
                var request = (HttpWebRequest)WebRequest.Create(LoopbackUrl(address));
                request.Timeout = 2000;
                request.ReadWriteTimeout = 2000;
                request.AllowAutoRedirect = false;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    if (response.StatusCode != HttpStatusCode.OK) return PortState.Occupied;

                    // Older CloudCLI releases can still use the original page title.
                    var prefix = new char[8192];
                    int length = reader.ReadBlock(prefix, 0, prefix.Length);
                    const string cloudCliTitle = @"<title>\s*(CloudCLI(?: UI)?|Claude Code UI)\s*</title>";
                    if (Regex.IsMatch(new string(prefix, 0, length), cloudCliTitle, RegexOptions.IgnoreCase))
                        return PortState.CloudCli;
                }
            }
            catch (WebException) { }
            catch (IOException) { }

            return PortState.Occupied;
        }

        Exception PortCheckError(PortState state)
        {
            if (state == PortState.Unreachable)
                return new InvalidOperationException(string.Format(T(
                    "无法检查本机端口 {0}。请稍后重试。",
                    "無法檢查本機連接埠 {0}。請稍後再試。",
                    "Could not check local port {0}. Try again."), Port));

            return new InvalidOperationException(string.Format(T(
                "端口 {0} 已被占用，无法确认该服务是 CloudCLI。",
                "連接埠 {0} 使用中，無法確認目前使用它的服務是否為 CloudCLI。",
                "Port {0} is in use. The launcher could not verify that CloudCLI is running on it."), Port));
        }
    }
}
