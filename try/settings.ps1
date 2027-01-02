# The settings screen in the real Windows app: every card and switch, every way out, looks that come with the licence,
# text sizes, the keyboard, locking behind it, and files that are odd or cannot be written.
. $PSScriptRoot\tools.ps1
$File = "$Pc\config.toml"; $Away = "$env:RUNNER_TEMP\play\away"
$SelectionItem = [System.Windows.Automation.SelectionItemPattern]::Pattern; $Invoke = [System.Windows.Automation.InvokePattern]::Pattern; $Value = [System.Windows.Automation.ValuePattern]::Pattern
$Type = [System.Windows.Automation.ControlType]; $AWindow = New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, $Type::Window)
$Room = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea; Say "room for windows: $($Room.Width) x $($Room.Height)"
# the paper each look has, out of Look.cs
$Void = [ordered]@{ 'default' = '#0E0F12'; 'paper' = '#F3EDE1'; 'contrast' = '#000000'; 'midnight, comes with the licence' = '#0B1020'; 'forest, comes with the licence' = '#0A1A12'; 'rose, comes with the licence' = '#1C0D17'
    'ocean, comes with the licence' = '#07161A'; 'lavender, comes with the licence' = '#EFECF8'; 'sand, comes with the licence' = '#F0DCC5'; 'ember, comes with the licence' = '#1B0F08'; 'mono, comes with the licence' = '#111111'; 'your own, comes with the licence' = '#0F1D1B' }

