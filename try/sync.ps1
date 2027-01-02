. $PSScriptRoot\tools.ps1
$Got = "$env:RUNNER_TEMP\play\phone.pv"; $env:PRETEND_OUT = $Got
Set-Up
function Stick-Vault { (Get-ChildItem -Recurse $Stick -Filter vault.pv).FullName }
function Phone([string]$mode) { $env:PRETEND = $mode; Remove-Item "$Got*" -ErrorAction SilentlyContinue }
function Words-Of($w) { (Id $w 'Words').Current.Name }
function Must([string]$what, [bool]$ok) { if (-not $ok) { throw $what } else { Say "  ok: $what" } }
$AWindow = New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)
function Sync-Window([string]$text, [int]$ms = 30000) {   # the sync window itself: it is a child of the vault window, which has the same words in it
    for ($i = 0; $i -lt $ms; $i += 250) {
        $w = @(Windows-Of $script:p.Id | ForEach-Object { $_.FindAll($Tree::Descendants, $AWindow) } | Where-Object { (Texts $_) -match [regex]::Escape($text) })
        if ($w) { Say "  $(Words-Of $w[-1])"; return $w[-1] }
        Start-Sleep -Milliseconds 250
    }
    throw "No sync window with '$text'. Seen: " + ((Windows-Of $script:p.Id | ForEach-Object { (Texts $_) -join ' | ' }) -join ' /// ')
}
function Same-Vault { (Test-Path $Got) -and ((Get-FileHash $Got).Hash -eq (Get-FileHash (Stick-Vault)).Hash) }
function Gone([string]$text) { Start-Sleep -Milliseconds 800; -not ((Windows-Of $script:p.Id | ForEach-Object { Texts $_ }) -match [regex]::Escape($text)) }

