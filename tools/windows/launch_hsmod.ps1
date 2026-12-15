# Writes the saved login token into client.config and starts Hearthstone.exe
# directly (BepInEx/HsMod load through winhttp.dll), without the Battle.net app.
#   launch_hsmod.ps1 [-Account <name>] [-WriteConfigOnly]
#   -Account          use .hsmod_token.<name> (e.g. ct) instead of .hsmod_token
#   -WriteConfigOnly  just rebuild client.config and exit
#   -WindowSize WxH   start the game with a WxH physical-pixel client area (e.g. 3324x1957)
#   -WindowPos X,Y    with -WindowSize, also place the window's top-left corner at X,Y
#   -HsAutoAccount <id>    log in with that HsAuto account's saved token
#   -PickHsAutoAccount     show a list of every HsAuto account and launch the one picked
param(
    [string]$Account = "",
    [switch]$WriteConfigOnly,
    [string]$HsAutoAccount,
    [switch]$PickHsAutoAccount,
    [switch]$UseHsAutoToken,
    [string]$WindowSize,
    [string]$WindowPos
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

function Show-Message([string]$text) {
    Add-Type -AssemblyName PresentationFramework
    [void][System.Windows.MessageBox]::Show($text, 'HsMod')
}

# Saves the requested client size (and position) where Hearthstone and Unity
# read them at startup, so the game opens that way and the launcher does not
# have to wait for its window. Leaves fullscreen setups alone.
function Set-HsWindowPrefs {
    if ($WriteConfigOnly -or -not $WindowSize) { return }
    if ($WindowSize -notmatch '^(\d+)x(\d+)$') { Show-Message "Bad -WindowSize '$WindowSize'. Use e.g. 3324x1957."; return }
    $cw = [int]$Matches[1]; $ch = [int]$Matches[2]
    $pos = $null
    if ($WindowPos) {
        if ($WindowPos -notmatch '^(-?\d+),(-?\d+)$') { Show-Message "Bad -WindowPos '$WindowPos'. Use e.g. 319,63."; return }
        $pos = @([int]$Matches[1], [int]$Matches[2])
    }
    # Unity PlayerPrefs value names end in _h<djb2-xor hash of the name>.
    # The mask is written in decimal: 0xFFFFFFFF is int32 -1 in Windows PowerShell.
    function PrefName([string]$n) {
        [uint64]$h = 5381
        foreach ($c in [Text.Encoding]::UTF8.GetBytes($n)) { $h = (($h * 33) -bxor $c) -band 4294967295 }
        "${n}_h$h"
    }
    $prefs = 'HKCU:\Software\Blizzard Entertainment\Hearthstone'
    if (-not (Test-Path -LiteralPath $prefs)) { New-Item -Path $prefs -Force | Out-Null }
    $mode = (Get-ItemProperty -LiteralPath $prefs -ErrorAction SilentlyContinue).(PrefName 'Screenmanager Fullscreen mode')
    if ($null -ne $mode -and $mode -ne 3) { return }   # 3 = windowed
    $values = [ordered]@{
        'Screenmanager Resolution Width' = $cw; 'Screenmanager Resolution Height' = $ch
        'Screenmanager Resolution Window Width' = $cw; 'Screenmanager Resolution Window Height' = $ch
    }
    if ($pos) { $values['Screenmanager Window Position X'] = $pos[0]; $values['Screenmanager Window Position Y'] = $pos[1] }
    foreach ($n in $values.Keys) {
        New-ItemProperty -LiteralPath $prefs -Name (PrefName $n) -PropertyType DWord -Value ([BitConverter]::ToInt32([BitConverter]::GetBytes([int]$values[$n]), 0)) -Force | Out-Null
    }
    # Hearthstone re-applies graphicswidth/graphicsheight from options.txt once it loads.
    $opts = Join-Path $env:LOCALAPPDATA 'Blizzard\Hearthstone\options.txt'
    if (Test-Path -LiteralPath (Split-Path -Parent $opts)) {
        $want = @{ graphicswidth = $cw; graphicsheight = $ch }
        $lines = New-Object System.Collections.Generic.List[string]
        if (Test-Path -LiteralPath $opts) {
            foreach ($l in [IO.File]::ReadAllLines($opts)) {
                if ($l -match '^(graphicswidth|graphicsheight)=') { $k = $Matches[1]; if ($want.ContainsKey($k)) { $lines.Add("$k=$($want[$k])"); $want.Remove($k) } }
                else { $lines.Add($l) }
            }
        }
        foreach ($k in @($want.Keys)) { $lines.Add("$k=$($want[$k])") }
        [IO.File]::WriteAllText($opts, ($lines -join "`r`n") + "`r`n", (New-Object Text.UTF8Encoding($false)))
    }
}
# HsMod games run with the BepInEx.HsMod preloader on their command line.
# HsAuto's own games never do. Several HsMod games (one per account) may run at once.
function Get-HsModGameIds {
    @(Get-CimInstance Win32_Process -Filter "Name = 'Hearthstone.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.CommandLine -like '*BepInEx.HsMod*' } |
        ForEach-Object { $_.ProcessId })
}
$runningGames = if ($WriteConfigOnly) { @() } else { Get-HsModGameIds }

# Prefer the running HsAuto (the offline build AtlasAuto, or an older HsAuto.Offline / Maintenance build), then the newest install in Downloads.
function Find-HsAutoApp {
    $sessionId = (Get-Process -Id $PID).SessionId
    $app = Get-Process -Name 'AtlasAuto', 'HsAuto.Offline', 'HsAuto.Maintenance' -ErrorAction SilentlyContinue |
        Where-Object { $_.SessionId -eq $sessionId -and $_.Path } |
        ForEach-Object { Split-Path -Parent $_.Path } |
        Where-Object { Test-Path -LiteralPath (Join-Path $_ 'HsAuto.Core.dll') -PathType Leaf } |
        Select-Object -First 1
    if (-not $app) {
        $downloads = Join-Path $env:USERPROFILE 'Downloads'
        $app = Get-ChildItem -LiteralPath $downloads -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -like 'HsAuto-Offline-win-x64*' -or $_.Name -like 'HsAuto-Maintenance-win-x64*' } |
            Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'HsAuto.Core.dll') -PathType Leaf } |
            ForEach-Object {
                Get-Item -LiteralPath (Join-Path $_.FullName 'AtlasAuto.exe'), (Join-Path $_.FullName 'HsAuto.Offline.exe'), (Join-Path $_.FullName 'HsAuto.Maintenance.exe') -ErrorAction SilentlyContinue
            } |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1 -ExpandProperty DirectoryName
    }
    if (-not $app) {
        Show-Message 'Unable to find the HsAuto installation. Start HsAuto and try again.'
        exit 1
    }
    $app
}

