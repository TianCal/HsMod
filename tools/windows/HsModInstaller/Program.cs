using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace HsModInstaller
{
    // 一键把 HsMod（BepInEx 5 + HsMod.dll + 预设的 config）装进炉石目录。
    // 要装的文件在 exe 内嵌的 payload.zip 里，结构和炉石目录一致。
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerForm());
        }
    }

    internal sealed class InstallerForm : Form
    {
        private readonly TextBox pathBox = new TextBox();
        private readonly Label statusLabel = new Label();
        private readonly CheckBox overwriteConfig = new CheckBox();
        private readonly Button browseButton = new Button();
        private readonly Button installButton = new Button();
        private readonly TextBox logBox = new TextBox();

        public InstallerForm()
        {
            Text = "HsMod 一键安装";
            Font = new Font("Microsoft YaHei UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 400);
            Padding = new Padding(12);

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 5; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var title = new Label { Text = "炉石传说安装目录（里面有 Hearthstone.exe）：", AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
            layout.Controls.Add(title, 0, 0);
            layout.SetColumnSpan(title, 2);

            pathBox.Dock = DockStyle.Fill;
            pathBox.Margin = new Padding(0, 2, 6, 0);
            pathBox.TextChanged += (s, e) => UpdateStatus();
            layout.Controls.Add(pathBox, 0, 1);

            browseButton.Text = "浏览…";
            browseButton.AutoSize = true;
            browseButton.Click += (s, e) => Browse();
            layout.Controls.Add(browseButton, 1, 1);

            statusLabel.AutoSize = true;
            statusLabel.Margin = new Padding(0, 6, 0, 6);
            layout.Controls.Add(statusLabel, 0, 2);
            layout.SetColumnSpan(statusLabel, 2);

            overwriteConfig.Text = "使用预设的 HsMod 设置和对局数据（覆盖目录里已有的，旧文件会备份）";
            overwriteConfig.Checked = true;
            overwriteConfig.AutoSize = true;
            layout.Controls.Add(overwriteConfig, 0, 3);
            layout.SetColumnSpan(overwriteConfig, 2);

            installButton.Text = "安装 HsMod";
            installButton.AutoSize = true;
            installButton.Padding = new Padding(16, 4, 16, 4);
            installButton.Margin = new Padding(0, 8, 0, 8);
            installButton.Anchor = AnchorStyles.Left;
            installButton.Click += async (s, e) => await InstallAsync();
            layout.Controls.Add(installButton, 0, 4);
            layout.SetColumnSpan(installButton, 2);

            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.Dock = DockStyle.Fill;
            layout.Controls.Add(logBox, 0, 5);
            layout.SetColumnSpan(logBox, 2);

            Controls.Add(layout);
            AcceptButton = installButton;

            Load += (s, e) =>
            {
                string found = HearthstoneLocator.Find();
                if (found != null)
                {
                    pathBox.Text = found;
                    Log("自动找到炉石：" + found);
                }
                else
                {
                    UpdateStatus();
                    Log("没有自动找到炉石，请点“浏览…”选择炉石安装目录。");
                }
            };
        }

        private void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            logBox.AppendText(line + Environment.NewLine);
        }

        private string NormalizedPath() => HearthstoneLocator.Normalize(pathBox.Text);

        private void UpdateStatus()
        {
            string path = NormalizedPath();
            bool ok = path != null && HearthstoneLocator.IsHearthstoneDir(path);
            if (path == null)
            {
                statusLabel.Text = "请选择炉石安装目录。";
                statusLabel.ForeColor = SystemColors.GrayText;
            }
            else if (ok)
            {
                bool installed = File.Exists(Path.Combine(path, @"BepInEx\plugins\HsMod.dll"));
                statusLabel.Text = installed ? "✔ 找到炉石，已经装过 HsMod，安装会更新到这个版本。" : "✔ 找到炉石。";
                statusLabel.ForeColor = Color.ForestGreen;
            }
            else
            {
                statusLabel.Text = "✘ 这个目录里没有 Hearthstone.exe。";
                statusLabel.ForeColor = Color.Firebrick;
            }
            installButton.Enabled = ok;
        }

        private void Browse()
        {
            string start = NormalizedPath();
            if (start == null || !Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string picked = FolderPicker.Pick(this, "选择炉石传说安装目录", start);
            if (picked != null)
            {
                pathBox.Text = picked;
                string normalized = NormalizedPath();
                if (normalized != picked) pathBox.Text = normalized;
            }
        }

        private async Task InstallAsync()
        {
            string dir = NormalizedPath();
            if (dir == null || !HearthstoneLocator.IsHearthstoneDir(dir)) return;

            while (Process.GetProcessesByName("Hearthstone").Length > 0)
            {
                var answer = MessageBox.Show(this, "炉石正在运行，请先关闭炉石再安装。\n\n关闭后点“重试”。", Text,
                    MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
                if (answer != DialogResult.Retry) return;
            }

            installButton.Enabled = browseButton.Enabled = overwriteConfig.Enabled = pathBox.Enabled = false;
            bool overwrite = overwriteConfig.Checked;
            Log("");
            Log("开始安装到：" + dir);
            try
            {
                await Task.Run(() => Installer.Install(dir, overwrite, Log));
                Log("安装完成。");
                MessageBox.Show(this,
                    "HsMod 安装完成。\n\n像平常一样从战网启动炉石即可。\n游戏里按 Esc → “插件设置” 可以改设置。\n\n要卸载，删除炉石目录里的 winhttp.dll 即可停用。",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("安装失败：" + ex.Message);
                MessageBox.Show(this, "安装失败：\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                browseButton.Enabled = overwriteConfig.Enabled = pathBox.Enabled = true;
                UpdateStatus();
            }
        }
    }

    internal static class Installer
    {
        public static void Install(string dir, bool overwriteConfig, Action<string> log)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string configBackup = Path.Combine(dir, @"BepInEx\config\backup-" + stamp);

            string pluginsDir = Path.Combine(dir, @"BepInEx\plugins");
            if (Directory.Exists(pluginsDir))
            {
                var others = Directory.GetFiles(pluginsDir, "*.dll", SearchOption.AllDirectories)
                    .Where(f => !Path.GetFileName(f).Equals("HsMod.dll", StringComparison.OrdinalIgnoreCase)).ToList();
                if (others.Count > 0)
                    log("注意：BepInEx\\plugins 里还有其他插件，会和 HsMod 一起加载：" + string.Join("、", others.Select(Path.GetFileName)));
            }

            using (var stream = typeof(Installer).Assembly.GetManifestResourceStream("payload.zip"))
            {
                if (stream == null) throw new InvalidOperationException("安装包里缺少 payload.zip。");
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    int written = 0, kept = 0;
                    foreach (var entry in zip.Entries)
                    {
                        if (entry.FullName.EndsWith("/") || entry.Length == 0 && entry.Name.Length == 0) continue;
                        string relative = entry.FullName.Replace('/', '\\');
                        string target = Path.GetFullPath(Path.Combine(dir, relative));
                        if (!target.StartsWith(Path.GetFullPath(dir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("安装包里有非法路径：" + entry.FullName);

                        bool isConfig = relative.StartsWith(@"BepInEx\config\", StringComparison.OrdinalIgnoreCase);
                        if (File.Exists(target))
                        {
                            if (isConfig && !overwriteConfig) { kept++; continue; }
                            if (isConfig && !SameContent(entry, target))
                            {
                                Directory.CreateDirectory(configBackup);
                                File.Copy(target, Path.Combine(configBackup, Path.GetFileName(target)), true);
                            }
                            else if (relative.Equals("doorstop_config.ini", StringComparison.OrdinalIgnoreCase) && !SameContent(entry, target))
                            {
                                File.Copy(target, target + ".bak-" + stamp, true);
                                log("原来的 doorstop_config.ini 已备份为 doorstop_config.ini.bak-" + stamp);
                            }
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        entry.ExtractToFile(target, true);
                        written++;
                    }
                    log($"写入 {written} 个文件" + (kept > 0 ? $"，保留已有设置 {kept} 个" : "") + "。");
                    if (Directory.Exists(configBackup))
                        log("原来的设置已备份到：" + configBackup);
                }
            }
        }

        private static bool SameContent(ZipArchiveEntry entry, string path)
        {
            if (new FileInfo(path).Length != entry.Length) return false;
            using (var a = entry.Open())
            using (var b = File.OpenRead(path))
            {
                var bufA = new byte[81920];
                var bufB = new byte[81920];
                while (true)
                {
                    int n = ReadFull(a, bufA);
                    int m = ReadFull(b, bufB);
                    if (n != m) return false;
                    if (n == 0) return true;
                    for (int i = 0; i < n; i++) if (bufA[i] != bufB[i]) return false;
                }
            }
        }

        private static int ReadFull(Stream s, byte[] buf)
        {
            int total = 0;
            while (total < buf.Length)
            {
                int n = s.Read(buf, total, buf.Length - total);
                if (n == 0) break;
                total += n;
            }
            return total;
        }
    }
}
