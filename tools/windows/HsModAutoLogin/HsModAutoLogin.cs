using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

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

        using (var gate = new Mutex(false, @"Local\HsMod.HsAutoLogin"))
        {
            bool acquired;
            try { acquired = gate.WaitOne(0); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired)
                return 1;
            try
            {
                if (Process.GetProcessesByName("Hearthstone").Length != 0)
                    return 1;

                RemoveConfigLoginOverrides(configPath);
                writeWebToken.Invoke(null, new object[] { token, region });
                byte[] writtenToken = ReadLaunchToken();
                if (writtenToken == null || writtenToken.Length == 0)
                    throw new InvalidOperationException();

                var start = new ProcessStartInfo(Path.Combine(gameDirectory, "Hearthstone.exe"),
                    "-launch --doorstop-target-assembly \"" + preloader + "\"");
                start.UseShellExecute = false;
                start.WorkingDirectory = gameDirectory;
                start.EnvironmentVariables["REGION"] = region;
                try
                {
                    using (Process game = Process.Start(start))
                        game.WaitForExit(150000);
                }
                finally
                {
                    ClearLaunchToken(writtenToken);
                }
                return 0;
            }
            finally
            {
                gate.ReleaseMutex();
            }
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