function Licence([bool]$there) { if ($there) { Copy-Item -Force "$PSScriptRoot\test-licence.txt" "$Pc\licence.txt" } elseif (Test-Path "$Pc\licence.txt") { Remove-Item "$Pc\licence.txt" } }
function Value-Of($el) { $el.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
function Licence-Window { $null = Wait-Window $script:p.Id 'Already have a licence'; Start-Sleep -Milliseconds 500; @(Windows-Of $script:p.Id | ForEach-Object { $_.FindAll($Tree::Descendants, $AWindow) })[-1] }
Step '0 without a licence, and then with one' {
    Phone 'good'; $v = Open-Vault '0'; Pick $v 'Site 02'; Fill (Id $v 'UsernameBox') 'not-saved-yet'; Click $v 'Sync phone'; $l = Licence-Window; Pic $l '0-licence'
    Must 'it says why' ([bool]((Texts $l) -match 'Sync comes with the licence')); Must 'sync is on the list' ([bool]((Texts $l) -match 'brings your vault to your phone over Bluetooth'))
    Click $l 'Close'; Must 'the window is gone' (Gone 'Already have a licence'); Start-Sleep 2; Must 'and no sync' ((Gone 'wants to sync') -and -not (Test-Path "$Got.txt")); Must 'the edit is still there' ((Value-Of (Id $v 'UsernameBox')) -eq 'not-saved-yet')
    Click $v 'Sync phone'; $l = Licence-Window; Fill (Id $l 'PasteBox') ([IO.File]::ReadAllText("$PSScriptRoot\test-licence.txt")); Click $l 'Use this licence'; Pic $l '0-added'; Click $l 'Close'; Start-Sleep 1; Pic $v '0-back'
    Click $v 'Sync phone'; Start-Sleep 1; Must 'now it asks about the edit' ([bool]((Texts $v) -match 'Save your changes')); Click $v 'Discard'; $w = Sync-Window 'wants to sync'; Click $w 'Allow'; $null = Sync-Window 'has the newest vault now'; Must 'the phone has the vault of the stick, byte for byte' (Same-Vault)
    foreach ($n in 20, 32) { Stop-App; Licence $false; [IO.File]::WriteAllText("$Pc\config.toml", "[look]`nfont_size = $n`n"); $v = Open-Vault "0-$n"; Click $v 'Sync phone'; $l = Licence-Window; Pic $l "0-licence-$n" }
    Remove-Item "$Pc\config.toml"; Licence $true
}
Step '1 this PC has no Bluetooth' {
    Phone ''; $v = Open-Vault '1'; Pic $v '1-main'; Click $v 'Sync phone'
    $w = Sync-Window 'Bluetooth that can do this'; Pic $w '1-no-bluetooth'; Must 'no Allow button' (-not ((Texts $w) -contains 'Allow'))
    Click $w 'Close'; Must 'the window is gone' (Gone 'Bluetooth that can do this'); Must 'the vault is still open' ((Texts $v) -contains 'Add credential')
}
Step '2 a whole sync' {
    Phone 'good'; $v = Open-Vault '2'; Click $v 'Sync phone'
    $w = Sync-Window 'Looking for your phone' 5000; Pic $w '2-looking'
    $w = Sync-Window 'wants to sync'; Pic $w '2-question'; Must 'the phone has proved itself' ((Get-Content "$Got.txt") -eq 'proved'); Must 'nothing sent yet' (-not (Test-Path $Got))
    Click $w 'Allow'; $w = Sync-Window 'Sending the vault' 5000; Pic $w '2-sending'
    $w = Sync-Window 'has the newest vault now'; Pic $w '2-done'; Must 'the phone has the vault of the stick, byte for byte' (Same-Vault)
    Front $w; Key 0x1B; Must 'Esc closes it' (Gone 'has the newest vault now')
}
Step '3 Cancel instead of Allow' {
    Phone 'good'; $v = Open-Vault '3'; Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'; Click $w 'Cancel'
    Must 'the window is gone' (Gone 'wants to sync'); Start-Sleep 3; Must 'nothing was sent' (-not (Test-Path $Got)); Say "  the phone: $(Get-Content "$Got.txt")"
    Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'; Must 'and again at once' $true
}
Step '4 an edit that is not saved' {
    Phone 'good'; $v = Open-Vault '4'; Pick $v 'Site 03'; Fill (Id $v 'UsernameBox') 'changed-just-now'
    Click $v 'Sync phone'; Start-Sleep 1; Pic $v '4-asks-to-save'; Must 'it asks first' ([bool]((Texts $v) -match 'Save your changes')); $before = (Get-FileHash (Stick-Vault)).Hash
    $saves = @(Shown $v | Where-Object { $_.Current.Name -eq 'Save' -and $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button })
    Say "  buttons called Save: $($saves.Count): $(($saves | ForEach-Object { "$($_.Current.AutomationId) on $($_.Current.IsEnabled) at $($_.Current.BoundingRectangle)" }) -join ' ; ')"
    $saves[-1].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); $w = Sync-Window 'wants to sync'; Click $w 'Allow'; $null = Sync-Window 'has the newest vault now'
    Must 'the edit went with it' ((Same-Vault) -and $before -ne (Get-FileHash $Got).Hash)
}
Step '5 the phone has a newer one, does not take it, or goes' {
    foreach ($one in @(@('older', 'already had a newer vault'), @('refused', 'did not take the vault'), @('gone', 'connection to the phone was lost'))) {
        Phone $one[0]; $v = Open-Vault '5'; Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'; Click $w 'Allow'; $w = Sync-Window $one[1]; Pic $w "5-$($one[0])"; Stop-App
    }
}
Step '6 only a phone with another vault' {
    Phone 'another'; $v = Open-Vault '6'; Click $v 'Sync phone'; $w = Sync-Window 'another vault nearby'; Pic $w '6-another'
    $w = Sync-Window 'was not found' 130000; Pic $w '6-not-found'
}
Step '7 an old vault put on the stick meanwhile' {
    Phone 'good'; $v = Open-Vault '7'; $old = [IO.File]::ReadAllBytes((Stick-Vault))
    Pick $v 'Site 05'; Fill (Id $v 'UsernameBox') 'newer'; Click $v 'Save'; Start-Sleep 1; $new = [IO.File]::ReadAllBytes((Stick-Vault))
    Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'; [IO.File]::WriteAllBytes((Stick-Vault), $old); Click $w 'Allow'
    $w = Sync-Window 'not the one you have open'; Pic $w '7-old-vault'; Must 'nothing was sent' (-not (Test-Path $Got)); [IO.File]::WriteAllBytes((Stick-Vault), $new)
}
Step '8 the stick goes while it asks' {
    Phone 'good'; $v = Open-Vault '8'; Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'
    $away = "$env:RUNNER_TEMP\play\away"; Move-Item $Stick $away; $u = Wait-Window $script:p.Id 'your stick was taken out'; Start-Sleep 1; Pic $u '8-locked'
    Must 'the question is gone too' (Gone 'wants to sync'); Move-Item $away $Stick
    $v = Unlock; Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'; Click $w 'Allow'; $null = Sync-Window 'has the newest vault now'; Must 'after unlocking it works' (Same-Vault)
}
Step '9 light colours, a long name, the smallest window' {
    Phone 'long'; Scheme '"paper"'; $v = Open-Vault '9'; $h = [IntPtr]$v.Current.NativeWindowHandle; $dpi = [System.Drawing.Graphics]::FromHwnd($h).DpiX / 96
    [Pv]::MoveWindow($h, 20, 20, [int](600 * $dpi), [int](400 * $dpi), $true) | Out-Null; Start-Sleep 1; Pic $v '9-smallest'; Say "  the smallest is $($v.Current.BoundingRectangle)"
    Click $v 'Sync phone'; $w = Sync-Window 'wants to sync'; Pic $w '9-question-paper'
}
Step '10 the biggest text' {
    Phone 'another'; [IO.File]::WriteAllText("$Pc\config.toml", "[look]`nfont_size = 20`nscheme = `"contrast`"`n"); $v = Open-Vault '10'; Pic $v '10-main'
    Click $v 'Sync phone'; $w = Sync-Window 'another vault nearby'; Pic $w '10-another'
}
function On { "$($A::FocusedElement.Current.Name)" }   # what the keyboard is on
Step '11 the keyboard alone' {
    Phone 'good'; $v = Open-Vault '11'; Front $v; for ($i = 0; $i -lt 30 -and (On) -ne 'Sync phone'; $i++) { Key 0x09 }; Must 'Tab reaches Sync phone' ((On) -eq 'Sync phone'); Key 0x20
    $w = Sync-Window 'wants to sync'; Say "  the keyboard is on: $(On)"; Key 0x0D; Start-Sleep 2; Must 'Enter by itself allows nothing' (-not (Test-Path $Got))
    for ($i = 0; $i -lt 4 -and (On) -ne 'Allow'; $i++) { Key 0x09 }; Must 'Tab reaches Allow' ((On) -eq 'Allow'); Pic $w '11-allow'
    Key 0x20; $null = Sync-Window 'has the newest vault now'; Say "  the keyboard is on: $(On)"; Key 0x09; Must 'then Close' ((On) -eq 'Close'); Key 0x20; Must 'Space closes it' (Gone 'has the newest vault now')
    Say "  the keyboard is on: $(On)"; Must 'the vault is still open' ((Texts $v) -contains 'Add credential')
}
Finish
