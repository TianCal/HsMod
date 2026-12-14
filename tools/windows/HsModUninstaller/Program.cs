using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HsModInstaller
{
    // 把 HsModInstaller 装进炉石目录的东西删掉。
    // BepInEx 里没有别的插件时，连 BepInEx 和 Doorstop（winhttp.dll）一起删；有别的插件时只删 HsMod 自己的文件，BepInEx 留给别的插件用。
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new UninstallerForm());
        }
    }

    internal sealed class UninstallerForm : Form
    {
        private readonly TextBox pathBox = new TextBox();
        private readonly Label statusLabel = new Label();
        private readonly CheckBox backupConfig = new CheckBox();
        private readonly Button browseButton = new Button();
        private readonly Button uninstallButton = new Button();
        private readonly TextBox logBox = new TextBox();

        public UninstallerForm()
        {
            Text = "HsMod 卸载";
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

            backupConfig.Text = "删除前把 HsMod 设置和对局数据备份到桌面（zip）";
            backupConfig.Checked = true;
            backupConfig.AutoSize = true;
            layout.Controls.Add(backupConfig, 0, 3);
            layout.SetColumnSpan(backupConfig, 2);

            uninstallButton.Text = "卸载 HsMod";
            uninstallButton.AutoSize = true;
            uninstallButton.Padding = new Padding(16, 4, 16, 4);
            uninstallButton.Margin = new Padding(0, 8, 0, 8);
            uninstallButton.Anchor = AnchorStyles.Left;
            uninstallButton.Click += async (s, e) => await UninstallAsync();
            layout.Controls.Add(uninstallButton, 0, 4);
            layout.SetColumnSpan(uninstallButton, 2);

            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.Dock = DockStyle.Fill;
            layout.Controls.Add(logBox, 0, 5);
            layout.SetColumnSpan(logBox, 2);

            Controls.Add(layout);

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
            bool canUninstall = false;
            if (path == null)
            {
                statusLabel.Text = "请选择炉石安装目录。";
                statusLabel.ForeColor = SystemColors.GrayText;
            }
            else if (!HearthstoneLocator.IsHearthstoneDir(path))
            {
                statusLabel.Text = "✘ 这个目录里没有 Hearthstone.exe。";
                statusLabel.ForeColor = Color.Firebrick;
            }
            else
            {
                var plan = Uninstaller.Plan(path);
                if (plan.Items.Count == 0)
                {
                    statusLabel.Text = "这里没有装 HsMod，不用卸载。";
                    statusLabel.ForeColor = SystemColors.GrayText;
                }
                else
                {
                    canUninstall = true;
                    statusLabel.Text = plan.Full
                        ? "✔ 找到 HsMod，会删除 HsMod、BepInEx 和 winhttp.dll，恢复成原版炉石。"
                        : "✔ 找到 HsMod。BepInEx 里还有其他插件（" + string.Join("、", plan.OtherPlugins) + "），只删 HsMod 自己的文件。";
                    statusLabel.ForeColor = Color.ForestGreen;
                }
            }
            uninstallButton.Enabled = canUninstall;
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

        private async Task UninstallAsync()
        {
            string dir = NormalizedPath();
            if (dir == null || !HearthstoneLocator.IsHearthstoneDir(dir)) return;

            while (Process.GetProcessesByName("Hearthstone").Length > 0)
            {
                var answer = MessageBox.Show(this, "炉石正在运行，请先关闭炉石再卸载。\n\n关闭后点“重试”。", Text,
                    MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
                if (answer != DialogResult.Retry) return;
            }

            var plan = Uninstaller.Plan(dir);
            if (plan.Items.Count == 0) { UpdateStatus(); return; }
            bool backup = backupConfig.Checked;
            string list = string.Join("\n", plan.Items.Select(x => "  " + x.Substring(dir.Length).TrimStart('\\') + (Directory.Exists(x) ? "\\（整个文件夹）" : "")));
            var confirm = MessageBox.Show(this,
                "将从炉石目录删除：\n\n" + list + "\n\n" + (backup ? "设置和对局数据会先备份到桌面。" : "没有勾选备份，设置和对局数据会一起删掉。") + "\n\n确定卸载吗？",
                Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.OK) return;

            uninstallButton.Enabled = browseButton.Enabled = backupConfig.Enabled = pathBox.Enabled = false;
            Log("");
            Log("开始卸载：" + dir);
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                await Task.Run(() => Uninstaller.Run(dir, backup ? desktop : null, Log));
                Log("卸载完成。");
                MessageBox.Show(this, "HsMod 已卸载。\n\n像平常一样从战网启动炉石即可。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("卸载失败：" + ex.Message);
                MessageBox.Show(this, "卸载失败：\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                browseButton.Enabled = backupConfig.Enabled = pathBox.Enabled = true;
                UpdateStatus();
            }
        }
    }

    internal static class Uninstaller
    {
        // HsMod 自己的设置和数据文件（在 BepInEx\config 里）
        private static readonly string[] HsModConfigFiles =
        {
            "HsMod.cfg", "HsSkins.cfg", "HsMixHeroSkins.json", "HsHeroSkinBag.json", "HsDisenchant.json", "HsUsedCards.json",
        };

        public class UninstallPlan
        {
            public bool Full;                                    // true：连 BepInEx 和 Doorstop 一起删
            public List<string> Items = new List<string>();      // 要删的文件和文件夹（完整路径）
            public List<string> OtherPlugins = new List<string>();
            public List<string> ConfigToBackup = new List<string>();
        }

        public static UninstallPlan Plan(string dir)
        {
            var plan = new UninstallPlan();
            string bepinex = Path.Combine(dir, "BepInEx");
            string plugins = Path.Combine(bepinex, "plugins");
            string config = Path.Combine(bepinex, "config");
            bool hasHsMod = File.Exists(Path.Combine(plugins, "HsMod.dll"));

            foreach (string sub in new[] { "plugins", "patchers" })
            {
                string folder = Path.Combine(bepinex, sub);
                if (!Directory.Exists(folder)) continue;
                plan.OtherPlugins.AddRange(Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories)
                    .Where(f => !Path.GetFileName(f).Equals("HsMod.dll", StringComparison.OrdinalIgnoreCase))
                    .Select(Path.GetFileName));
            }

            foreach (string name in HsModConfigFiles)
            {
                string f = Path.Combine(config, name);
                if (File.Exists(f)) plan.ConfigToBackup.Add(f);
            }

            plan.Full = plan.OtherPlugins.Count == 0;
            if (plan.Full)
            {
                // 只在确实装过 HsMod / BepInEx 时才动 Doorstop，免得删掉别的东西用的 winhttp.dll
                if (!hasHsMod && !Directory.Exists(bepinex)) return plan;
                foreach (string name in new[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version" })
                {
                    string f = Path.Combine(dir, name);
                    if (File.Exists(f)) plan.Items.Add(f);
                }
                plan.Items.AddRange(Directory.GetFiles(dir, "doorstop_config.ini.bak-*"));
                if (Directory.Exists(bepinex)) plan.Items.Add(bepinex);
                // 没装 HsMod、BepInEx 也是空的，就不算装过
                if (!hasHsMod && plan.ConfigToBackup.Count == 0 && !File.Exists(Path.Combine(bepinex, @"core\BepInEx.dll"))) plan.Items.Clear();
            }
            else
            {
                if (Directory.Exists(plugins))
                    plan.Items.AddRange(Directory.GetFiles(plugins, "HsMod.dll*"));
                plan.Items.AddRange(plan.ConfigToBackup);
                if (Directory.Exists(config)) plan.Items.AddRange(Directory.GetDirectories(config, "backup-*"));
                string logs = Path.Combine(bepinex, "HsMod");
                if (Directory.Exists(logs)) plan.Items.Add(logs);
                if (!hasHsMod && plan.ConfigToBackup.Count == 0) plan.Items.Clear();
            }
            return plan;
        }

        // backupDir 为 null 时不备份；返回备份文件路径（没备份时为 null）
        public static string Run(string dir, string backupDir, Action<string> log)
        {
            var plan = Plan(dir);
            string backupPath = null;
            if (backupDir != null)
            {
                string config = Path.Combine(dir, @"BepInEx\config");
                var files = plan.Full && Directory.Exists(config)
                    ? Directory.GetFiles(config, "*", SearchOption.AllDirectories).ToList()
                    : plan.ConfigToBackup;
                if (files.Count > 0)
                {
                    Directory.CreateDirectory(backupDir);
                    backupPath = Path.Combine(backupDir, "HsMod设置备份-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip");
                    using (var zip = ZipFile.Open(backupPath, ZipArchiveMode.Create))
                        foreach (string f in files)
                            zip.CreateEntryFromFile(f, f.Substring(config.Length).TrimStart('\\').Replace('\\', '/'));
                    log($"已备份 {files.Count} 个设置文件到：{backupPath}");
                }
            }

            int removed = 0;
            foreach (string item in plan.Items)
            {
                if (Directory.Exists(item)) Directory.Delete(item, true);
                else if (File.Exists(item)) File.Delete(item);
                else continue;
                removed++;
            }
            log($"删除了 {removed} 项" + (plan.Full ? "，已恢复成原版炉石。" : "，BepInEx 和其他插件保留。"));
            return backupPath;
        }
    }
}
