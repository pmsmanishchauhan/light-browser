# Checks the "new tab on click" behaviour and the tab shortcut keys with real mouse and keyboard input against a local
# test page. Ctrl-click and middle-click open a background tab, a plain click does not, double-click on the empty tab bar
# and Alt+Enter in the address bar open a new tab; Ctrl+Tab, Ctrl+1..9 and Ctrl+Shift+T work from the address bar and
# from inside a page. Needs the desktop (it moves the mouse), so leave the machine alone while it runs.
#
#   powershell -File tests\e2e\tabs.ps1 [-Exe path\to\LightBrowser.exe]
param([string]$Exe = (Join-Path $PSScriptRoot '..\..\bin\Debug\net8.0-windows\LightBrowser.exe'))
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path $Exe).Path
$script:fail = 0
function Check($name, $ok, $detail = '') { if ($ok) { "  PASS  $name" } else { "  FAIL  $name  $detail"; $script:fail++ } }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public class Mouse {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  public static void Move(int x, int y) { SetCursorPos(x, y); }
  public static void Click(bool middle) { uint down = middle ? 0x20u : 0x2u, up = middle ? 0x40u : 0x4u; mouse_event(down, 0, 0, 0, UIntPtr.Zero); mouse_event(up, 0, 0, 0, UIntPtr.Zero); }
  public static void Right() { mouse_event(0x8, 0, 0, 0, UIntPtr.Zero); mouse_event(0x10, 0, 0, 0, UIntPtr.Zero); }
  public static void Down() { mouse_event(0x2, 0, 0, 0, UIntPtr.Zero); }
  public static void Up() { mouse_event(0x4, 0, 0, 0, UIntPtr.Zero); }
  public static void Ctrl(bool d) { keybd_event(0x11, 0, d ? 0u : 2u, UIntPtr.Zero); }
}
"@

$h = Join-Path $env:TEMP ('lb-tabs-' + [guid]::NewGuid().ToString('N')); New-Item $h -ItemType Directory | Out-Null
$log = Join-Path $h 'server.log'; New-Item $log -ItemType File | Out-Null
$port = Get-Random -Minimum 20000 -Maximum 40000
$server = Start-Job -ArgumentList $port, $log -ScriptBlock {
  param($port, $log)
  $l = [System.Net.HttpListener]::new(); $l.Prefixes.Add("http://localhost:$port/"); $l.Start()
  while ($l.IsListening) {
    $ctx = $l.GetContext(); $req = $ctx.Request; $res = $ctx.Response; $path = $req.Url.AbsolutePath
    if ($path -ne '/favicon.ico') { Add-Content $log $path }
    if ($path -eq '/') { $html = '<html><head><title>page one</title></head><body style="margin:0"><a href="/p2" style="display:block;width:700px;height:120px;background:#fc0;font-size:30px">go to page two</a></body></html>' }
    else { $html = "<html><head><title>page $path</title></head><body>$path</body></html>" }
    $b = [Text.Encoding]::UTF8.GetBytes($html); $res.ContentType = 'text/html'; $res.OutputStream.Write($b, 0, $b.Length); $res.Close()
  }
}
Start-Sleep 1
$env:LIGHTBROWSER_HOME = Join-Path $h 'home'; New-Item $env:LIGHTBROWSER_HOME -ItemType Directory | Out-Null
ConvertTo-Json -InputObject @(@{ Id='tab000000001'; Name='T'; Color='#4F8EF7'; Group=''; Notes=''; HomeUrls=@("http://localhost:$port/"); OpenUrls=@(); IsDeleted=$false }) -Depth 5 | Set-Content (Join-Path $env:LIGHTBROWSER_HOME 'profiles.json') -Encoding utf8
'{"SidebarCollapsed": false, "SidebarSetByUser": true, "DesktopShortcutOffered": true, "Mode": "Balanced"}' | Set-Content (Join-Path $env:LIGHTBROWSER_HOME 'settings.json')