# Says it, and remembers it when it is not what it should be. The step goes on.
function Must([string]$what, $is, $wanted) { if ("$is" -ceq "$wanted") { Say "  $what`: $is" } else { Say "  WRONG  $what is '$is', not '$wanted'"; $script:failed += $what; Screen "failed-$($script:failed.Count)" } }
function Must-Say($win, [string]$text) { $all = (Texts $win) -join ' | '; if ($all.Contains($text)) { Say "  it says: $text" } else { Must 'what it says' $all "... $text ..." } }
function Conf { if (Test-Path $File) { [IO.File]::ReadAllText($File) } else { '(no file)' } }
function Put-Conf([string]$text) { if (Test-Path $File) { Remove-Item -Force $File }; if ($text) { [IO.File]::WriteAllText($File, $text) } }
function Licence([bool]$there) { if ($there) { Copy-Item -Force "$PSScriptRoot\test-licence.txt" "$Pc\licence.txt" } elseif (Test-Path "$Pc\licence.txt") { Remove-Item "$Pc\licence.txt" } }
function In-File { $t = Conf; (@('scheme', 'font_size', 'list_side', 'rows', 'band') | ForEach-Object { if ($t -match "(?m)^$_ = ([^\r\n]*)") { $Matches[1] } else { '-' } }) -join ' ' }
function Over([string]$text) {   # the window that says this and has no other window in it that does: the licence window is a child of the settings window
    for ($i = 0; $i -lt 60; $i++) {
        $hit = @(Windows-Of $script:p.Id | ForEach-Object { $_; $_.FindAll($Tree::Descendants, $AWindow) } | Where-Object { (Texts $_) -match [regex]::Escape($text) })
        if ($hit) { return $hit[-1] }
        Start-Sleep -Milliseconds 250
    }
    throw "No window with '$text'"
}
function Open-Windows { @(Windows-Of $script:p.Id | ForEach-Object { $_; $_.FindAll($Tree::Descendants, $AWindow) } | ForEach-Object { $_.Current.NativeWindowHandle } | Select-Object -Unique).Count }
function Only-One([string]$what) { for ($i = 0; $i -lt 40 -and (Open-Windows) -ne 1; $i++) { Start-Sleep -Milliseconds 100 }; Must "windows of the app $what" (Open-Windows) 1 }
function Gear($v) { (Id $v 'SettingsButton').GetCurrentPattern($Invoke).Invoke(); Over 'Back to default' }   # by its id: a hint has the same name
function On($s, [string]$name) { (Named $s $name).GetCurrentPattern($SelectionItem).Select(); Start-Sleep -Milliseconds 200 }
function Text-In($win, [string]$id) { (Id $win $id).GetCurrentPattern($Value).Current.Value }
function Picks($s) { (@(Shown $s | Where-Object { $_.Current.ControlType -eq $Type::RadioButton -and $_.GetCurrentPattern($SelectionItem).Current.IsSelected } | ForEach-Object { $_.Current.Name -replace ', comes with the licence' -replace 'List of credentials', 'list' -replace 'Status bar', 'bar' } | Where-Object { $_ -notmatch '^(Movement|While unlocking): ' }) + "size $((Id $s 'SizeText').Current.Name)") -join '; ' }
function Size-To($s, [int]$to) {
    $now = [int](Id $s 'SizeText').Current.Name; if ($now -eq $to) { return }
    $b = (Named $s "Text size ${now}: $(if ($now -lt $to) { 'bigger' } else { 'smaller' })").GetCurrentPattern($Invoke)
    foreach ($i in 1..[Math]::Abs($to - $now)) { $b.Invoke(); Start-Sleep -Milliseconds 50 }; Start-Sleep -Milliseconds 300
}
function Rect($win) { $r = New-Object Pv+R; [Pv]::GetWindowRect([IntPtr]$win.Current.NativeWindowHandle, [ref]$r) | Out-Null; $r }
function Dot($win, [string]$pic, $x, $y) { $b = New-Object System.Drawing.Bitmap "$Out\$pic.png"; $c = $b.GetPixel([int]$x, [int]$y); $b.Dispose(); '#{0:X2}{1:X2}{2:X2}' -f $c.R, $c.G, $c.B }
function Tried($s, [string]$pic) { $r = Rect $s; $at = (Id $s 'Preview').Current.BoundingRectangle; Dot $s $pic ($at.X - $r.L + 24) ($at.Y - $r.T + 5) }   # the paper of the preview
function Paper($win, [string]$pic) { $r = Rect $win; Dot $win $pic 14 (($r.B - $r.T) / 2) }      # the paper of a window, near its left edge
function State($v) { $row = @((Id $v 'EntryList').GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection() | ForEach-Object { $_.Current.Name })[0]; "search '$(Text-In $v 'SearchBox')', lit '$row', open '$(Text-In $v 'NameBox')', $((Id $v 'CrestAtTheEnd').Current.Name)" }
function Ready($v, [string]$search, [string]$name) { Fill (Id $v 'SearchBox') $search; Pick $v $name; State $v }
function Save-It($s, [string]$wanted) { Click $s 'Save'; Start-Sleep -Milliseconds 600; Must 'config.toml' (In-File) $wanted }
function Fits($win, [string]$what) {   # every button, box and line of text inside its window, and the window inside the screen. What scrolls is left out.
    $r = Rect $win; $over = @(); $scrolls = @('EntryList', 'DetailsPane' | ForEach-Object { Id $win $_ } | Where-Object { $_ } | ForEach-Object { $_.Current.BoundingRectangle })
    foreach ($e in (Shown $win)) {
        $b = $e.Current.BoundingRectangle; $in = @($scrolls | Where-Object { $b.Left -ge $_.Left - 1 -and $b.Right -le $_.Right + 1 -and $b.Top -ge $_.Top - 1 })
        if (-not $in -and $e.Current.ControlType -in $Type::Button, $Type::RadioButton, $Type::Edit, $Type::Slider, $Type::Text -and ($b.Left -lt $r.L -or $b.Top -lt $r.T -or $b.Right -gt $r.Rt -or $b.Bottom -gt $r.B)) { $over += "$($e.Current.Name) [$($e.Current.AutomationId)]" }
    }
    Say "  $what is $($r.Rt - $r.L) x $($r.B - $r.T) at $($r.L),$($r.T)"
    Must "what sticks out of $what" ($over -join ', ') ''
    Must "$what inside the screen" ($r.L -ge -8 -and $r.T -ge -8 -and $r.Rt -le $Room.Right + 8 -and $r.B -le $Room.Bottom + 8) $true
}
function Left($v) { (Texts $v | Where-Object { $_ -match 'locks in' }) -join ' | ' }
function Focus-Name { [System.Windows.Automation.AutomationElement]::FocusedElement.Current.Name }
function X($win) { [Pv]::PostMessage([IntPtr]$win.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null; Start-Sleep -Milliseconds 700 }
function Crashes($since) { @(Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = $since; ProviderName = '.NET Runtime', 'Application Error' } -ErrorAction SilentlyContinue | ForEach-Object { $_.Message.Substring(0, [Math]::Min(500, $_.Message.Length)) }) }
$Began = Get-Date

