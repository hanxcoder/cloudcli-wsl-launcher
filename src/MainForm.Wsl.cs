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
        static bool IsValidDistroName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 64 || name.StartsWith("-")) return false;
            foreach (char c in name)
            {
                if (c > 127 || !(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' || c == ' '))
                    return false;
            }
            return true;
        }

        static bool IsSystemContainerDistro(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            return string.Equals(name, "docker-desktop", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "docker-desktop-data", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "rancher-desktop", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "rancher-desktop-data", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("podman-machine-", StringComparison.OrdinalIgnoreCase);
        }

        static System.Collections.Generic.List<string> ListDistros(int timeoutMs = 20000)
        {
            var result = new System.Collections.Generic.List<string>();
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string raw = CaptureWsl("-l -q", null, timeoutMs).Replace("\uFEFF", "").Replace("\0", "").Trim();
            foreach (string line in raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = line.Trim();
                if (IsValidDistroName(t) && !IsSystemContainerDistro(t) && seen.Add(t))
                    result.Add(t);
            }
            return result;
        }

        static string DetectDistro()
        {
            var distros = ListDistros();
            return distros.Count > 0 ? distros[0] : null;
        }

        static string QuoteArgument(string value)
        {
            if (value.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) >= 0)
                throw new ArgumentException("Invalid executable path");
            return value.Contains(" ") ? "\"" + value + "\"" : value;
        }

        static bool IsSafeUnixPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.StartsWith("/")
                && path.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) < 0;
        }

        static string FindNode(string distro, bool allowMissing, out string cloudCliPath, bool preferManaged = false)
        {
            string output = CaptureWsl(DistroArgument(distro)
                + " --exec timeout 20 /bin/sh ./find-node.sh " + (preferManaged ? "managed" : "existing"), timeoutMs: 25000);
            string node = null;
            cloudCliPath = null;
            foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("NODE=") && IsSafeUnixPath(line.Substring(5))) node = line.Substring(5);
                else if (line.StartsWith("CLI=") && IsSafeUnixPath(line.Substring(4))) cloudCliPath = line.Substring(4);
            }
            if (node != null || allowMissing) return node;
            throw new InvalidOperationException(T("未找到可用的 Node.js 22+：",
                "找不到可用的 Node.js 22+：", "No compatible Node.js 22+ installation found in ") + distro);
        }

        static string DistroArgument(string distro)
        {
            if (!distro.Contains(" ")) return "-d " + distro;
            // Use the registered GUID for multiword names. Some WSL versions
            // treat quotes around the distribution name as part of the name.
            using (var registrations = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Lxss"))
            {
                if (registrations != null)
                    foreach (string id in registrations.GetSubKeyNames())
                        using (var entry = registrations.OpenSubKey(id))
                        {
                            Guid guid;
                            if (entry != null && string.Equals(entry.GetValue("DistributionName") as string,
                                distro, StringComparison.OrdinalIgnoreCase) && Guid.TryParse(id, out guid))
                                return "--distribution-id " + guid.ToString("B");
                        }
            }
            throw new InvalidOperationException(T("找不到 WSL 发行版：", "找不到 WSL 發行版：",
                "Could not find the registered WSL distribution: ") + distro);
        }

        static async Task<byte[]> ReadAllBytesAsync(Stream stream)
        {
            using (var ms = new MemoryStream())
            {
                await stream.CopyToAsync(ms);
                return ms.ToArray();
            }
        }

        static string DecodeProcessOutput(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            string text;
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            else if (Array.IndexOf(bytes, (byte)0) >= 0)
                text = Encoding.Unicode.GetString(bytes);
            else
                text = Encoding.UTF8.GetString(bytes);
            return text.Replace("\uFEFF", "").Replace("\0", "").Trim();
        }

        static string CaptureWsl(string args, string expectedMissing = null, int timeoutMs = 20000)
        {
            var timer = Stopwatch.StartNew();
            try
            {
                var psi = new ProcessStartInfo("wsl.exe", args);
                psi.WorkingDirectory = AppDir;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (var p = Process.Start(psi))
                {
                    var output = ReadAllBytesAsync(p.StandardOutput.BaseStream);
                    var errors = ReadAllBytesAsync(p.StandardError.BaseStream);
                    if (!p.WaitForExit(timeoutMs))
                    {
                        Log("WSL probe timed out after " + timer.ElapsedMilliseconds + " ms: " + args);
                        try { p.Kill(); } catch { }
                        return "";
                    }
                    var readers = Task.WhenAll(output, errors);
                    readers.ContinueWith(t => { var observed = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                    if (!readers.Wait(2000))
                    {
                        Log("WSL probe output timed out: " + args);
                        return "";
                    }
                    string outText = DecodeProcessOutput(output.Result);
                    string detail = DecodeProcessOutput(errors.Result);
                    string context = args + " (exit " + p.ExitCode + ", " + timer.ElapsedMilliseconds + " ms)";
                    if (expectedMissing != null && p.ExitCode == 127)
                    {
                        Log(expectedMissing + " unavailable on PATH; checking managed installations. " + context);
                        return "";
                    }
                    if (p.ExitCode != 0)
                    {
                        if (detail.Length == 0) detail = outText;
                        Log("WSL probe failed: " + context + (detail.Length == 0 ? "" : " - " + detail));
                        return "";
                    }
                    Log("WSL probe completed: " + context);
                    return outText;
                }
            }
            catch (Exception e) { Log("WSL probe error after " + timer.ElapsedMilliseconds + " ms: " + args + " - " + e.Message); return ""; }
        }
    }
}