# Shows every HsAuto account (in HsAuto's order) and returns the id picked,
# or nothing if the window is closed. The last pick is preselected next time.
function Select-HsAutoAccount([string]$app) {
    $raw = & $dotnet $helper $app $PSCommandPath '-' 'list'
    if ($LASTEXITCODE -ne 0 -or -not $raw) {
        Show-Message 'Unable to read the HsAuto account list.'
        exit 1
    }
    $json = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String(($raw -join '').Trim()))
    # Windows PowerShell emits a JSON array as one object; unroll it.
    $accounts = @((ConvertFrom-Json $json) | ForEach-Object { $_ })
    if ($accounts.Count -eq 0) {
        Show-Message 'HsAuto has no accounts yet. Add one in HsAuto first.'
        exit 1
    }
    $lastFile = Join-Path $env:LOCALAPPDATA 'HsMod\last-hsauto-account.txt'
    $last = if (Test-Path -LiteralPath $lastFile) { (Get-Content -LiteralPath $lastFile -Raw).Trim() } else { '' }

    Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
    [xml]$xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="HsMod - 选择账户" Width="560" Height="420" MinWidth="420" MinHeight="260"
        WindowStartupLocation="CenterScreen" Topmost="True" FontSize="14"
        FontFamily="Microsoft YaHei UI, Segoe UI">
  <Grid Margin="12">
    <Grid.RowDefinitions>
      <RowDefinition Height="Auto"/>
      <RowDefinition Height="*"/>
      <RowDefinition Height="Auto"/>
    </Grid.RowDefinitions>
    <TextBlock Text="用哪个 HsAuto 账户启动炉石（HsMod）？双击或回车启动。" Margin="0,0,0,8" TextWrapping="Wrap"/>
    <ListView x:Name="List" Grid.Row="1" SelectionMode="Single">
      <ListView.ItemContainerStyle>
        <Style TargetType="ListViewItem">
          <Setter Property="IsEnabled" Value="{Binding Enabled}"/>
          <Setter Property="Padding" Value="2,4"/>
        </Style>
      </ListView.ItemContainerStyle>
      <ListView.View>
        <GridView>
          <GridViewColumn Header="#" Width="36" DisplayMemberBinding="{Binding Index}"/>
          <GridViewColumn Header="账户" Width="200" DisplayMemberBinding="{Binding Name}"/>
          <GridViewColumn Header="备注" Width="150" DisplayMemberBinding="{Binding Note}"/>
          <GridViewColumn Header="区服" Width="50" DisplayMemberBinding="{Binding Region}"/>
          <GridViewColumn Header="状态" Width="80">
            <GridViewColumn.CellTemplate>
              <DataTemplate>
                <TextBlock Text="{Binding Status}" Foreground="{Binding StatusColor}"/>
              </DataTemplate>
            </GridViewColumn.CellTemplate>
          </GridViewColumn>
        </GridView>
      </ListView.View>
    </ListView>
    <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,10,0,0">
      <Button x:Name="Ok" Content="启动" Width="90" Height="30" IsDefault="True" Margin="0,0,8,0"/>
      <Button Content="取消" Width="90" Height="30" IsCancel="True"/>
    </StackPanel>
  </Grid>
