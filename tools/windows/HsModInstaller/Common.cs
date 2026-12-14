using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// 安装器和卸载器共用：找炉石目录、选文件夹对话框
namespace HsModInstaller
{
    internal static class HearthstoneLocator
    {
        // 选到 Hearthstone.exe 本身或炉石的上一级目录，也能认出来
        public static string Normalize(string text)
        {
            string path = (text ?? "").Trim().Trim('"');
            if (path.Length == 0) return null;
            if (File.Exists(path) && Path.GetFileName(path).Equals("Hearthstone.exe", StringComparison.OrdinalIgnoreCase))
                path = Path.GetDirectoryName(path);
            if (!IsHearthstoneDir(path))
            {
                string sub = Path.Combine(path, "Hearthstone");
                if (IsHearthstoneDir(sub)) path = sub;
            }
            return path;
        }

        public static bool IsHearthstoneDir(string dir)
        {
            try { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "Hearthstone.exe")); }
            catch { return false; }
        }

        // 先看战网写的卸载信息，再在每个本地磁盘上找常见目录
        public static string Find()
        {
            foreach (string dir in Candidates())
                if (IsHearthstoneDir(dir)) return Path.GetFullPath(dir).TrimEnd('\\');
            return null;
        }

        private static IEnumerable<string> Candidates()
        {
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                string location = null;
                try
                {
                    using (var root = RegistryKey.OpenBaseKey(hive, view))
                    using (var key = root.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone"))
                        location = key?.GetValue("InstallLocation") as string;
                }
                catch { }
                if (!string.IsNullOrWhiteSpace(location)) yield return location.Trim('"');
            }

            string[] relatives =
            {
                @"Program Files (x86)\Hearthstone", @"Program Files\Hearthstone",
                @"Program Files (x86)\Battle.net\Hearthstone", @"Program Files (x86)\Blizzard\Hearthstone",
                @"Hearthstone", @"Games\Hearthstone", @"Game\Hearthstone", @"Battle.net\Hearthstone", @"Blizzard\Hearthstone",
                @"炉石传说", @"Games\炉石传说", @"Program Files (x86)\炉石传说",
            };
            DriveInfo[] drives;
            try { drives = DriveInfo.GetDrives(); } catch { drives = new DriveInfo[0]; }
            foreach (var drive in drives)
            {
                bool ok;
                try { ok = drive.DriveType == DriveType.Fixed && drive.IsReady; } catch { ok = false; }
                if (!ok) continue;
                foreach (string rel in relatives) yield return Path.Combine(drive.RootDirectory.FullName, rel);
            }
        }
    }

    // Windows 资源管理器样式的“选择文件夹”对话框（IFileOpenDialog + FOS_PICKFOLDERS），失败时退回旧的 FolderBrowserDialog
    internal static class FolderPicker
    {
        public static string Pick(IWin32Window owner, string title, string startDir)
        {
            try { return PickModern(owner, title, startDir); }
            catch (COMException) { }
            catch (InvalidCastException) { }
            using (var dialog = new FolderBrowserDialog { Description = title, SelectedPath = startDir ?? "" })
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedPath : null;
        }

        private const uint FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_PATHMUSTEXIST = 0x800;
        private const uint SIGDN_FILESYSPATH = 0x80058000;
        private const int ERROR_CANCELLED = unchecked((int)0x800704C7);

        private static string PickModern(IWin32Window owner, string title, string startDir)
        {
            var dialog = (IFileDialog)new FileOpenDialogRCW();
            try
            {
                dialog.GetOptions(out uint options);
                dialog.SetOptions(options | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST);
                dialog.SetTitle(title);
                if (!string.IsNullOrEmpty(startDir) && Directory.Exists(startDir))
                {
                    var iid = typeof(IShellItem).GUID;
                    if (SHCreateItemFromParsingName(startDir, IntPtr.Zero, ref iid, out IShellItem folder) == 0)
                        dialog.SetFolder(folder);
                }
                int hr = dialog.Show(owner?.Handle ?? IntPtr.Zero);
                if (hr == ERROR_CANCELLED) return null;
                if (hr != 0) Marshal.ThrowExceptionForHR(hr);
                dialog.GetResult(out IShellItem result);
                result.GetDisplayName(SIGDN_FILESYSPATH, out IntPtr namePtr);
                try { return Marshal.PtrToStringUni(namePtr); }
                finally { Marshal.FreeCoTaskMem(namePtr); }
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItem item);

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogRCW { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
            void SetFileTypeIndex(uint iFileType);
            void GetFileTypeIndex(out uint piFileType);
            void Advise(IntPtr pfde, out uint pdwCookie);
            void Unadvise(uint dwCookie);
            void SetOptions(uint fos);
            void GetOptions(out uint pfos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem ppsi);
            void GetCurrentSelection(out IShellItem ppsi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
            void GetResult(out IShellItem ppsi);
            void AddPlace(IShellItem psi, int fdap);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr pFilter);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem ppsi);
            void GetDisplayName(uint sigdnName, out IntPtr ppszName);
            void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
            void Compare(IShellItem psi, uint hint, out int piOrder);
        }
    }
}
