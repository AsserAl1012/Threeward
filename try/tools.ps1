# What the Windows play-tests share: the real app, a Debug build, on a made-up vault in throwaway folders, driven
# through UI Automation and with the real mouse and keyboard. A test starts with:  . $PSScriptRoot\tools.ps1
$ErrorActionPreference = 'Stop'
$Root  = Split-Path $PSScriptRoot
$Exe   = (Get-ChildItem "$Root\src\PassVault.App\bin\Debug" -Recurse -Filter Threeward.exe)[0].FullName
$Out   = "$PSScriptRoot\out"
$Pc    = "$env:RUNNER_TEMP\play\pc"
$Stick = "$env:RUNNER_TEMP\play\stick"
$Pin   = '482917'
New-Item -ItemType Directory -Force $Out, $Pc, $Stick | Out-Null
$env:PASSVAULT_MACHINE = $Pc
$env:PASSVAULT_STICKS  = $Stick
$env:PASSVAULT_LICENCE_KEY = [IO.File]::ReadAllText("$PSScriptRoot\test-public-key.txt")

Add-Type -AssemblyName System.Drawing, System.Windows.Forms, PresentationFramework, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public class Pv {
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int ht, bool p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint x, uint y, int d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint f);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
}
"@
[Pv]::SetThreadDpiAwarenessContext([IntPtr]-4) | Out-Null
$A = [System.Windows.Automation.AutomationElement]
$Tree = [System.Windows.Automation.TreeScope]
$All = [System.Windows.Automation.Condition]::TrueCondition

function Say([string]$t) { Write-Host ("{0:HH:mm:ss}  {1}" -f (Get-Date), $t) }
function Windows-Of([int]$id) { @($A::RootElement.FindAll($Tree::Children, (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $id)))) }
function Shown($win) { @($win.FindAll($Tree::Descendants, $All) | Where-Object { -not $_.Current.IsOffscreen }) }
function Texts($win) { @(Shown $win | Where-Object { $_.Current.Name } | ForEach-Object { $_.Current.Name } | Select-Object -Unique) }
function Wait-Window([int]$id, [string]$text, [int]$ms = 30000) {
    for ($i = 0; $i -lt $ms; $i += 250) {
        foreach ($w in (Windows-Of $id)) {
            foreach ($d in @($w.FindAll($Tree::Descendants, (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window))))) {
                if ((Texts $d) -match [regex]::Escape($text)) { return $d }
            }
            if ((Texts $w) -match [regex]::Escape($text)) { return $w }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "No window with '$text'. Seen: " + ((Windows-Of $id | ForEach-Object { (Texts $_) -join ' | ' }) -join ' /// ')
}
function Named($win, [string]$name) {
    $hit = @(Shown $win | Where-Object { $_.Current.Name -eq $name })
    if (-not $hit) { throw "Nothing on screen named '$name'. On screen: " + ((Texts $win) -join ' | ') }
    $hit[0]
}
function Id($win, [string]$id) { $win.FindFirst($Tree::Descendants, (New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id))) }
function Click($win, [string]$name) { (Named $win $name).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 400 }
function Fill($box, [string]$value) { $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($value); Start-Sleep -Milliseconds 200 }
function Pick($win, [string]$name) {
    $row = @($win.FindAll($Tree::Descendants, (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem))) | Where-Object { $_.Current.Name -like "$name*" })[0]
    if (-not $row) { throw "No row '$name'" }
    $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400
}
# A picture of one window, with what covers it left out - and one of the screen, for menus and hints, which are windows of their own.
function Pic($win, [string]$name) {
    $h = [IntPtr]$win.Current.NativeWindowHandle; $r = New-Object Pv+R; [Pv]::GetWindowRect($h, [ref]$r) | Out-Null
    $b = New-Object System.Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc()
    [Pv]::PrintWindow($h, $dc, 2) | Out-Null; $g.ReleaseHdc($dc); $b.Save("$Out\$name.png"); $g.Dispose(); $b.Dispose()
}
function Screen([string]$name) {
    $s = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = New-Object System.Drawing.Bitmap $s.Width, $s.Height; $g = [System.Drawing.Graphics]::FromImage($b)
    $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Out\$name.png"); $g.Dispose(); $b.Dispose()
}
function Scheme([string]$value) { [IO.File]::WriteAllText("$Pc\config.toml", "[look]`nscheme = $value`n") }
function Start-App { $script:p = Start-Process $Exe -ArgumentList '--allow-screen-capture' -PassThru }
function Stop-App {
    if (-not $script:p -or $script:p.HasExited) { return }
    $script:p.CloseMainWindow() | Out-Null
    if (-not $script:p.WaitForExit(3000)) { $script:p.Kill(); $script:p.WaitForExit() }
}
function Unlock { $w = Wait-Window $script:p.Id 'Enter your PIN'; Fill (Id $w 'PinBox') $Pin; Wait-Window $script:p.Id 'Add credential' 60000 }
function Open-Vault([string]$name) {
    Start-App; $w = Wait-Window $script:p.Id 'Enter your PIN'; Pic $w "$name-unlock"
    $said = Id $w 'Message'; if ($said -and $said.Current.Name) { Say "  the first screen says: $($said.Current.Name)" }
    Unlock
}
$failed = @()
function Step([string]$name, [scriptblock]$do) {
    if ($env:ONLY -and -not ($env:ONLY.Split(';') | Where-Object { $name.StartsWith($_) })) { return }
    Say $name
    try { . $do } catch { Say "FAILED: $name - $_"; $script:failed += $name; Screen "failed-$($script:failed.Count)" } finally { Stop-App }
}