</Window>
'@
    $window = [Windows.Markup.XamlReader]::Load((New-Object System.Xml.XmlNodeReader $xaml))
    $list = $window.FindName('List')
    $ok = $window.FindName('Ok')

    $i = 0
    $items = foreach ($a in $accounts) {
        $i++
        $status = 'OK'; $color = 'Green'; $enabled = $true
        if (-not $a.hasToken) { $status = '无 token'; $color = 'Gray'; $enabled = $false }
        elseif ($a.restriction -like '*banned') { $status = '已封禁'; $color = 'Red' }
        elseif ($a.restriction -like '*suspended') { $status = '已停权'; $color = 'DarkOrange' }
        [pscustomobject]@{
            Index = $i; Id = $a.id; Name = $(if ($a.account) { $a.account } else { $a.id.Substring(0, 8) })
            Note = $a.note; Region = $a.region; Status = $status; StatusColor = $color; Enabled = $enabled
        }
    }
    $items = @($items)
    $list.ItemsSource = $items
    $pick = @($items | Where-Object { $_.Enabled -and $_.Id -eq $last }) + @($items | Where-Object Enabled)
    if ($pick.Count) { $list.SelectedItem = $pick[0] }
    $ok.IsEnabled = $null -ne $list.SelectedItem

    $script:picked = $null
    $accept = {
        $row = $list.SelectedItem
        if ($row -and $row.Enabled) { $script:picked = $row.Id; $window.Close() }
    }
    $list.Add_SelectionChanged({ $ok.IsEnabled = $null -ne $list.SelectedItem })
    $list.Add_MouseDoubleClick({ & $accept })
    $ok.Add_Click({ & $accept })
    $window.Add_ContentRendered({
        $window.Activate() | Out-Null
        $window.Topmost = $false
        if ($list.SelectedItem) {
            $list.ScrollIntoView($list.SelectedItem)
            $c = $list.ItemContainerGenerator.ContainerFromItem($list.SelectedItem)
            if ($c) { $c.Focus() | Out-Null }
        }
    })
    [void]$window.ShowDialog()
    if ($script:picked) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $lastFile) | Out-Null
        [IO.File]::WriteAllText($lastFile, $script:picked)
    }
    $script:picked
}

$helper = Join-Path $PSScriptRoot 'HsModAutoLogin.dll'
$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'

if ($PickHsAutoAccount) {
    if ($Account -or $UseHsAutoToken -or $HsAutoAccount) { throw 'Conflicting HsMod account options.' }
    $app = Find-HsAutoApp
    $HsAutoAccount = Select-HsAutoAccount $app
    if (-not $HsAutoAccount) { exit 0 }
}

