using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal static class HsModAutoLogin
{
    private const string LaunchOptions = @"Software\Blizzard Entertainment\Battle.net\Launch Options\WTCG";

    private static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception error)
        {
            if (error.InnerException != null)
                error = error.InnerException;
            Console.Error.WriteLine("HsMod launch failed: " + error.GetType().Name);
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Length != 4)
            throw new ArgumentException();
        string appDirectory = args[0];
        string gameDirectory = Path.GetDirectoryName(args[1]);
        string mode = args[3];
        Guid account;
        if (mode != "list" && !Guid.TryParseExact(args[2], "N", out account))
            throw new ArgumentException();

        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs request)
        {
            string library = Path.Combine(appDirectory, new AssemblyName(request.Name).Name + ".dll");
            return File.Exists(library) ? Assembly.LoadFrom(library) : null;
        };
        // The offline build renamed the app assembly (AtlasAuto since 0.9.88); older installs still work.
        string appLibrary = new[] { "AtlasAuto.dll", "HsAuto.Offline.dll", "HsAuto.Maintenance.dll" }
            .Select(name => Path.Combine(appDirectory, name))
            .FirstOrDefault(File.Exists);
        if (appLibrary == null)
            throw new FileNotFoundException("HsAuto app library is missing.");
        Assembly app = Assembly.LoadFrom(appLibrary);
        Type store = app.GetType("HsAuto.Login.LoginCredentialStore", true);
        if (mode == "list")
        {
            ListAccounts(store);
            return 0;
        }
        object row = store.GetMethod("LoadById", new[] { typeof(string) }).Invoke(null, new object[] { args[2] });
        if (row == null)
            throw new InvalidOperationException();

        Type rowType = row.GetType();
        string token = ((string)rowType.GetProperty("Token").GetValue(row, null) ?? "").Trim();
        string region = ((string)rowType.GetProperty("Region").GetValue(row, null) ?? "").Trim().ToUpperInvariant();
        if (String.IsNullOrWhiteSpace(token) || !Regex.IsMatch(region, "^(US|EU|KR|TW|CN)$"))
            throw new InvalidOperationException();

        Type launchStore = app.GetType("HsAuto.Login.BattleNetLaunchOptionStore", true);
        MethodInfo writeWebToken = launchStore.GetMethod("WriteWebToken", new[] { typeof(string), typeof(string) });
        if (writeWebToken == null)
            throw new MissingMethodException();

        string configPath = Path.Combine(gameDirectory, "client.config");
        string modProfile = Path.Combine(gameDirectory, "BepInEx.HsMod");
        string preloader = Path.Combine(modProfile, "core", "BepInEx.Preloader.dll");
        if (!File.Exists(preloader) || !File.Exists(Path.Combine(modProfile, "plugins", "HsMod.dll")))
            throw new FileNotFoundException("HsMod plugin profile is missing.");
        if (mode == "verify")
        {
            Console.WriteLine("Live HsAuto account and Windows launch API available. Region: " + region);
            return 0;
        }
        if (mode == "config")
        {
            RemoveConfigLoginOverrides(configPath);
            return 0;
        }
        if (mode != "launch")
            throw new ArgumentException();

        Process game;
        using (var gate = new Mutex(false, @"Local\HsMod.HsAutoLogin"))
        {
            // Another HsMod launch keeps the gate while its game reads the
            // launch token (up to 150 s); queue behind it instead of failing.
            bool acquired;
            try { acquired = gate.WaitOne(TimeSpan.FromSeconds(200)); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired)
                return 1;
            try
            {
                // A second HsMod game shares HsMod's settings, so give it a
                // free web server port; the configured one is already taken.
                string portArgument = "";
                if (HsModGameRunning())
                    portArgument = " --port " + FreePort(58745);

                // HsAuto keeps its WEB_TOKEN here while one of its games logs
                // in (up to 150 s); wait for it so neither game reads the other's.
                var busy = Stopwatch.StartNew();
                while (ReadLaunchToken() != null && busy.Elapsed < TimeSpan.FromSeconds(180))
                    Thread.Sleep(500);

                RemoveConfigLoginOverrides(configPath);
                writeWebToken.Invoke(null, new object[] { token, region });
                byte[] writtenToken = ReadLaunchToken();
                if (writtenToken == null || writtenToken.Length == 0)
                    throw new InvalidOperationException();

                var start = new ProcessStartInfo(Path.Combine(gameDirectory, "Hearthstone.exe"),
                    "-launch --doorstop-target-assembly \"" + preloader + "\"" + portArgument);
                start.UseShellExecute = false;
                start.WorkingDirectory = gameDirectory;
                start.EnvironmentVariables["REGION"] = region;
                try
                {
                    game = Process.Start(start);
                    game.WaitForExit(150000);
                }
                finally
                {
                    ClearLaunchToken(writtenToken);
                }
            }
            finally
            {
                gate.ReleaseMutex();
            }
        }
        // Stay until the game quits: HsAuto reads this command line to tell
        // which account the HsMod game belongs to.
        using (game)
            game.WaitForExit();
        return 0;
    }

    private static bool HsModGameRunning()
    {
        foreach (Process process in Process.GetProcessesByName("Hearthstone"))
        {
            using (process)
            {
                string commandLine = ReadCommandLine(process.Id);
                if (commandLine != null && commandLine.IndexOf("BepInEx.HsMod", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
        }
        return false;
    }

    private static int FreePort(int first)
    {
        var used = new HashSet<int>(IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(e => e.Port));
        for (int port = first; port < first + 200; port++)
            if (!used.Contains(port))
                return port;
        throw new InvalidOperationException("No free HsMod web server port.");
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int informationClass, IntPtr information, int length, out int returnLength);

    // ProcessCommandLineInformation (60) needs only PROCESS_QUERY_LIMITED_INFORMATION.
    private static string ReadCommandLine(int processId)
    {
        try
        {
            using (SafeProcessHandle handle = OpenProcess(0x1000, false, processId))
            {
                if (handle.IsInvalid)
                    return null;
                int length;
                NtQueryInformationProcess(handle, 60, IntPtr.Zero, 0, out length);
                if (length <= 0 || length > 1 << 20)
                    return null;
                IntPtr buffer = Marshal.AllocHGlobal(length);
                try
                {
                    int ignored;
                    if (NtQueryInformationProcess(handle, 60, buffer, length, out ignored) != 0)
                        return null;
                    // UNICODE_STRING: ushort Length, ushort MaximumLength, then the buffer pointer.
                    int byteCount = (ushort)Marshal.ReadInt16(buffer);
                    IntPtr text = Marshal.ReadIntPtr(buffer, IntPtr.Size);
                    return text == IntPtr.Zero ? null : Marshal.PtrToStringUni(text, byteCount / 2);
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
        }
        catch
        {
            return null;
        }
    }

    // Prints every HsAuto account, in HsAuto's order, as Base64 of UTF-8 JSON
    // so names survive the console code page. Tokens are never printed.
    private static void ListAccounts(Type store)
    {
        var rows = (IEnumerable)store.GetMethod("LoadAll", Type.EmptyTypes).Invoke(null, null);
        var list = new List<Dictionary<string, object>>();
        foreach (object row in rows)
        {
            Type t = row.GetType();
            Func<string, string> text = name => ((string)t.GetProperty(name).GetValue(row, null) ?? "").Trim();
            list.Add(new Dictionary<string, object>
            {
                { "id", text("Id") },
                { "account", text("Account") },
                { "note", text("Note") },
                { "region", text("Region").ToUpperInvariant() },
                { "hasToken", text("Token").Length != 0 },
                { "restriction", text("GameAccountRestrictionState") },
            });
        }
        Console.Out.Write(Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(list))));
    }

    private static byte[] ReadLaunchToken()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(LaunchOptions))
            return key == null ? null : key.GetValue("WEB_TOKEN") as byte[];
    }

    private static void ClearLaunchToken(byte[] writtenToken)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(LaunchOptions, true))
        {
            if (key == null)
                return;
            byte[] currentToken = key.GetValue("WEB_TOKEN") as byte[];
            if (currentToken != null && writtenToken.SequenceEqual(currentToken))
                key.DeleteValue("WEB_TOKEN", false);
        }
    }

    private static void RemoveConfigLoginOverrides(string path)
    {
        if (!File.Exists(path))
            return;
        string original = File.ReadAllText(path);
        string updated = Regex.Replace(original,
            @"(?ims)^(\s*\[Aurora\][^\r\n]*\r?\n)(.*?)(?=^[ \t]*\[|\z)",
            delegate(Match section)
            {
                return section.Groups[1].Value + Regex.Replace(section.Groups[2].Value,
                    @"(?im)^[ \t]*(?:VerifyWebCredentials|Env(?:\.Override)?)[ \t]*=[^\r\n]*(?:\r?\n|\z)", "");
            });
        if (updated == original)
            return;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string backup = temporary + ".bak";
        try
        {
            File.WriteAllText(temporary, updated, new UTF8Encoding(false));
            File.Replace(temporary, path, backup);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
            if (File.Exists(backup))
                File.Delete(backup);
        }
    }
}