# ---- by hand ----
function Mouse([uint32]$f, [int]$d = 0) { [Pv]::mouse_event($f, 0, 0, $d, [UIntPtr]::Zero); Start-Sleep -Milliseconds 70 }
function Key([byte]$k) { [Pv]::keybd_event($k, 0, 0, [UIntPtr]::Zero); [Pv]::keybd_event($k, 0, 2, [UIntPtr]::Zero); Start-Sleep -Milliseconds 200 }
function To($el, [double]$fx = 0.5) { $r = $el.Current.BoundingRectangle; [Pv]::SetCursorPos([int]($r.X + $r.Width * $fx), [int]($r.Y + $r.Height / 2)) | Out-Null; Start-Sleep -Milliseconds 250 }
function Front($win) {   # a click on the title bar: Windows does not let a program in the background push a window forward
    $r = New-Object Pv+R; [Pv]::GetWindowRect([IntPtr]$win.Current.NativeWindowHandle, [ref]$r) | Out-Null
    [Pv]::SetCursorPos($r.L + 260, $r.T + 14) | Out-Null; Mouse 2; Mouse 4; Start-Sleep -Milliseconds 400
    $id = [uint32]0; [Pv]::GetWindowThreadProcessId([Pv]::GetForegroundWindow(), [ref]$id) | Out-Null; if ($id -ne $script:p.Id) { throw 'the app is not in front' }
}

function Set-Up {   # a new vault with twelve made-up things in it
Step 'set up a new vault' {
    Start-App; $w = Wait-Window $script:p.Id 'Set up this stick' 60000; Pic $w '00-first'
    Click $w 'Set up this stick'; Start-Sleep 2
    (Named $w 'I have written them down').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 300
    Click $w 'Continue'; Fill (Id $w 'NewPinBox') $Pin; Fill (Id $w 'NewPinAgainBox') $Pin; Click $w 'Finish setting up'
    $v = Wait-Window $script:p.Id 'Add credential' 60000
    foreach ($n in 1..12) {
        Click $v 'Add credential'; Fill (Id $v 'NameBox') ('Site {0:00}' -f $n); Fill (Id $v 'UsernameBox') "user$n"; Fill (Id $v 'PasswordBoxText') "pass-$n-word"
        Click $v 'Save'; Start-Sleep -Milliseconds 300
    }
    Pic $v '00-vault'
}
}
function Finish {
    Say $(if ($script:failed) { "$($script:failed.Count) FAILED: $($script:failed -join '; ')" } else { 'every step went through' })
    if ($script:failed) { exit 1 }
}
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
Say "Windows $([Environment]::OSVersion.Version), screen $($screen.Width) x $($screen.Height)"