if ($HsAutoAccount) {
    if ($Account -or $UseHsAutoToken) { throw 'Conflicting HsMod account options.' }
    $mode = if ($WriteConfigOnly) { 'config' } else { 'launch' }
    if (-not $app) { $app = Find-HsAutoApp }
    if ($mode -eq 'config') {
        & $dotnet $helper $app $PSCommandPath $HsAutoAccount $mode
        exit $LASTEXITCODE
    }
    Set-HsWindowPrefs
    # The helper stays until Hearthstone quits (it then clears the launch
    # token), so run it in the background and leave once the game is up.
    $q = { param($s) '"' + $s + '"' }
    $argLine = (@($helper, $app, $PSCommandPath, $HsAutoAccount, $mode) | ForEach-Object { & $q $_ }) -join ' '
    $proc = Start-Process -FilePath $dotnet -ArgumentList $argLine -WindowStyle Hidden -PassThru
    $null = $proc.Handle   # keeps ExitCode readable after the process ends
    # The helper first waits for another HsMod game still logging in (up to
    # 200 s), then for any HsAuto login in progress (up to 180 s).
    $deadline = (Get-Date).AddSeconds(420)
    while ((Get-Date) -lt $deadline) {
        if (@(Get-HsModGameIds | Where-Object { $runningGames -notcontains $_ }).Count) { exit 0 }
        if ($proc.HasExited) { break }
        Start-Sleep -Milliseconds 500
    }
    if (-not $proc.HasExited -or $proc.ExitCode -eq 0) { exit 0 }
    Show-Message 'Unable to start Hearthstone with the HsAuto account. Check that the account is still configured in HsAuto.'
    exit 1
}

if ($UseHsAutoToken) {
    $token = $env:HSMOD_HSAUTO_WEB_TOKEN
    $region = $env:HSMOD_HSAUTO_REGION
    Remove-Item Env:HSMOD_HSAUTO_WEB_TOKEN, Env:HSMOD_HSAUTO_REGION -ErrorAction SilentlyContinue
    if ($Account -or $token -notmatch '^[A-Za-z0-9._~+/=:-]+$' -or $region -notmatch '^(us|eu|kr|tw|cn)$') {
        throw 'Invalid HsAuto login data.'
    }
    $who = 'HsAuto account'
} else {
    if ($Account -and $Account -notmatch '^[A-Za-z0-9_-]+$') {
        Show-Message 'Account name may only use letters, digits, _ and -.'
        exit 1
    }
    $tokenFile = if ($Account) { ".hsmod_token.$Account" } else { '.hsmod_token' }
    $who = if ($Account) { $Account } else { 'main account' }
    
    if (-not (Test-Path -LiteralPath $tokenFile) -or -not (Get-Content -LiteralPath $tokenFile -Raw).Trim()) {
        Show-Message "No login token for $who. Log in at https://us.battle.net/login/en/?app=wtcg, copy the localhost:0 address, then run set_token.ps1 $Account"
        exit 1
    }
    $token = (Get-Content -LiteralPath $tokenFile -Raw).Trim()
    
    # Env is the token's first two characters (US-..., EU-...), except China.
    $region = $token.Substring(0, 2).ToLower()
}
$envHost = if ($region -eq 'cn') { 'cn.actual.battlenet.com.cn' } else { "$region.actual.battle.net" }

# Keep whatever [Log] settings are already there; replace everything else.
$log = "[Log]`r`nFileSizeLimit.Int=-1"
if (Test-Path -LiteralPath 'client.config') {
    $m = [regex]::Match((Get-Content -LiteralPath 'client.config' -Raw), '(?ms)^\[Log\].*?(?=^\[|\z)')
    if ($m.Success) { $log = $m.Value.TrimEnd() }
}
$config = @(
    '[Config]', 'Version = 3', '[Aurora]',
    "VerifyWebCredentials = `"$token`"",
    'ClientCheck = 0', 'Env.Override = 1', "Env = $envHost",
    $log
) -join "`r`n"
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'client.config'), $config + "`r`n", (New-Object Text.UTF8Encoding($false)))
Write-Output "client.config written for $who (Env = $envHost)."

if ($WriteConfigOnly) { exit 0 }
$preloader = Join-Path $PSScriptRoot 'BepInEx.HsMod\core\BepInEx.Preloader.dll'
$doorstopArgs = '--doorstop-target-assembly "' + $preloader + '"'
# Games share HsMod's settings: a second one needs its own web server port.
if ($runningGames.Count) {
    $used = @(Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | ForEach-Object { [int]$_.LocalPort })
    $port = 58745
    while ($used -contains $port) { $port++ }
    $doorstopArgs += " --port $port"
}
Set-HsWindowPrefs
Start-Process -FilePath (Join-Path $PSScriptRoot 'Hearthstone.exe') -ArgumentList $doorstopArgs -WorkingDirectory $PSScriptRoot