Set-Up
$notes = "# Notes of $([char]0xC5)se, $([char]0x445)$([char]0x43B)$([char]0x435)$([char]0x431)`r`n[clipboard]`r`nclear_after_seconds = 15   # mine`r`n`r`n[look]`r`n# colours`r`nscheme = `"default`"   # was paper`r`n`r`n`r`n"

Step 'every card and switch, and the preview follows' {
    $v = Open-Vault 'a'; Front $v; $was = Ready $v 'site' 'Site 05'; Say "  $was"; Pic $v 'a-vault'
    $s = Gear $v; Pic $s 'a-settings'; Must 'as it opens' (Picks $s) 'Colours: default; list: left; bar: bottom; Rows: roomy; size 13'; Must 'the keyboard is on' (Focus-Name) 'Colours: default'; Fits $s 'the settings window'
    foreach ($c in $Void.Keys) { On $s "Colours: $c"; $n = "a-card-$(($c -split ',')[0] -replace ' ')"; Pic $s $n; Must "paper of the preview with $(($c -split ',')[0])" (Tried $s $n) $Void[$c] }
    On $s 'Colours: default'
    foreach ($c in 'List of credentials: right', 'Status bar: top', 'Rows: compact') { On $s $c; Pic $s "a-$(($c -split ': ')[1])" }
    Size-To $s 16; Pic $s 'a-16'; Must 'all of it together' (Picks $s) 'Colours: default; list: right; bar: top; Rows: compact; size 16'
    Must 'config.toml' (Conf) '(no file)'; $p2 = 'a-behind'; Pic $v $p2; Must 'paper of the vault window behind it' (Paper $v $p2) $Void['default']
    Click $s 'Cancel'; Only-One 'after Cancel'; Must 'config.toml' (Conf) '(no file)'; Must 'the vault' (State $v) $was
    $s = Gear $v; Must 'opened again' (Picks $s) 'Colours: default; list: left; bar: bottom; Rows: roomy; size 13'; On $s 'Colours: paper'; Front $s; Key 0x1B; Only-One 'after Escape'; Must 'config.toml' (Conf) '(no file)'
    $s = Gear $v; On $s 'Rows: compact'; On $s 'Colours: your own, comes with the licence'; Front $s; To (Id $s 'OwnBox'); Mouse 2; Mouse 4; Must 'the keyboard is on' (Focus-Name) 'Your own colour, written like #2FA37C'; Key 0x0D; Must 'windows after Enter in the colour box' (Open-Windows) 2; Key 0x1B; Only-One 'after Escape in the colour box'; Must 'config.toml' (Conf) '(no file)'
    $s = Gear $v; On $s 'List of credentials: right'; X $s; Only-One 'after the X'; Must 'config.toml' (Conf) '(no file)'; Must 'the vault' (State $v) $was
    Front $v; To (Named $v 'Lock'); Start-Sleep -Milliseconds 600; Screen 'a-bar-1'; To (Named $v 'Free version'); Start-Sleep -Milliseconds 600; Screen 'a-bar-2-mouse-on-free-version'; To (Named $v 'Settings'); Start-Sleep -Milliseconds 1500; Screen 'a-bar-3-mouse-on-the-gear'
}
Step 'Save something free, with notes in the file; then Back to default' {
    Put-Conf $notes; $v = Open-Vault 'b'; Front $v; $was = Ready $v 'site' 'Site 07'; $s = Gear $v
    On $s 'Colours: paper'; On $s 'List of credentials: right'; On $s 'Status bar: top'; On $s 'Rows: compact'; Size-To $s 14; Pic $s 'b-picked'
    Save-It $s '"paper"     # was paper 14 "right" "compact" "top"'; Only-One 'after Save'; Pic $v 'b-saved'; Must 'the vault' (State $v) $was; Must 'the keyboard is on' (Focus-Name) 'Settings'; Must 'paper of the vault window' (Paper $v 'b-saved') $Void['paper']; Say ("  the file: " + ((Conf) -replace "`r`n", ' <CRLF> '))
    Must 'the notes' ((Conf) -match [regex]::Escape("# Notes of $([char]0xC5)se, $([char]0x445)$([char]0x43B)$([char]0x435)$([char]0x431)`r`n[clipboard]`r`nclear_after_seconds = 15   # mine`r`n`r`n[look]`r`n") -and (Conf).EndsWith("`r`n`r`n`r`n")) $true
    $s = Gear $v; Pic $s 'sheet-paper'; Must 'opened again' (Picks $s) 'Colours: paper; list: right; bar: top; Rows: compact; size 14'; Fits $s 'the settings window in paper'
    Click $s 'Back to default'; Must 'after Back to default' (Picks $s) 'Colours: default; list: left; bar: bottom; Rows: roomy; size 13'; Must 'config.toml' (In-File) '"paper"     # was paper 14 "right" "compact" "top"'; Pic $s 'b-back-to-default'
    Save-It $s '"default"   # was paper 13 "left" "roomy" "bottom"'; Only-One 'after Save'; Pic $v 'b-default-again'; Must 'the vault' (State $v) $was; Must 'paper of the vault window' (Paper $v 'b-default-again') $Void['default']
    $s = Gear $v; Pic $s 'sheet-default'; Click $s 'Cancel'
}
Step 'an edit that is not saved, and then the gear' {
    Put-Conf ''; $v = Open-Vault 'c'; Pick $v 'Site 04'; Fill (Id $v 'NotesBox') 'half a note'; (Id $v 'SettingsButton').GetCurrentPattern($Invoke).Invoke(); Start-Sleep -Milliseconds 700; Must 'windows, with an edit not saved' (Open-Windows) 1; Pic $v 'c-asks'; Must-Say $v 'Discard'
    Click $v 'Discard'; $s = Over 'Back to default'; Must 'the notes behind it' (Text-In $v 'NotesBox') ''; On $s 'Rows: compact'; Save-It $s '"default" 13 "left" "compact" "bottom"'; Must 'the notes after Save' (Text-In $v 'NotesBox') ''
    Fill (Id $v 'NotesBox') 'a whole note'; (Id $v 'SettingsButton').GetCurrentPattern($Invoke).Invoke(); Start-Sleep -Milliseconds 700; (@(Shown $v | Where-Object { $_.Current.Name -eq 'Save' -and $_.Current.ControlType -eq $Type::Button })[-1]).GetCurrentPattern($Invoke).Invoke(); $s = Over 'Back to default'; Must 'the notes behind it' (Text-In $v 'NotesBox') 'a whole note'; Click $s 'Cancel'
}
Step 'a look that comes with the licence, without one, and then with one' {
    Licence $false; Put-Conf "[look]`nscheme = `"paper`"`n"; $before = Conf; $v = Open-Vault 'd'; $was = Ready $v 'site 0' 'Site 03'; $s = Gear $v
    On $s 'Colours: midnight, comes with the licence'; On $s 'List of credentials: right'; On $s 'Rows: compact'; Size-To $s 15; $picked = Picks $s
    Click $s 'Save'; $l = Over 'Already have a licence'; Pic $l 'd-licence-window'; Must-Say $l 'Nothing is saved yet: you need the licence for "midnight".'; Must 'config.toml' (Conf) $before; Fits $l 'the licence window'
    Click $l 'Close'; Start-Sleep -Milliseconds 500; Must 'still open' (Open-Windows) 2; Must-Say $s 'Nothing was saved: you need the licence for "midnight".'; Must 'still picked' (Picks $s) $picked; Must 'config.toml' (Conf) $before; Pic $s 'd-nothing-saved'; Fits $s 'the settings window with its message'
    Click $s 'Save'; $l = Over 'Already have a licence'; Fill (Id $l 'PasteBox') 'hello'; Click $l 'Use this licence'; Pic $l 'd-wrong-paste'
    Fill (Id $l 'PasteBox') ([IO.File]::ReadAllText("$PSScriptRoot\test-licence.txt")); Click $l 'Use this licence'; Pic $l 'd-licence-added'; Must-Say $l 'Close this, and your settings are saved.'; Must 'config.toml' (Conf) $before
    Click $l 'Close'; Start-Sleep -Milliseconds 800; Only-One 'after the licence'; Must 'config.toml' (In-File) '"midnight" 15 "right" "compact" "bottom"'; Pic $v 'd-saved'; Must 'the vault' (State $v) $was; Must 'paper of the vault window' (Paper $v 'd-saved') $Void['midnight, comes with the licence']; Must-Say $v 'Play Tester'
    $s = Gear $v; Must 'opened again' (Picks $s) $picked; Click $s 'Back to default'; On $s 'Colours: midnight, comes with the licence'; Save-It $s '"midnight" 13 "left" "roomy" "bottom"'; $s = Gear $v; Pic $s 'sheet-midnight'; Click $s 'Cancel'
}
Step 'your own colour, by the box and by the rainbow' {
    Licence $true; Put-Conf ''; $v = Open-Vault 'e'; $was = Ready $v '' 'Site 02'; $s = Gear $v; On $s 'Colours: your own, comes with the licence'; Must 'the box' (Text-In $s 'OwnBox') '#2FA37C'
    Fill (Id $s 'OwnBox') '#C2456B'; On $s 'Your own colour: light window'; Pic $s 'e-typed'; Must 'paper of the preview' (Tried $s 'e-typed') '#F7EAEC'; Say "  the slider is at $((Id $s 'Hue').GetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern).Current.Value)"
    Save-It $s '"light #C2456B" 13 "left" "roomy" "bottom"'; Pic $v 'e-saved'; Must 'the vault' (State $v) $was; Must 'paper of the vault window' (Paper $v 'e-saved') '#F7EAEC'
    $s = Gear $v; Pic $s 'sheet-own'; Must 'opened again' (Picks $s) 'Colours: your own; Your own colour: light window; list: left; bar: bottom; Rows: roomy; size 13'; Must 'the box' (Text-In $s 'OwnBox') '#C2456B'
    foreach ($bad in 'zebra', '', '#12345', '#GGGGGG') { Fill (Id $s 'OwnBox') $bad; Click $s 'Save'; Start-Sleep -Milliseconds 300; Must "windows after '$bad'" (Open-Windows) 2; Must-Say $s 'Nothing was saved: that is not a colour.'; Must 'config.toml' (In-File) '"light #C2456B" 13 "left" "roomy" "bottom"' }; Pic $s 'e-not-a-colour'
    Front $s; $h = Id $s 'Hue'; To $h 0.2; Mouse 2; $a1 = Text-In $s 'OwnBox'; Pic $s 'e-rainbow-pressed'; $seen = foreach ($f in 0.3, 0.4, 0.5, 0.6, 0.7) { To $h $f; Text-In $s 'OwnBox' }; Mouse 4; Say "  pressed at a fifth: $a1, then dragged: $($seen -join ', ')"; Must 'colours on the way' (@($a1) + $seen | Select-Object -Unique).Count 6
    Pic $s 'e-rainbow-dragged'; To $h 0.1; $still = Text-In $s 'OwnBox'; Must 'let go, and the mouse goes on' $still $seen[-1]
    $h.SetFocus(); Key 0x27; $r1 = Text-In $s 'OwnBox'; Key 0x27; $r2 = Text-In $s 'OwnBox'; Key 0x25; Must 'arrow right twice and left once' (Text-In $s 'OwnBox') $r1; Say "  $still -> $r1 -> $r2"
    On $s 'Your own colour: dark window'; $last = Text-In $s 'OwnBox'; Save-It $s "`"$last`" 13 `"left`" `"roomy`" `"bottom`""; Pic $v 'e-saved-dark'; $s = Gear $v; Must 'the box' (Text-In $s 'OwnBox') $last; Must 'opened again' (Picks $s) 'Colours: your own; Your own colour: dark window; list: left; bar: bottom; Rows: roomy; size 13'; Pic $s 'e-dark-again'
}
Step 'text size 9, 20 and 32 on this small screen, the list on the right and the band at the top' {
    Put-Conf ''; $v = Open-Vault 'f'; $was = Ready $v 'site' 'Site 06'; Pic $v 'f-13'
    foreach ($n in 9, 20, 32) {
        $s = Gear $v; Size-To $s $n; Pic $s "f-$n-picked"; Save-It $s "`"default`" $n `"left`" `"roomy`" `"bottom`""; Must 'the vault' (State $v) $was; Pic $v "f-$n-vault"; Fits $v "the vault window at $n"
        $s = Gear $v; Pic $s "f-$n-settings"; Fits $s "the settings window at $n"; Say ('  ' + ((Texts $s | Where-Object { $_ -match 'big' }) -join ' | '))
        On $s 'Colours: your own, comes with the licence'; Pic $s "f-$n-own"; Fits $s "the settings window at $n with your own colour"; Click $s 'Cancel'
    }
    Screen 'f-32-screen'; $s = Gear $v; On $s 'List of credentials: right'; On $s 'Status bar: top'; On $s 'Rows: compact'; Size-To $s 20; Save-It $s '"default" 20 "right" "compact" "top"'; Pic $v 'f-20-right-top-compact'; Fits $v 'the vault window at 20, turned round'; Must 'the vault' (State $v) $was
    $s = Gear $v; Pic $s 'f-20-turned-settings'; Click $s 'Back to default'; Save-It $s '"default" 13 "left" "roomy" "bottom"'; Pic $v 'f-13-again'; Fits $v 'the vault window at 13 again'
}
Step 'the licence window over the settings at 32, and a message at 32' {
    Licence $false; Put-Conf "[look]`nfont_size = 32`n"; $v = Open-Vault 'g'; $s = Gear $v; On $s 'Colours: ocean, comes with the licence'; Click $s 'Save'; $l = Over 'Already have a licence'; Pic $l 'g-licence-32'; Fits $l 'the licence window at 32'; Click $l 'Close'; Start-Sleep -Milliseconds 400; Pic $s 'g-message-32'; Fits $s 'the settings window at 32 with its message'
    On $s 'Colours: your own, comes with the licence'; Fill (Id $s 'OwnBox') 'x'; Click $s 'Save'; Start-Sleep -Milliseconds 300; Pic $s 'g-own-and-message-32'; Fits $s 'the settings window at 32 with your own colour and a message'
}
Step 'the keyboard alone' {
    Licence $true; Put-Conf ''; $v = Open-Vault 'h'; Front $v; $s = Gear $v; Front $s; Must 'the keyboard is on' (Focus-Name) 'Colours: default'; Key 0x27; Must 'arrow right' (Focus-Name) 'Colours: paper'; Must 'picked' (Picks $s) 'Colours: paper; list: left; bar: bottom; Rows: roomy; size 13'; Pic $s 'h-ring-card'
    Key 0x28; Must 'arrow down' (Focus-Name) 'Colours: rose, comes with the licence'; Key 0x26; Must 'arrow up' (Focus-Name) 'Colours: paper'
    $seen = foreach ($i in 1..11) { Key 9; Focus-Name; if ($i -eq 1) { Key 0x27; Pic $s 'h-ring-switch' } }; Say "  Tab after Tab: $($seen -join ' | ')"
    Must 'Tab after Tab' ($seen -join ' | ') 'List of credentials: left | Status bar: bottom | Rows: roomy | Text size 13: smaller | Text size 13: bigger | Movement: as in the Windows settings | While unlocking: Default | Back to default | Cancel | Save | Colours: paper'
    Must 'picked with the arrow' (Picks $s) 'Colours: paper; list: right; bar: bottom; Rows: roomy; size 13'; foreach ($i in 1..10) { Key 9 }; Must 'the keyboard is on' (Focus-Name) 'Save'; Key 0x20; Start-Sleep -Milliseconds 700; Only-One 'after the space bar on Save'; Must 'config.toml' (In-File) '"paper" 13 "right" "roomy" "bottom"'; Must 'the keyboard is on' (Focus-Name) 'Settings'
}
Step 'a config.toml that is read-only, and one that another program has open' {
    Licence $false; Put-Conf "[look]`nscheme = `"default`"`n"; $before = Conf; Set-ItemProperty $File IsReadOnly $true; $v = Open-Vault 'i'; $s = Gear $v; On $s 'Colours: paper'; On $s 'Rows: compact'; $picked = Picks $s
    Click $s 'Save'; Start-Sleep -Milliseconds 500; Must 'windows' (Open-Windows) 2; Must-Say $s 'Nothing was saved: Windows would not let Threeward write config.toml.'; Must 'still picked' (Picks $s) $picked; Must 'config.toml' (Conf) $before; Pic $s 'i-read-only'; Fits $s 'the settings window with that message'
    On $s 'Colours: sand, comes with the licence'; Click $s 'Save'; $l = Over 'Already have a licence'; Fill (Id $l 'PasteBox') ([IO.File]::ReadAllText("$PSScriptRoot\test-licence.txt")); Click $l 'Use this licence'; Click $l 'Close'; Start-Sleep -Milliseconds 500; Must 'windows, with a licence and a read-only file' (Open-Windows) 2; Must-Say $s 'Nothing was saved: Windows would not let Threeward write config.toml.'; Must 'config.toml' (Conf) $before
    Click $s 'Cancel'; Only-One 'after Cancel'; Must-Say $v 'Play Tester'; Say "  read-only still: $((Get-ItemProperty $File).IsReadOnly)"; Set-ItemProperty $File IsReadOnly $false
    $s = Gear $v; On $s 'Rows: compact'; $held = [IO.File]::Open($File, 'Open', 'Read', 'Read'); Click $s 'Save'; Start-Sleep -Milliseconds 700; Must 'windows, with the file held open' (Open-Windows) 2; Must-Say $s 'Nothing was saved: Windows would not let Threeward write config.toml.'; $held.Dispose(); Must 'config.toml' (Conf) $before; Say "  in the folder: $((Get-ChildItem $Pc).Name -join ', ')"
    Save-It $s '"default" 13 "left" "compact" "bottom"'; Say "  in the folder: $((Get-ChildItem $Pc).Name -join ', ')"; Say ("  the file: " + ((Conf) -replace "`n", ' <LF> '))
}
Step 'a colour with a blank behind it in the file, and other odd files' {
    Licence $true
    foreach ($odd in "scheme = `"light #C2456B `"", "scheme = `"light `t#C2456B`"", "scheme = `" paper`"", "scheme = `"light  #C2456B`"", "scheme = `"zebra`"`nfont_size = 400`nlist_side = `"up`"", "scheme = `"light #c2456b`"") {
        Say "  --- $($odd -replace "`t", '<TAB>' -replace "`n", ' / ')"; Put-Conf "[look]`n$odd`n"; Start-App; $w = Wait-Window $script:p.Id 'Enter your PIN'; Say "  the first screen says: $((Id $w 'Message').Current.Name)"; $v = Unlock; $s = Gear $v; Say "  $(Picks $s)$(if (Id $s 'OwnBox') { '; box ' + (Text-In $s 'OwnBox') })"
        Click $s 'Save'; Start-Sleep -Milliseconds 700; Only-One 'after Save'; Say "  the file after Save: $((Conf) -replace "`t", '<TAB>' -replace "`n", ' / ')"; Stop-App
    }
}
Step 'colours that wait for a licence, a licence added with the button, and then only the rows' {
    Licence $false; Put-Conf "[look]`nscheme = `"midnight`"`n"; $v = Open-Vault 'k'; Pic $v 'k-waiting'; Must 'paper of the vault window' (Paper $v 'k-waiting') $Void['default']; $s = Gear $v; Must 'without a licence' (Picks $s) 'Colours: default; list: left; bar: bottom; Rows: roomy; size 13'; Click $s 'Cancel'
    Click $v 'Free version'; $l = Over 'Already have a licence'; Fill (Id $l 'PasteBox') ([IO.File]::ReadAllText("$PSScriptRoot\test-licence.txt")); Click $l 'Use this licence'; Must-Say $l 'The look in your config.toml appears the next time Threeward starts.'; Pic $l 'k-licence'; Click $l 'Close'
    $s = Gear $v; Must 'with a licence' (Picks $s) 'Colours: midnight; list: left; bar: bottom; Rows: roomy; size 13'; Pic $s 'k-settings'; On $s 'Rows: compact'; Save-It $s '"midnight" 13 "left" "compact" "bottom"'; Pic $v 'k-saved'; Must 'paper of the vault window' (Paper $v 'k-saved') $Void['midnight, comes with the licence']
    Stop-App; Licence $false; Put-Conf "[look]`nscheme = `"light #C2456B`"`n"; $v = Open-Vault 'k2'; Licence $true; $s = Gear $v; Must 'an own colour that waited' (Picks $s) 'Colours: your own; Your own colour: light window; list: left; bar: bottom; Rows: roomy; size 13'; Save-It $s '"light #C2456B" 13 "left" "roomy" "bottom"'
}
Step 'a long name on the licence' {
    $env:PASSVAULT_LICENCE_KEY = [IO.File]::ReadAllText("$PSScriptRoot\long-public-key.txt"); Copy-Item -Force "$PSScriptRoot\long-licence.txt" "$Pc\licence.txt"; Put-Conf ''
    try {
        $v = Open-Vault 'l'; Pic $v 'l-long-name'; $r = Rect $v; [Pv]::MoveWindow([IntPtr]$v.Current.NativeWindowHandle, 40, 40, 820, 520, $true) | Out-Null; Start-Sleep -Milliseconds 500; Pic $v 'l-long-name-smallest'; Fits $v 'the smallest vault window'
        $lb = (Id $v 'LicenceButton').Current.BoundingRectangle; $q = (Id $v 'SearchBox').Current.BoundingRectangle; Say "  the button is $($lb.Width) wide, the search box $($q.Width)"; Front $v; To (Id $v 'LicenceButton'); Start-Sleep -Milliseconds 1200; Screen 'l-long-name-mouse-on-it'
        $s = Gear $v; Size-To $s 20; Click $s 'Save'; Start-Sleep -Milliseconds 600; Pic $v 'l-long-name-20'; Fits $v 'the vault window at 20 with a long name'
    } finally { $env:PASSVAULT_LICENCE_KEY = [IO.File]::ReadAllText("$PSScriptRoot\test-public-key.txt"); Licence $false }
}
Step 'a window past the edge of the first screen, as on a second one' {
    Put-Conf ''; $v = Open-Vault 'm'; [Pv]::MoveWindow([IntPtr]$v.Current.NativeWindowHandle, 1100, 60, 830, 540, $true) | Out-Null; Start-Sleep -Milliseconds 500; $s = Gear $v; $r = Rect $s; Say "  the settings window opens at $($r.L),$($r.T)"; Size-To $s 16; Click $s 'Save'; Start-Sleep -Milliseconds 800; $r = Rect $v; Say "  the vault window is $($r.Rt - $r.L) x $($r.B - $r.T) at $($r.L),$($r.T)"; Must 'its left edge' $r.L 1100
}
Step 'the stick goes while the settings are open, and again with the licence window over them' {
    Licence $false; Put-Conf "[look]`nscheme = `"paper`"`n"; $before = Conf; $v = Open-Vault 'n'; $s = Gear $v; On $s 'Rows: compact'; Move-Item $Stick $Away
    $w = Wait-Window $script:p.Id 'your stick was taken out' 8000; Only-One 'after the lock'; Pic $w 'n-locked'; Must 'config.toml' (Conf) $before; Move-Item $Away $Stick; $v = Unlock; $s = Gear $v; Must 'opened again' (Picks $s) 'Colours: paper; list: left; bar: bottom; Rows: roomy; size 13'
    On $s 'Colours: midnight, comes with the licence'; Click $s 'Save'; $l = Over 'Already have a licence'; Move-Item $Stick $Away; $w = Wait-Window $script:p.Id 'your stick was taken out' 8000; Only-One 'after the lock'; Pic $w 'n-locked-with-the-licence-window'; Must 'config.toml' (Conf) $before; Must 'still running' $script:p.HasExited $false
    Move-Item $Away $Stick; $v = Unlock; $s = Gear $v; On $s 'Rows: compact'; Save-It $s '"paper" 13 "left" "compact" "bottom"'; Pic $v 'n-and-on-we-go'; Click $v 'Lock'; $w = Wait-Window $script:p.Id 'Enter your PIN'; Pic $w 'n-unlock-in-paper'
}
if (Test-Path $Away) { Move-Item $Away $Stick }
Step 'what WPF puts round a list when Windows has no visual styles' {
    powershell -NoProfile -Sta -Command "Add-Type -AssemblyName PresentationFramework, PresentationFramework.Classic; [void][System.IO.Packaging.PackUriHelper]::UriSchemePack; `$d = [System.Windows.Application]::LoadComponent((New-Object Uri '/PresentationFramework.Classic, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35;component/themes/classic.xaml', 'Relative')); `$l = New-Object System.Windows.Controls.ListBox; `$l.Style = `$d[[System.Windows.Controls.ListBox]]; [void]`$l.ApplyTemplate(); `$o = [System.Windows.Media.VisualTreeHelper]::GetChild(`$l, 0); `$o.GetType().FullName + ' is a Border: ' + (`$o -is [System.Windows.Controls.Border]) + ', is a Decorator: ' + (`$o -is [System.Windows.Controls.Decorator]) + ', in it: ' + `$o.Child.GetType().Name" | ForEach-Object { Say "  $_" }
}
Step 'a maximised window, one scrolled to the end, and one with a file in another encoding' {
    Licence $false; [IO.File]::WriteAllText($File, "# Notes of $([char]0xC5)se`r`n[look]`r`nscheme = `"default`"`r`n", [Text.Encoding]::Unicode); $v = Open-Vault 'q'; Fill (Id $v 'SearchBox') 'site'; Pick $v 'Site 01'; Front $v; @($v.FindAll($Tree::Descendants, $All) | Where-Object { $_.Current.Name -eq 'Site 01, user1' })[0].SetFocus(); Key 0x23; $was = State $v; Say "  End was pressed: $was"; $h = [IntPtr]$v.Current.NativeWindowHandle; [Pv]::PostMessage($h, 0x112, [IntPtr]0xF030, [IntPtr]::Zero) | Out-Null; Start-Sleep -Milliseconds 700; $big = Rect $v; Pic $v 'q-big'
    $s = Gear $v; On $s 'Colours: paper'; On $s 'Rows: compact'; Size-To $s 20; Save-It $s '"paper" 20 "left" "compact" "bottom"'; $now = Rect $v; Must 'still as big' "$($now.L),$($now.T) $($now.Rt),$($now.B)" "$($big.L),$($big.T) $($big.Rt),$($big.B)"; Must 'the vault' (State $v) $was; Pic $v 'q-big-saved'
    $raw = [IO.File]::ReadAllBytes($File); Must 'the first two bytes of the file' "$($raw[0]) $($raw[1])" '255 254'; Must 'its first line' ([IO.File]::ReadAllLines($File)[0]) "# Notes of $([char]0xC5)se"
    [Pv]::PostMessage($h, 0x112, [IntPtr]0xF120, [IntPtr]::Zero) | Out-Null; Start-Sleep -Milliseconds 700; Pic $v 'q-normal-again'; Fits $v 'the window, no longer maximised'
}
Step 'nobody there: the countdown locks behind the settings and the licence window' {
    Licence $false; Put-Conf "[look]`nscheme = `"paper`"`n"; $before = Conf; $v = Open-Vault 'p'; Front $v; $s = Gear $v; On $s 'Colours: rose, comes with the licence'
    Start-Sleep 15; Say "  the settings are open: $(Left $v)"; To (Named $s 'Colours: paper'); Start-Sleep 1; Say "  the mouse has moved over them: $(Left $v)"; Click $s 'Save'; $l = Over 'Already have a licence'
    Start-Sleep 15; Say "  the licence window is open: $(Left $v)"; To (Named $l 'Close'); $clock = [Diagnostics.Stopwatch]::StartNew(); Start-Sleep 1; Say "  the mouse has moved over it: $(Left $v)"; Start-Sleep 60; Say "  a minute later: $(Left $v), windows: $(Open-Windows)"
    while ($clock.Elapsed.TotalSeconds -lt 330 -and (Open-Windows) -ne 1) { Start-Sleep 1 }; Say "  locked after $([int]$clock.Elapsed.TotalSeconds) seconds"; $w = Wait-Window $script:p.Id 'Enter your PIN' 5000; Only-One 'after the countdown'; Pic $w 'p-locked'; Must 'config.toml' (Conf) $before
    $v = Unlock; $s = Gear $v; Must 'opened again' (Picks $s) 'Colours: paper; list: left; bar: bottom; Rows: roomy; size 13'
}
$c = Crashes $Began; $c | ForEach-Object { Say "WINDOWS WROTE DOWN: $_" }; if (-not $c) { Say 'Windows wrote down no crash' }
Finish