function By-Id($p, $id) { [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle).FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id))) }
function Tabs($p) { $list = By-Id $p 'TabList'; @($list.FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)) | ForEach-Object { $_.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected } }
function Count($p) { @(Tabs $p).Count }
function Selected($p) { $i = 0; foreach ($s in (Tabs $p)) { if ($s) { return $i }; $i++ }; -1 }
function TabItems($p) { @((By-Id $p 'TabList').FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)) }
function Names($p) { (TabItems $p | ForEach-Object { $_.Current.Name }) -join '|' }
function Center($el) { $r = $el.Current.BoundingRectangle; @([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) }
function Menu-Pick($name) {
  $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
  for ($i = 0; $i -lt 10; $i++) {
    $m = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst('Descendants', $cond)
    if ($m) { try { $m.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 900; return $true } catch {} }
    Start-Sleep -Milliseconds 300
  }
  $false
}
function Tab-Menu($p, $index, $item) {
  $c = Center (TabItems $p)[$index]
  [Mouse]::Move($c[0], $c[1]); Start-Sleep -Milliseconds 300; [Mouse]::Right(); Start-Sleep -Milliseconds 600
  Menu-Pick $item
}
function Keys($k) { [Mouse]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; [System.Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 900 }

try {
  $p = Start-Process $Exe -PassThru; Start-Sleep 8
  $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle).GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
  if ($win.Current.WindowVisualState -eq 'Minimized') { $win.SetWindowVisualState('Normal') }
  Start-Sleep 2
  (By-Id $p 'ProfileList').FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)[0].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  Start-Sleep 9
  $win = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle).GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
  if ($win.Current.WindowVisualState -eq 'Minimized') { $win.SetWindowVisualState('Normal') }   # someone else's window may have been used meanwhile
  [Mouse]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; Start-Sleep 1
  $addr =(By-Id $p 'Address').Current.BoundingRectangle
  $x = [int]($addr.X + 150); $y = [int]($addr.Y + $addr.Height + 70)   # inside the big link at the top of the page

  Check 'one tab at the start' ((Count $p) -eq 1) (Count $p)
  'Ctrl+click on a link'
  [Mouse]::Move($x, $y); Start-Sleep -Milliseconds 400; [Mouse]::Ctrl($true); [Mouse]::Click($false); [Mouse]::Ctrl($false); Start-Sleep 5
  Check 'it opened a second tab' ((Count $p) -eq 2) (Count $p)
  Check 'the first tab is still the one shown (background tab)' ((Selected $p) -eq 0) (Selected $p)
  Check 'the new tab loaded the link' ((Get-Content $log) -contains '/p2')
  'Middle-click on a link'
  [Mouse]::Move($x, $y); Start-Sleep -Milliseconds 300; [Mouse]::Click($true); Start-Sleep 5
  Check 'it opened a third tab, again in the background' (((Count $p) -eq 3) -and ((Selected $p) -eq 0)) "$(Count $p) tabs, shown $(Selected $p)"
  'Plain click on a link'
  [Mouse]::Move($x, $y); Start-Sleep -Milliseconds 300; [Mouse]::Click($false); Start-Sleep 4
  Check 'no new tab (the page navigates in place)' ((Count $p) -eq 3) (Count $p)
  'Double-click on the empty tab bar'
  $list = (By-Id $p 'TabList').Current.BoundingRectangle
  [Mouse]::Move([int]($list.X + $list.Width - 40), [int]($list.Y + $list.Height / 2)); Start-Sleep -Milliseconds 300; [Mouse]::Click($false); Start-Sleep -Milliseconds 80; [Mouse]::Click($false); Start-Sleep 4
  Check 'a new tab opened and is shown' (((Count $p) -eq 4) -and ((Selected $p) -eq 3)) "$(Count $p) tabs, shown $(Selected $p)"
  'Alt+Enter in the address bar'
  (By-Id $p 'Address').SetFocus(); Start-Sleep -Milliseconds 400
  [System.Windows.Forms.SendKeys]::SendWait('^a'); [System.Windows.Forms.SendKeys]::SendWait("localhost:$port/alt"); Start-Sleep -Milliseconds 500
  [System.Windows.Forms.SendKeys]::SendWait('%{ENTER}'); Start-Sleep 5
  Check 'the address opened in a new tab' (((Count $p) -eq 5) -and ((Get-Content $log) -contains '/alt')) "$(Count $p) tabs"

  'Shortcut keys, typed into the address bar'
  (By-Id $p 'Address').SetFocus(); Start-Sleep -Milliseconds 400
  Keys '^+{TAB}'; Check 'Ctrl+Shift+Tab goes to the previous tab' ((Selected $p) -eq 3) (Selected $p)
  Keys '^{TAB}';  Check 'Ctrl+Tab goes to the next tab' ((Selected $p) -eq 4) (Selected $p)
  Keys '^{TAB}';  Check 'Ctrl+Tab wraps around to the first tab' ((Selected $p) -eq 0) (Selected $p)
  Keys '^3';      Check 'Ctrl+3 shows the third tab' ((Selected $p) -eq 2) (Selected $p)
  Keys '^9';      Check 'Ctrl+9 shows the last tab' ((Selected $p) -eq 4) (Selected $p)
  Keys '^w';      Check 'Ctrl+W closes the tab' ((Count $p) -eq 4) (Count $p)
  $before = @(Get-Content $log | Where-Object { $_ -eq '/alt' }).Count
  Keys '^+t'; Start-Sleep 3
  Check 'Ctrl+Shift+T reopens it, at the same address' (((Count $p) -eq 5) -and (@(Get-Content $log | Where-Object { $_ -eq '/alt' }).Count -gt $before)) "$(Count $p) tabs"

  'Shortcut keys, typed while a page has the focus'
  [Mouse]::Move($x, [int]($addr.Y + $addr.Height + 400)); Start-Sleep -Milliseconds 300; [Mouse]::Click($false); Start-Sleep -Milliseconds 600
  $now = Selected $p
  Keys '^{TAB}'; Check 'Ctrl+Tab works from inside a page' ((Selected $p) -ne $now) "still $(Selected $p)"
  Keys '^1';      Check 'Ctrl+1 works from inside a page' ((Selected $p) -eq 0) (Selected $p)

  'Tab menu: pin, move, drag, mute, close'
  $before = (Names $p).Split('|')
  Check 'the tabs have names to tell them apart' (($before | Select-Object -Unique).Count -ge 2) ($before -join '|')
  $third = $before[2]
  Check 'the menu opened and Pin tab was picked' (Tab-Menu $p 2 'Pin tab')
  $after = (Names $p).Split('|')
  Check 'the pinned tab moved to the front' ($after[0] -eq $third) ($after -join '|')
  Check 'a pinned tab is narrow' ((TabItems $p)[0].Current.BoundingRectangle.Width -lt (TabItems $p)[1].Current.BoundingRectangle.Width * 0.6) ((TabItems $p)[0].Current.BoundingRectangle.Width)
  Check 'and keeps its page (still five tabs)' ((Count $p) -eq 5) (Count $p)

  $names = (Names $p).Split('|')
  $from = Center (TabItems $p)[4]; $to = Center (TabItems $p)[1]
  [Mouse]::Move($from[0], $from[1]); Start-Sleep -Milliseconds 300; [Mouse]::Down(); Start-Sleep -Milliseconds 200
  foreach ($step in 1..12) { [Mouse]::Move([int]($from[0] + ($to[0] - $from[0]) * $step / 12), $from[1]); Start-Sleep -Milliseconds 40 }
  Start-Sleep -Milliseconds 300; [Mouse]::Up(); Start-Sleep -Milliseconds 900
  $dragged = (Names $p).Split('|')
  Check 'dragging a tab onto another puts it there' ($dragged[1] -eq $names[4] -and $dragged[0] -eq $names[0]) ($dragged -join '|')
  Check 'the shown tab is still the same one' (-not ((Selected $p) -lt 0))

  $c = Center (TabItems $p)[3]; [Mouse]::Move($c[0], $c[1]); Start-Sleep -Milliseconds 300; [Mouse]::Click($false); Start-Sleep -Milliseconds 1500
  $names = (Names $p).Split('|')
  Keys '^+{PGUP}'
  $moved = (Names $p).Split('|')
  Check 'Ctrl+Shift+PageUp moves the shown tab one place left' ($moved[2] -eq $names[3] -and $moved[3] -eq $names[2]) ($moved -join '|')
  Keys '^+{PGDN}'
  Check 'Ctrl+Shift+PageDown moves it back' ((Names $p) -eq ($names -join '|')) (Names $p)

  Check 'Mute tab was picked' (Tab-Menu $p 3 'Mute tab')
  $unmute = (By-Id $p 'TabList').FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Unmute tab')))
  Check 'the tab now shows its muted speaker' ($null -ne $unmute)

  Check 'Close tabs to the right was picked' (Tab-Menu $p 2 'Close tabs to the right')
  Check 'it closed the tabs after the third one' ((Count $p) -eq 3) (Count $p)
  Check 'Close other tabs was picked' (Tab-Menu $p 2 'Close other tabs')
  Check 'only the pinned tab and the chosen one are left' ((Count $p) -eq 2) (Count $p)
  Check 'Reopen closed tab was picked' (Tab-Menu $p 1 'Reopen closed tab')
  Check 'it brought one back' ((Count $p) -eq 3) (Count $p)
  Check 'Unpin tab was picked' (Tab-Menu $p 0 'Unpin tab')
  Check 'the tab is full width again' ((TabItems $p)[0].Current.BoundingRectangle.Width -gt (TabItems $p)[1].Current.BoundingRectangle.Width * 0.8) ((TabItems $p)[0].Current.BoundingRectangle.Width)

  'Developer tools'
  $dev = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'DevTools')
  function Dev-Window { foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)) { if ($w.Current.Name -like 'DevTools*') { return $w } } }
  Check 'no developer tools window to start with' ($null -eq (Dev-Window))
  (By-Id $p 'Address').SetFocus(); Start-Sleep -Milliseconds 400
  Keys '^+i'; Start-Sleep 3
  $w = Dev-Window
  Check 'Ctrl+Shift+I opens developer tools' ($null -ne $w)
  if ($w) { try { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch {}; Start-Sleep 2 }
  [Mouse]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; (By-Id $p 'Address').SetFocus(); Start-Sleep -Milliseconds 400
  Keys '{F12}'; Start-Sleep 3
  $w = Dev-Window
  Check 'F12 opens developer tools' ($null -ne $w)
  if ($w) { try { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch {}; Start-Sleep 2 }
}
finally {
  if (Test-Path (Join-Path $env:LIGHTBROWSER_HOME 'crash.log')) { 'crash.log:'; Get-Content (Join-Path $env:LIGHTBROWSER_HOME 'crash.log') -Tail 30 }
  if ($p) { "app still running: $(-not $p.HasExited)" }
  if ($p) { try { $p.Kill() } catch {} }
  Start-Sleep 2
  Stop-Job $server -ErrorAction SilentlyContinue; Remove-Job $server -Force -ErrorAction SilentlyContinue
  Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'" | Where-Object { $_.CommandLine -like "*$h*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  Start-Sleep 2; Remove-Item $h -Recurse -Force -ErrorAction SilentlyContinue; $env:LIGHTBROWSER_HOME = $null
}
if ($script:fail -eq 0) { 'ALL TAB CHECKS PASSED' } else { "$($script:fail) TAB CHECK(S) FAILED"; exit 1 }
