# Agent notes

## Git

- Commit and push straight to the default branch, `bepinex5`, on `origin` (TianCal/HsMod). Don't create feature branches or pull requests unless asked.
- `upstream` is Pik-4/HsMod. Don't push there.

## Windows launcher

- `tools/windows/launch_hsmod.ps1` is the source of the launcher installed at `C:\Program Files (x86)\Hearthstone\launch_hsmod.ps1` on the Windows PC. The desktop shortcut runs it. After changing one copy, update the other.
- `tools/windows/HsModAutoLogin/` is the source of `HsModAutoLogin.dll` next to that launcher. Build it with `dotnet build -c Release` and copy only the dll; keep the installed `HsModAutoLogin.runtimeconfig.json`, which adds `Microsoft.WindowsDesktop.App`. It reads the account token through the HsAuto install the launcher finds: the running `AtlasAuto` (or older `HsAuto.Offline` / `HsAuto.Maintenance`), otherwise the newest `HsAuto-Offline-win-x64*` / `HsAuto-Maintenance-win-x64*` folder in Downloads. Test a change with `dotnet HsModAutoLogin.dll <HsAuto folder> <launch_hsmod.ps1 path> <account id> verify`, which only reads. `<account id>` `list` (any id, e.g. `-`) prints every account as Base64 UTF-8 JSON without tokens; the launcher's `-PickHsAutoAccount` uses it for its account picker, which the desktop shortcut passes.
