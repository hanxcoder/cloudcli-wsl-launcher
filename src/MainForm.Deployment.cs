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
        static bool ProbeWslReady(string distro)
        {
            return CaptureWsl(DistroArgument(distro) + " --exec /bin/sh -c \"echo ok\"") == "ok";
        }

        static void CheckWslReadyAndNeedsUser(string distro, out bool ready, out bool needsUser)
        {
            string res = CaptureWsl(DistroArgument(distro)
                + " --exec /bin/sh -c \"id -un; awk -F: '$3>=1000 && $3<65534 {print $1}' /etc/passwd | head -n 1\"");
            string[] lines = res.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            ready = lines.Length > 0;
            needsUser = lines.Length == 1 && lines[0].Trim() == "root";
        }

        static bool NeedsLinuxUserSetup(string distro)
        {
            bool ready, needsUser;
            CheckWslReadyAndNeedsUser(distro, out ready, out needsUser);
            return ready && needsUser;
        }

        async Task<string> EnsureWslUserAsync(string distro, bool? knownNeedsUser = null)
        {
            bool needsUser = knownNeedsUser.HasValue
                ? knownNeedsUser.Value
                : await Task.Run(delegate { return NeedsLinuxUserSetup(distro); });
            if (!needsUser || exiting) return null;

            if (!await EnsureWebViewAsync() || exiting) return null;

            string lastError = null;
            while (!exiting)
            {
                wslUserTcs = new TaskCompletionSource<WslUserChoice>();
                ShowWslUserSetup(distro, lastError);
                WslUserChoice choice;
                try { choice = await wslUserTcs.Task; }
                catch (OperationCanceledException) { return null; }
                finally { wslUserTcs = null; }

                if (exiting || choice == null || choice.Skip)
                {
                    ShowProgress(T("跳过创建普通用户，继续部署…", "略過建立一般使用者，繼續部署…", "Skipping Linux user setup, continuing…"));
                    return null;
                }

                string msg = string.Format(T("正在为 {0} 创建 Linux 用户 {1}…", "正在為 {0} 建立 Linux 使用者 {1}…", "Creating Linux user {1} in {0}…"), distro, choice.Username);
                UpdateStep(0, "active", msg);
                ShowProgress(msg);

                try
                {
                    await CreateWslUserAsync(distro, choice.Username, choice.Password);
                    return choice.Username;
                }
                catch (Exception ex)
                {
                    Log("create wsl user failed: " + ex.Message);
                    lastError = ex.Message;
                }
            }
            return null;
        }

        async Task CreateWslUserAsync(string distro, string username, string password)
        {
            if (!Regex.IsMatch(username, "^[a-z_][a-z0-9_-]{0,31}$") || username == "root")
                throw new InvalidOperationException(T("无效的 Linux 用户名。", "無效的 Linux 使用者名稱。", "Invalid Linux username."));

            string shScript = "set -eu; u=\"$1\"; IFS= read -r p; "
                + "if id -u \"$u\" >/dev/null 2>&1; then exit 23; fi; useradd -m -s /bin/bash \"$u\"; "
                + "if getent group sudo >/dev/null 2>&1; then usermod -aG sudo \"$u\"; fi; "
                + "printf '%s:%s\\n' \"$u\" \"$p\" | chpasswd; "
                + "if [ -f /etc/wsl.conf ]; then "
                + "awk -v u=\"$u\" 'BEGIN{in_u=0;done=0} /^\\[/{if(in_u && !done){print \"default=\" u; done=1} in_u=($0==\"[user]\")} "
                + "{if(in_u && $0 ~ /^default[[:space:]]*=/){if(!done){print \"default=\" u; done=1} next} print} "
                + "END{if(!done){if(!in_u) print \"[user]\"; print \"default=\" u}}' /etc/wsl.conf > /etc/wsl.conf.tmp "
                + "&& mv /etc/wsl.conf.tmp /etc/wsl.conf; "
                + "else printf '[user]\\ndefault=%s\\n' \"$u\" > /etc/wsl.conf; fi";

            var psi = new ProcessStartInfo("wsl.exe", DistroArgument(distro)
                + " -u root --exec /bin/sh -c \"" + shScript.Replace("\"", "\\\"") + "\" -- " + QuoteArgument(username))
            {
                WorkingDirectory = AppDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            string errDetail = "";
            int exitCode = await Task.Run(delegate
            {
                using (var p = Process.Start(psi))
                {
                    byte[] passBytes = new UTF8Encoding(false).GetBytes(password + "\n");
                    p.StandardInput.BaseStream.Write(passBytes, 0, passBytes.Length);
                    p.StandardInput.Close();
                    var outTask = ReadAllBytesAsync(p.StandardOutput.BaseStream);
                    var errTask = ReadAllBytesAsync(p.StandardError.BaseStream);
                    if (!p.WaitForExit(30000))
                    {
                        try { p.Kill(); } catch { }
                        return -2;
                    }
                    errDetail = DecodeProcessOutput(errTask.Result);
                    if (errDetail.Length == 0) errDetail = DecodeProcessOutput(outTask.Result);
                    return p.ExitCode;
                }
            });

            if (exitCode == 23)
                throw new InvalidOperationException(T(
                    "该 Linux 用户名已存在，请换一个名称。",
                    "該 Linux 使用者名稱已存在，請換一個名稱。",
                    "That Linux username already exists. Choose a different name."));

            if (exitCode != 0)
                throw new InvalidOperationException(T("创建 Linux 用户失败", "建立 Linux 使用者失敗", "Failed to create Linux user")
                    + (errDetail.Length > 0 ? ": " + errDetail : " (exit " + exitCode + ")"));

            await Task.Run(delegate { CaptureWsl("--terminate " + QuoteArgument(distro)); });
            string activeUser = await Task.Run(delegate { return CaptureWsl(DistroArgument(distro) + " --exec /usr/bin/id -un"); });
            if (activeUser != username)
                throw new InvalidOperationException(T(
                    "用户已创建但未能切换为默认用户，请手动检查 /etc/wsl.conf。",
                    "使用者已建立但無法切換為預設使用者，請手動檢查 /etc/wsl.conf。",
                    "User was created, but failed to become the default WSL user."));
            Log("created and activated WSL default user: " + username);
        }

        sealed class WslInstallResult
        {
            public int ExitCode;
            public string Output;
        }

        static string ReadLatestLogLine(string logPath, out string fullText)
        {
            fullText = "";
            if (!File.Exists(logPath)) return "";
            try
            {
                byte[] bytes;
                using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var ms = new MemoryStream())
                {
                    fs.CopyTo(ms);
                    bytes = ms.ToArray();
                }
                fullText = DecodeProcessOutput(bytes);
                if (string.IsNullOrEmpty(fullText)) return "";
                string[] lines = fullText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    string line = lines[i].Trim();
                    if (line.Length > 0)
                        return line.Length > 140 ? line.Substring(0, 140) + "…" : line;
                }
            }
            catch { }
            return "";
        }

        async Task<WslInstallResult> RunElevatedWslInstallAsync(string args)
        {
            string batchPath = Path.Combine(Path.GetTempPath(), "cloudcli-wsl-" + Guid.NewGuid().ToString("N") + ".cmd");
            string logPath = Path.ChangeExtension(batchPath, ".log");
            File.WriteAllText(batchPath, "@echo off\r\nwsl.exe " + args + " > \"%~dpn0.log\" 2>&1\r\nexit /b %ERRORLEVEL%\r\n", Encoding.Default);

            Process installer;
            try
            {
                installer = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c \"" + batchPath + "\"")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch (Win32Exception ex)
            {
                try { File.Delete(batchPath); } catch { }
                if (ex.NativeErrorCode == 1223)
                    throw new InvalidOperationException(T(
                        "你取消了安装 WSL 的管理员权限请求。请点击“继续”并允许权限提示，或在终端手动运行 wsl --install。",
                        "你取消了安裝 WSL 的系統管理員權限要求。請點擊「繼續」並允許權限提示，或在終端機手動執行 wsl --install。",
                        "Administrator permission for installing WSL was canceled. Click Continue and approve the prompt, or run wsl --install manually."));
                throw new InvalidOperationException(T(
                    "无法启动 WSL 安装程序（wsl --install）。请确认 Windows 10/11 已开启并支持 WSL 功能：",
                    "無法啟動 WSL 安裝程式（wsl --install）。請確認 Windows 10/11 已支援 WSL 功能：",
                    "Could not start the WSL installer (wsl --install): ") + ex.Message);
            }

            var result = new WslInstallResult();
            string defaultStatus = T(
                "正在后台下载并安装 WSL 与 Ubuntu（镜像较大，可能需要几分钟，请耐心等待）…",
                "正在背景下載並安裝 WSL 與 Ubuntu（映像較大，可能需要幾分鐘，請耐心等候）…",
                "Downloading and installing WSL & Ubuntu in the background (may take several minutes)…");
            string lastShown = defaultStatus;
            UpdateStep(0, "active", defaultStatus);
            UpdateStepProgress(0, -2);

            try
            {
                if (installer != null)
                {
                    using (installer)
                    {
                        while (!installer.HasExited)
                        {
                            if (exiting) break;
                            string _;
                            string latest = ReadLatestLogLine(logPath, out _);
                            if (!string.IsNullOrEmpty(latest))
                            {
                                Match pctMatch = Regex.Match(latest, @"(\d{1,3})(?:\.\d+)?%");
                                int pct;
                                if (pctMatch.Success && int.TryParse(pctMatch.Groups[1].Value, out pct))
                                    UpdateStepProgress(0, Math.Max(0, Math.Min(100, pct)));
                                else
                                    UpdateStepProgress(0, -2);

                                string display = pctMatch.Success ? latest : latest + T("（镜像较大，请耐心等待）", "（映像較大，請耐心等候）", " (this may take a few minutes)");
                                if (display != lastShown)
                                {
                                    lastShown = display;
                                    UpdateStep(0, "active", display);
                                }
                            }
                            await Task.Delay(400);
                        }
                        if (!exiting)
                        {
                            installer.WaitForExit();
                            result.ExitCode = installer.ExitCode;
                        }
                    }
                }

                string fullLog;
                ReadLatestLogLine(logPath, out fullLog);
                result.Output = fullLog;
                Log("wsl " + args + " exited with code " + result.ExitCode
                    + (string.IsNullOrEmpty(fullLog) ? "" : " output=" + fullLog.Replace("\r", " ").Replace("\n", " | ")));
            }
            finally
            {
                try { File.Delete(batchPath); } catch { }
                try { File.Delete(logPath); } catch { }
            }

            return result;
        }

        async Task<string> InstallWslAsync()
        {
            UpdateStep(0, "active", T(
                "未检测到 WSL 发行版，正在请求管理员权限静默安装 WSL（Ubuntu）…",
                "未偵測到 WSL 發行版，正在要求系統管理員權限以背景安裝 WSL（Ubuntu）…",
                "No WSL distribution found. Requesting administrator permission to install WSL (Ubuntu)…"));
            Log("starting hidden elevated wsl --install -d Ubuntu --no-launch");

            var result = await RunElevatedWslInstallAsync("--install -d Ubuntu --no-launch");
            if (exiting) return null;

            string detail = "";
            if (!string.IsNullOrWhiteSpace(result.Output))
            {
                string[] lines = result.Output.Trim().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = lines.Length - 1; i >= 0; i--)
                    if (!string.IsNullOrWhiteSpace(lines[i])) { detail = "\n" + lines[i].Trim(); break; }
            }
            if (result.ExitCode != 0)
                detail += "\n" + T("安装程序退出码：", "安裝程式結束代碼：", "Installer exit code: ") + result.ExitCode;

            string distro = await Task.Run(delegate { return DetectDistro(); });
            if (distro != null)
            {
                bool ready = await Task.Run(delegate { return ProbeWslReady(distro); });
                if (ready) return distro;
                throw new InvalidOperationException(string.Format(T(
                    "WSL 发行版 {0} 已安装，但暂无法执行 Linux 命令。请确认已开启 BIOS/虚拟机嵌套虚拟化（VT-x/AMD-V），如果是首次开启 WSL 功能请重启 Windows 后再点击“继续”。",
                    "WSL 發行版 {0} 已安裝，但暫時無法執行 Linux 命令。請確認已開啟 BIOS／虛擬機巢狀虛擬化（VT-x/AMD-V），若是首次啟用 WSL 功能請重新啟動 Windows 後再點擊「繼續」。",
                    "WSL distribution {0} is installed, but cannot run Linux commands yet. Ensure hardware/nested virtualization is enabled and reboot Windows if WSL was just enabled, then click Continue."), distro) + detail);
            }

            throw new InvalidOperationException(T(
                "已运行 WSL 安装程序，但尚未检测到可用的 WSL 发行版。请确认已开启虚拟化支持（虚拟机需开启嵌套虚拟化），若首次开启 WSL 功能请先重启 Windows 后再点“继续”。",
                "已執行 WSL 安裝程式，但尚未偵測到可用的 WSL 發行版。請確認已開啟虛擬化支援（虛擬機需開啟巢狀虛擬化），若首次啟用 WSL 功能請先重新啟動 Windows 後再點擊「繼續」。",
                "The WSL installer finished, but no usable distribution is ready yet. Ensure virtualization is enabled (nested virtualization for VMs), reboot Windows if WSL was enabled for the first time, and click Continue.") + detail);
        }

        async Task<string> InstallManagedNodeAsync(string distro)
        {
            UpdateStep(1, "active", T(
                "未检测到 Node.js 22+，正在下载并安装独立版 Node.js 22 LTS…",
                "未偵測到 Node.js 22+，正在下載並安裝獨立版 Node.js 22 LTS…",
                "Node.js 22+ not found. Downloading isolated Node.js 22 LTS…"));
            UpdateStepProgress(1, -2);
            Log("installing managed Node.js 22 LTS into ~/.local/share/cloudcli-launcher/node in " + distro);

            string script = string.Join("\n", new[]
            {
                "set -eu",
                "base=\"$HOME/.local/share/cloudcli-launcher\"",
                "target=\"$base/node\"",
                "tmp=\"$base/tmp\"",
                "mkdir -p \"$tmp\"",
                "tmp=$(mktemp -d \"$tmp/node-install-XXXXXX\")",
                "trap 'rm -rf \"$tmp\"' EXIT",
                "trap 'exit 1' HUP INT TERM",
                "arch=\"$(uname -m)\"",
                "case \"$arch\" in",
                "  x86_64|amd64) narch=x64 ;;",
                "  aarch64|arm64) narch=arm64 ;;",
                "  *) echo \"Unsupported CPU architecture: $arch\" >&2; exit 2 ;;",
                "esac",
                "fetch() {",
                "  if command -v curl >/dev/null 2>&1; then",
                "    curl -fsSL \"$1\" -o \"$2\"",
                "  elif command -v wget >/dev/null 2>&1; then",
                "    wget -qO \"$2\" \"$1\"",
                "  else",
                "    echo \"Neither curl nor wget is available in WSL.\" >&2",
                "    exit 3",
                "  fi",
                "}",
                "ext=tar.gz",
                "if command -v xz >/dev/null 2>&1; then ext=tar.xz; fi",
                "echo \"PROGRESS:node_resolving\"",
                "shasums=\"$tmp/SHASUMS256.txt\"",
                "fetch \"https://nodejs.org/dist/latest-v22.x/SHASUMS256.txt\" \"$shasums\"",
                "line=$(grep \"node-v22\\.[0-9.]*-linux-$narch\\.$ext$\" \"$shasums\" | head -n 1 || true)",
                "if [ -z \"$line\" ]; then echo \"Could not find Node.js v22 LTS archive for linux-$narch.$ext\" >&2; exit 4; fi",
                "hash=$(printf '%s' \"$line\" | awk '{print $1}')",
                "file=$(printf '%s' \"$line\" | awk '{print $2}')",
                "ver=$(printf '%s' \"$file\" | sed -E 's/^node-(v[0-9.]+)-linux-.*/\\1/')",
                "url=\"https://nodejs.org/dist/latest-v22.x/$file\"",
                "archive=\"$tmp/$file\"",
                "total=0",
                "if command -v curl >/dev/null 2>&1; then",
                "  total=$(curl -fsSLI \"$url\" 2>/dev/null | awk 'tolower($1)==\"content-length:\"{v=$2} END{gsub(/\\r/,\"\",v); print v+0}' || echo 0)",
                "fi",
                "rm -f \"$archive\"",
                "echo \"PROGRESS:node_dl:$ver:0:0:$total\"",
                "fetch \"$url\" \"$archive\" &",
                "fp=$!",
                "while kill -0 \"$fp\" 2>/dev/null; do",
                "  cur=$(stat -c%s \"$archive\" 2>/dev/null || echo 0)",
                "  if [ \"$total\" -gt 0 ] 2>/dev/null; then",
                "    pct=$((cur * 100 / total))",
                "    [ \"$pct\" -gt 100 ] && pct=100",
                "  else",
                "    pct=-2",
                "  fi",
                "  echo \"PROGRESS:node_dl:$ver:$pct:$cur:$total\"",
                "  sleep 0.5",
                "done",
                "wait \"$fp\"",
                "cur=$(stat -c%s \"$archive\" 2>/dev/null || echo 0)",
                "if [ \"$total\" -gt 0 ] 2>/dev/null; then echo \"PROGRESS:node_dl:$ver:100:$cur:$total\"; fi",
                "echo \"PROGRESS:node_verifying:$ver\"",
                "printf '%s  %s\\n' \"$hash\" \"$archive\" | sha256sum -c - >/dev/null",
                "echo \"PROGRESS:node_extracting:$ver\"",
                "stage=$(mktemp -d \"$tmp/node-XXXXXX\")",
                "tar -xf \"$archive\" -C \"$stage\" --strip-components=1",
                "PATH=\"$stage/bin:$PATH\" \"$stage/bin/node\" --version >/dev/null",
                "PATH=\"$stage/bin:$PATH\" \"$stage/bin/npm\" --version >/dev/null",
                "rm -rf \"$target\"",
                "mv \"$stage\" \"$target\"",
                "rm -f \"$archive\" \"$shasums\"",
                "echo \"PROGRESS:node_done:$ver\"",
                ""
            });

            var psi = new ProcessStartInfo("wsl.exe", DistroArgument(distro) + " --exec /bin/sh -s")
            {
                WorkingDirectory = AppDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            var stderrBuffer = new StringBuilder();
            using (var proc = Process.Start(psi))
            {
                byte[] scriptBytes = new UTF8Encoding(false).GetBytes(script);
                proc.StandardInput.BaseStream.Write(scriptBytes, 0, scriptBytes.Length);
                proc.StandardInput.Close();

                Task errTask = Task.Run(async delegate
                {
                    try
                    {
                        string errLine;
                        while ((errLine = await proc.StandardError.ReadLineAsync()) != null)
                        {
                            if (stderrBuffer.Length < 4096) stderrBuffer.AppendLine(errLine);
                        }
                    }
                    catch { }
                });

                Task outTask = Task.Run(async delegate
                {
                    try
                    {
                        string outLine;
                        while ((outLine = await proc.StandardOutput.ReadLineAsync()) != null)
                        {
                            if (exiting) { try { proc.Kill(); } catch { } break; }
                            outLine = outLine.Trim();
                            if (outLine == "PROGRESS:node_resolving")
                            {
                                UpdateStepProgress(1, -2);
                                UpdateStep(1, "active", T("正在获取 Node.js 22 LTS 最新版本信息…", "正在取得 Node.js 22 LTS 最新版本資訊…", "Fetching Node.js 22 LTS release info…"));
                            }
                            else if (outLine.StartsWith("PROGRESS:node_dl:"))
                            {
                                string[] p = outLine.Substring("PROGRESS:node_dl:".Length).Split(':');
                                if (p.Length == 4)
                                {
                                    string ver = p[0];
                                    int pct;
                                    long curBytes, totalBytes;
                                    if (!int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out pct)) pct = -2;
                                    long.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out curBytes);
                                    long.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out totalBytes);
                                    UpdateStepProgress(1, pct);
                                    if (totalBytes > 0)
                                    {
                                        string curMb = (curBytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture);
                                        string totMb = (totalBytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture);
                                        UpdateStep(1, "active", string.Format(T("正在下载 Node.js {0} · {1} / {2} MB", "正在下載 Node.js {0} · {1} / {2} MB", "Downloading Node.js {0} · {1} / {2} MB"), ver, curMb, totMb));
                                    }
                                    else if (curBytes > 0)
                                    {
                                        string curMb = (curBytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture);
                                        UpdateStep(1, "active", string.Format(T("正在下载 Node.js {0} · {1} MB", "正在下載 Node.js {0} · {1} MB", "Downloading Node.js {0} · {1} MB"), ver, curMb));
                                    }
                                    else
                                    {
                                        UpdateStep(1, "active", string.Format(T("正在下载 Node.js {0}…", "正在下載 Node.js {0}…", "Downloading Node.js {0}…"), ver));
                                    }
                                }
                            }
                            else if (outLine.StartsWith("PROGRESS:node_verifying:"))
                            {
                                string ver = outLine.Substring("PROGRESS:node_verifying:".Length);
                                UpdateStepProgress(1, -2);
                                UpdateStep(1, "active", string.Format(T("正在校验 Node.js {0} SHA-256…", "正在驗證 Node.js {0} SHA-256…", "Verifying Node.js {0} SHA-256…"), ver));
                            }
                            else if (outLine.StartsWith("PROGRESS:node_extracting:"))
                            {
                                string ver = outLine.Substring("PROGRESS:node_extracting:".Length);
                                UpdateStepProgress(1, -2);
                                UpdateStep(1, "active", string.Format(T("正在解压并配置 Node.js {0}…", "正在解壓並設定 Node.js {0}…", "Extracting Node.js {0}…"), ver));
                            }
                        }
                    }
                    catch { }
                });

                bool exited = await Task.Run(delegate
                {
                    var timer = Stopwatch.StartNew();
                    while (!proc.WaitForExit(250))
                    {
                        if (exiting || timer.ElapsedMilliseconds >= 300000)
                        {
                            try { proc.Kill(); } catch { }
                            return false;
                        }
                    }
                    return true;
                });
                if (exiting) return null;
                if (!exited)
                {
                    try { proc.Kill(); } catch { }
                    throw new InvalidOperationException(T(
                        "安装 Node.js 22 LTS 超时，请检查 WSL 网络后重试。",
                        "安裝 Node.js 22 LTS 逾時，請檢查 WSL 網路後再試。",
                        "Timed out installing Node.js 22 LTS. Check your WSL network and try again."));
                }
                await Task.WhenAll(outTask, errTask);
                if (exiting) return null;

                if (proc.ExitCode != 0)
                {
                    string errText = stderrBuffer.ToString().Trim();
                    Log("managed node install failed (exit " + proc.ExitCode + "): " + errText);
                    throw new InvalidOperationException(T(
                        "自动安装 Node.js 22 LTS 失败",
                        "自動安裝 Node.js 22 LTS 失敗",
                        "Failed to install Node.js 22 LTS automatically")
                        + (errText.Length > 0 ? ": " + errText : " (exit " + proc.ExitCode + ")"));
                }
            }

            string home = await Task.Run(delegate
            {
                return CaptureWsl(DistroArgument(distro) + " --exec /usr/bin/printenv HOME");
            });
            string nodePath = (home.StartsWith("/") ? home.TrimEnd('/') : "/root")
                + "/.local/share/cloudcli-launcher/node/bin/node";
            string installedVersion = await Task.Run(delegate
            {
                return CaptureWsl(DistroArgument(distro) + " --exec " + QuoteArgument(nodePath) + " --version");
            });
            Version parsed;
            if (!Version.TryParse(installedVersion.TrimStart('v'), out parsed) || parsed.Major < 22)
            {
                throw new InvalidOperationException(T(
                    "已解压 Node.js，但未能通过版本校验。请查看 logs/launcher.log。",
                    "已解壓 Node.js，但無法通過版本驗證。請查看 logs/launcher.log。",
                    "Node.js was extracted but failed verification. Check logs/launcher.log."));
            }
            Log("installed managed Node.js " + installedVersion + " at " + nodePath);
            return nodePath;
        }
    }
}
