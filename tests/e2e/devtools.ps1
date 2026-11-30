# Checks docked developer tools: with "DockDevTools" on, F12 shows the tools under the page inside the window (no separate
# window), F12 again hides them; with it off, F12 opens the separate window. Uses the keyboard only (no mouse).
#
#   powershell -File tests\e2e\devtools.ps1 [-Exe path\to\LightBrowser.exe]
param([string]$Exe = (Join-Path $PSScriptRoot '..\..\bin\Debug\net8.0-windows\LightBrowser.exe'))
$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path $Exe).Path
$script:fail = 0
function Check($name, $ok, $detail = '') { if ($ok) { "  PASS  $name" } else { "  FAIL  $name  $detail"; $script:fail++ } }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public class Win { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }
"@
$UIA = [System.Windows.Automation.AutomationElement]
function By-Id($p, $id) { $UIA::FromHandle($p.MainWindowHandle).FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($UIA::AutomationIdProperty, $id))) }
function By-Name($p, $name) { $UIA::FromHandle($p.MainWindowHandle).FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($UIA::NameProperty, $name))) }
function Dev-Window { foreach ($w in $UIA::RootElement.FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)) { if ($w.Current.Name -like 'DevTools*') { return $w } } }

function Run-Case($dock) {
  $h = Join-Path $env:TEMP ('lb-dev-' + [guid]::NewGuid().ToString('N')); New-Item $h -ItemType Directory | Out-Null
  $port = Get-Random -Minimum 20000 -Maximum 40000
  $server = Start-Job -ArgumentList $port -ScriptBlock {
    param($port)
    $l = [System.Net.HttpListener]::new(); $l.Prefixes.Add("http://localhost:$port/"); $l.Start()
    while ($l.IsListening) { $ctx = $l.GetContext(); $b = [Text.Encoding]::UTF8.GetBytes('<html><head><title>dev page</title></head><body><h1 id="x">hello</h1></body></html>'); $ctx.Response.ContentType = 'text/html'; $ctx.Response.OutputStream.Write($b, 0, $b.Length); $ctx.Response.Close() }
  }
  Start-Sleep 1
  $env:LIGHTBROWSER_HOME = Join-Path $h 'home'; New-Item $env:LIGHTBROWSER_HOME -ItemType Directory | Out-Null
  ConvertTo-Json -InputObject @(@{ Id='tab000000001'; Name='T'; Color='#4F8EF7'; Group=''; Notes=''; HomeUrls=@("http://localhost:$port/"); OpenUrls=@(); IsDeleted=$false }) -Depth 5 | Set-Content (Join-Path $env:LIGHTBROWSER_HOME 'profiles.json') -Encoding utf8
  $d = if ($dock) { 'true' } else { 'false' }
  "{`"SidebarCollapsed`": false, `"SidebarSetByUser`": true, `"DesktopShortcutOffered`": true, `"Mode`": `"Balanced`", `"DockDevTools`": $d}" | Set-Content (Join-Path $env:LIGHTBROWSER_HOME 'settings.json')
  try {
    $p = Start-Process $Exe -PassThru; Start-Sleep 8
    $win = $UIA::FromHandle($p.MainWindowHandle).GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
    if ($win.Current.WindowVisualState -eq 'Minimized') { $win.SetWindowVisualState('Normal') }
    Start-Sleep 2
    (By-Id $p 'ProfileList').FindAll('Children', [System.Windows.Automation.Condition]::TrueCondition)[0].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep 9
    [Win]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    (By-Id $p 'Address').SetFocus(); Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait('{F12}'); Start-Sleep 6
    if ($dock) {
      Check 'F12 shows the tools inside the window' ($null -ne (By-Name $p 'Close developer tools'))
      Check 'no separate developer tools window' ($null -eq (Dev-Window))
      # The tools page is web content, so UI Automation cannot read it reliably; keep a picture to look at instead.
      Add-Type -AssemblyName System.Drawing
      $r = $UIA::FromHandle($p.MainWindowHandle).Current.BoundingRectangle
      $bmp = New-Object System.Drawing.Bitmap ([int]$r.Width), ([int]$r.Height)
      [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen([int]$r.X, [int]$r.Y, 0, 0, $bmp.Size)
      $shot = Join-Path $env:TEMP 'lb-devtools-docked.png'; $bmp.Save($shot); "  picture: $shot"
      [Win]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; (By-Id $p 'Address').SetFocus(); Start-Sleep -Milliseconds 400
      [System.Windows.Forms.SendKeys]::SendWait('{F12}'); Start-Sleep 2
      Check 'F12 again hides them' ($null -eq (By-Name $p 'Close developer tools'))
    } else {
      Check 'without the option F12 opens the separate window' ($null -ne (Dev-Window))
      Check 'and nothing is docked' ($null -eq (By-Name $p 'Close developer tools'))
      $w = Dev-Window; if ($w) { try { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch {} }
    }
    if (Test-Path (Join-Path $env:LIGHTBROWSER_HOME 'crash.log')) { 'crash.log:'; Get-Content (Join-Path $env:LIGHTBROWSER_HOME 'crash.log') -Tail 20 }
  }
  finally {
    if ($p) { try { $p.Kill() } catch {} }
    Start-Sleep 2
    Stop-Job $server -ErrorAction SilentlyContinue; Remove-Job $server -Force -ErrorAction SilentlyContinue
    Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'" | Where-Object { $_.CommandLine -like "*$h*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Start-Sleep 2; Remove-Item $h -Recurse -Force -ErrorAction SilentlyContinue; $env:LIGHTBROWSER_HOME = $null
  }
}

'Docked option on';  Run-Case $true
'Docked option off'; Run-Case $false
if ($script:fail -eq 0) { 'ALL DEVTOOLS CHECKS PASSED' } else { "$($script:fail) DEVTOOLS CHECK(S) FAILED"; exit 1 }
