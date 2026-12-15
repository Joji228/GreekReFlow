# End-to-end test on real Windows: types into Notepad with real key presses and checks what comes out.
# Run from the repository root after publishing to .\publish. Results go to .\results.
$ErrorActionPreference = 'Stop'
$results = Join-Path (Get-Location) 'results'
New-Item -ItemType Directory -Force $results | Out-Null
$log = Join-Path $results 'e2e.txt'
function Say($text) { $text | Tee-Object -FilePath $log -Append }

Add-Type -TypeDefinition (Get-Content -Raw tools/e2e/Keys.cs)
Add-Type -AssemblyName System.Drawing, System.Windows.Forms

function Shot($name) {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $bitmap.Save((Join-Path $results "$name.png"))
    $g.Dispose(); $bitmap.Dispose()
}

# Greek and US English keyboards, as a Greek user has them.
try {
    $languages = New-WinUserLanguageList en-US
    $languages.Add('el-GR')
    Set-WinUserLanguageList $languages -Force
} catch { Say "Set-WinUserLanguageList: $_" }
[E2E]::LoadKeyboardLayout('00000408', 0) | Out-Null
[E2E]::LoadKeyboardLayout('00000409', 1) | Out-Null
Say "Keyboard layouts: $([E2E]::Layouts())"

$exe = Join-Path (Get-Location) 'publish\GreekReFlow.exe'
$appData = Join-Path $env:APPDATA 'GreekReFlow'

function Set-GreekFlow($mode, $firstRun = $false) {
    $key = 'HKCU:\Software\GreekReFlow'
    New-Item -Force $key | Out-Null
    Set-ItemProperty $key Mode $mode
    Set-ItemProperty $key Sounds 0 -Type DWord
    Set-ItemProperty $key CheckForUpdates 0 -Type DWord
    Set-ItemProperty $key UndoWithBackspace 1 -Type DWord   # off by default; on here so the undo check runs
    Set-ItemProperty $key DoubleShift 1 -Type DWord         # off by default for new users; on here so its check runs
    Set-ItemProperty $key Language 'English'                # the checks below look for English window titles
    Set-ItemProperty $key GettingStartedShown ([int](-not $firstRun)) -Type DWord
    Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $appData 'kept-words.txt')
}

# Starts the app and waits until it is idle: no CPU used for half a second. Notes how long that took and
# how much CPU the start cost (this includes the on/off pill shown at start).
function Start-GreekFlow {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -PassThru
    $last = -1.0; $settled = 0
    while ($watch.ElapsedMilliseconds -lt 20000) {
        Start-Sleep -Milliseconds 25
        $p.Refresh()
        if ($p.HasExited) { break }
        $cpu = $p.TotalProcessorTime.TotalMilliseconds
        if ($cpu -ne $last) { $last = $cpu; $settled = $watch.ElapsedMilliseconds }
        elseif ($watch.ElapsedMilliseconds - $settled -ge 500) { break }
    }
    $script:startWall = $settled; $script:startCpu = $last
    Start-Sleep -Milliseconds 500
    return $p
}

# CPU used while nothing is typed, as a share of one CPU core.
function IdleCpu($p, $seconds) {
    $p.Refresh(); $before = $p.TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds $seconds
    $p.Refresh(); $used = $p.TotalProcessorTime.TotalMilliseconds - $before
    return "{0:N0} ms CPU in {1} s ({2:N3} % of one core)" -f $used, $seconds, ($used / ($seconds * 10))
}

# A long burst of typing: CPU per key press and how many key presses that is per second of CPU.
function TypingCpu($p, $pad, $text) {
    [E2E]::SetForegroundWindow($pad.Window) | Out-Null
    [E2E]::CtrlA_Delete()
    [E2E]::SetLayout($pad.Window, '00000409')
    $p.Refresh(); $before = $p.TotalProcessorTime.TotalMilliseconds
    $watch = [Diagnostics.Stopwatch]::StartNew()
    [E2E]::Type($text)
    Start-Sleep -Milliseconds 300
    $p.Refresh(); $used = $p.TotalProcessorTime.TotalMilliseconds - $before
    return "{0} key presses in {1:N1} s: {2:N0} ms CPU, {3:N3} ms per key press" -f $text.Length, ($watch.ElapsedMilliseconds / 1000), $used, ($used / $text.Length)
}

function Stop-GreekFlow($p) {
    if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit() }
}

function Memory($p) {
    $p.Refresh()
    if ($p.HasExited) {
        $crash = Get-WinEvent -FilterHashtable @{ LogName = 'Application'; StartTime = (Get-Date).AddMinutes(-10) } -ErrorAction SilentlyContinue |
            Where-Object { $_.ProviderName -in '.NET Runtime', 'Application Error' } | Select-Object -First 2 | ForEach-Object { $_.Message }
        return "EXITED with code $($p.ExitCode): $crash"
    }
    "{0:N1} MB private, {1:N1} MB working set (RAM in use), {2:N1} MB peak working set, CPU {3:N0} ms" -f ($p.PrivateMemorySize64 / 1MB), ($p.WorkingSet64 / 1MB), ($p.PeakWorkingSet64 / 1MB), $p.TotalProcessorTime.TotalMilliseconds
}

function Open-Notepad {
    $n = Start-Process notepad -PassThru
    Start-Sleep -Seconds 2
    $n.Refresh()
    $window = $n.MainWindowHandle
    [E2E]::SetForegroundWindow($window) | Out-Null
    Start-Sleep -Milliseconds 300
    return @{ Process = $n; Window = $window; Edit = [E2E]::EditOf($window) }
}

$script:passed = 0; $script:failed = 0; $script:keys = 0
function Check($pad, $name, $startLayout, $keys, $expected, $expectedLayout) {
    [E2E]::SetForegroundWindow($pad.Window) | Out-Null
    [E2E]::CtrlA_Delete()
    [E2E]::SetLayout($pad.Window, $startLayout)
    $before = [E2E]::Layout($pad.Window)
    [E2E]::Type($keys)
    $script:keys += $keys.Length
    Start-Sleep -Milliseconds 500
    $text = [E2E]::Text($pad.Edit)
    $layout = [E2E]::Layout($pad.Window)
    $ok = ($text -ceq $expected) -and ($expectedLayout -eq $null -or $layout -eq $expectedLayout)
    if ($ok) { $script:passed++ } else { $script:failed++ }
    Say ("{0} {1}: [{2}] -> [{3}] (expected [{4}]); keyboard {5} -> {6} (expected {7})" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name, $keys, $text, $expected, $before, $layout, $expectedLayout)
}

$EN = '00000409'; $GR = '00000408'
$cases = @(
    @('Greek typed on English', $EN, 'kalhm;era ti k;aneiwq ', 'καλημέρα τι κάνεις; ', '0408'),
    @('English typed on Greek', $GR, 'hello world ', 'hello world ', '0409'),
    @('English on English stays', $EN, 'the meeting is at five, ok? ', 'the meeting is at five, ok? ', '0409'),
    @('Greek on Greek stays', $GR, 'ua se dv a;yrio ', 'θα σε δω αύριο ', '0408'),
    @('Greek with English words', $EN, 'Ste;ile moy to report m;exri a;yrio. ', 'Στείλε μου το report μέχρι αύριο. ', '0408'),
    @('Greek with English words, Greek first', $GR, 'To email to ;esteila ston N;iko. ', 'Το email το έστειλα στον Νίκο. ', '0408'),
    @('Capitals', $EN, 'KALHMERA ', 'ΚΑΛΗΜΕΡΑ ', '0408'),
    @('Colon on the Greek keyboard', $GR, 'Email: hi ', 'Email: hi ', '0409'),
    @('Contractions on the Greek keyboard', $GR, "I'm sure it's fine ", "I'm sure it's fine ", '0409'),
    @('Address left alone', $EN, 'nikos@site.gr ', 'nikos@site.gr ', '0409'),
    @('Password-like left alone', $EN, 'kalhmera123 ', 'kalhmera123 ', '0409'),
    # Undo also keeps the word as typed from then on, so it gets a word no other check uses.
    @('Undo with Backspace twice', $EN, "eyxarist;v `b`b", 'eyxarist;v', '0409'),
    @('Double Shift swaps', $EN, 'Tsasakow §', 'Τσασακος ', '0408'),
    # Alt+Shift twice switches the keyboard (and back): it must not count as Shift twice and swap the word.
    @('Alt+Shift twice does not swap', $EN, 'Tsasakow ¤', 'Tsasakow ', $null),
    @('Enter ends a line', $EN, "ti k;aneiwq`nkal;a ", "τι κάνεις;`r`nκαλά ", '0408'),
    @('Password with symbols', $EN, "k@limera2!`n", "k@limera2!`r`n", '0409'),
    @('Password, a word then a symbol', $EN, "kalhm;era!`n", "kalhm;era!`r`n", '0409'),
    @('A word then a symbol, then text', $EN, 'kalhm;era! ti k;aneiwq ', 'καλημέρα! τι κάνεις; ', '0408'),
    @('Keys right after a colon', $EN, 'Kal;a. Email: hello ', 'Καλά. Email: hello ', '0409'),
    @('README: Kalhm;era saw', $EN, 'Kalhm;era saw ', 'Καλημέρα σας ', '0408'),
    @('README: The report is ready', $GR, 'The report is ready ', 'The report is ready ', '0409'),
    @('README: Saw st;elnv thn prosfor;a', $EN, 'Saw st;elnv thn prosfor;a ', 'Σας στέλνω την προσφορά ', '0408'),
    @('README: Ta l;eme sto meeting', $EN, 'Ta l;eme sto meeting ', 'Τα λέμε στο meeting ', '0409')
)

# A long, ordinary paragraph for measuring CPU while typing.
$paragraph = 'kalhm;era sas, sas stelnv thn prosfor;a gia to project kai ua sas enhmer;vsv a;yrio gia to meeting. ' * 3

# --- Chrome: a web page to visit. Its address is typed twice, so the address bar suggests it after "ti" ---
$chromeExe = @("$env:ProgramFiles\Google\Chrome\Application\chrome.exe", "${env:ProgramFiles(x86)}\Google\Chrome\Application\chrome.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
$chrome = $null
if ($chromeExe) {
    $web = Join-Path $env:TEMP 'e2e-web'
    New-Item -ItemType Directory -Force $web | Out-Null
    # A text box holding "!": a click puts the caret before it, so the fix happens in the middle of text.
    Set-Content -Encoding utf8 (Join-Path $web 'index.html') '<!DOCTYPE html><meta charset="utf-8"><textarea style="width:90vw;height:70vh;font-size:24px" onmouseup="setTimeout(() => this.setSelectionRange(0, 0))">!</textarea>'
    $server = Start-Process python -ArgumentList '-m', 'http.server', '8123', '--bind', '127.0.0.1' -WorkingDirectory $web -WindowStyle Hidden -PassThru
    $chromeData = Join-Path $env:TEMP 'e2e-chrome'
    Start-Process $chromeExe -ArgumentList "--user-data-dir=$chromeData", '--no-first-run', '--no-default-browser-check', '--disable-search-engine-choice-screen', '--start-maximized', 'about:blank' | Out-Null
    # The first start of a new profile can take a while: wait up to 30 s for its window.
    foreach ($wait in 1..60) {
        Start-Sleep -Milliseconds 500
        $chrome = (Get-Process chrome -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1).MainWindowHandle
        if ($chrome) { break }
    }
    Start-Sleep -Seconds 2
    if (-not $chrome) { Say 'FAIL Chrome: no window after 30 s'; $script:failed++ }
    else { foreach ($i in 1..2) {
        [E2E]::SetForegroundWindow($chrome) | Out-Null
        [E2E]::Ctrl(0x4C)   # Ctrl+L: the address bar
        [E2E]::SetLayout($chrome, $EN)
        [E2E]::Type("tiaxa.localhost:8123/`n")
        Start-Sleep -Seconds 3
    } }
    Shot 'chrome-page'
} else { Say 'Chrome not found: the Chrome checks are skipped' }

# Types into Chrome, then copies what the box holds (Ctrl+A, Ctrl+C) to check it.
function ChromeCheck($name, $prepare, $keys, $expected) {
    [E2E]::SetForegroundWindow($chrome) | Out-Null
    Start-Sleep -Milliseconds 300
    & $prepare
    [E2E]::Type($keys)
    Start-Sleep -Milliseconds 800
    Set-Clipboard -Value 'nothing copied'
    [E2E]::Ctrl(0x41); [E2E]::Ctrl(0x43)
    Start-Sleep -Milliseconds 300
    $text = (Get-Clipboard -Raw).TrimEnd()
    $ok = $text -ceq $expected
    if ($ok) { $script:passed++ } else { $script:failed++ }
    Say ("{0} {1}: [{2}] -> [{3}] (expected [{4}])" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name, $keys, $text, $expected)
}

# --- A typing box that runs in another program (WebView2), as in new Teams and new Outlook. The box keeps its own
# keyboard there: GreekReFlow must read the language from it and switch it, not the window around it. WebBox shows
# in its title how many characters were erased and what the box holds. "plain" is a text box; "slow" a rich text
# box that does slow work on every key, like a busy chat app ---
$webBoxExe = Join-Path (Get-Location) 'webbox\WebBox.exe'
# Each case: name, steps (keyboard the box is switched to, keys typed), expected text, expected keyboard, and how
# many characters may be erased (-1: any). A case of one step is written @(,@(...)) so PowerShell keeps it a list.
$webCases = @(
    # The user switches the box to Greek (Alt+Shift) and types Greek: nothing may be erased or retyped.
    @('Greek on Greek, nothing retyped', @(,@($GR, 'ep ti ginetai den paei poly kala olo ayto to pragma fantazomai re sy den paw poly poly kala ti ginetai ua paei h den ua paei poly ')),
        'επ τι γινεται δεν παει πολυ καλα ολο αυτο το πραγμα φανταζομαι ρε συ δεν πας πολυ πολυ καλα τι γινεται θα παει η δεν θα παει πολυ ', '0408', 0),
    # English first, then the user switches the box to Greek and goes on in Greek.
    @('English, then switched to Greek by hand', @(@($EN, 'check this out '), @($GR, 'ti ginetai den paei poly kala ')),
        'check this out τι γινεται δεν παει πολυ καλα ', '0408', 0),
    @('Greek typed on English is fixed', @(,@($EN, 'kalhm;era ti k;aneiwq ua se p;arv thl;efvno ')), 'καλημέρα τι κάνεις; θα σε πάρω τηλέφωνο ', '0408', -1),
    @('English typed on Greek is fixed', @(,@($GR, 'hello world, the meeting is at five ')), 'hello world, the meeting is at five ', '0409', -1),
    @('Mixed', @(,@($EN, 'Ste;ile moy to report m;exri a;yrio. ')), 'Στείλε μου το report μέχρι αύριο. ', '0408', -1),
    @('English on English, nothing retyped', @(,@($EN, 'the meeting is at five, ok? ')), 'the meeting is at five, ok? ', '0409', 0)
)

# $count: $false for the build compared against, whose results are only reported.
function WebBoxChecks($label, $count, $cases = $webCases) {
    if (-not (Test-Path $webBoxExe)) { Say 'WebBox not built: the WebView2 checks are skipped'; return }
    foreach ($kind in 'plain', 'slow') {
        $wb = Start-Process $webBoxExe -ArgumentList $kind -PassThru
        $window = [IntPtr]::Zero; $box = [IntPtr]::Zero
        foreach ($wait in 1..60) {
            Start-Sleep -Milliseconds 500
            $wb.Refresh(); $window = $wb.MainWindowHandle
            if ($window -ne [IntPtr]::Zero) { $box = [E2E]::WebTypingBox($window) }
            if ($box -ne [IntPtr]::Zero) { break }
        }
        if ($box -eq [IntPtr]::Zero) {
            Say "FAIL $label WebBox ${kind}: no WebView2 typing box after 30 s"; if ($count) { $script:failed++ }
            $wb.Kill(); continue
        }
        GetWindowThreadProcessIdOf $window $box
        Start-Sleep -Seconds 1
        foreach ($delay in 40, 8) {
            [E2E]::KeyDelay = $delay
            foreach ($c in $cases) {
                [E2E]::SetForegroundWindow($window) | Out-Null
                Start-Sleep -Milliseconds 300
                [E2E]::CtrlA_Delete()
                Start-Sleep -Milliseconds 300
                $before = $null
                foreach ($step in $c[1]) {
                    [E2E]::SetLayout($box, $step[0])   # as Alt+Shift does: to the box with the cursor
                    if ($before -eq $null) { $before = [E2E]::Layout($box) }
                    [E2E]::Type($step[1])
                    $script:keys += $step[1].Length
                }
                # The slow box can be seconds behind the keys: wait until it has shown the same for a second.
                $title = $null; $same = 0
                foreach ($wait in 1..60) {
                    Start-Sleep -Milliseconds 250
                    $now = [E2E]::Title($window)
                    if ($now -ceq $title) { if (++$same -ge 4) { break } } else { $title = $now; $same = 0 }
                }
                $title = $title -replace '^WebBox: ', ''
                $erased = [int]($title -replace '\|.*$', '')
                $text = $title -replace '^\d+\|', ''
                $layout = [E2E]::Layout($box)
                $ok = ($text -ceq $c[2]) -and ($layout -eq $c[3]) -and ($c[4] -lt 0 -or $erased -eq $c[4])
                if ($count) { if ($ok) { $script:passed++ } else { $script:failed++ } }
                Say ("{0} {1} WebBox {2}, {3} ms per key, {4}: -> [{5}] (expected [{6}]); erased {7}; box keyboard {8} -> {9} (expected {10})" -f
                    ($(if ($ok) { 'PASS' } else { 'FAIL' })), $label, $kind, $delay, $c[0], $text, $c[2], $erased, $before, $layout, $c[3])
            }
        }
        [E2E]::KeyDelay = 40
        Shot "webbox-$kind-$($label -replace '\W', '')"
        $wb.Kill()
    }
}

# Which programs the WebView2 window and its typing box belong to (they differ: that is what is tested).
function GetWindowThreadProcessIdOf($window, $box) {
    $p1 = 0; $p2 = 0
    [E2E]::GetWindowThreadProcessId($window, [ref]$p1) | Out-Null
    [E2E]::GetWindowThreadProcessId($box, [ref]$p2) | Out-Null
    Say ("WebBox window process {0} ({1}), typing box process {2} ({3})" -f $p1, (Get-Process -Id $p1).ProcessName, $p2, (Get-Process -Id $p2).ProcessName)
}

# --- Keyboard fix mode ---
Set-GreekFlow 'KeyboardFix'
$gf = Start-GreekFlow
Say ("PERF keyboard fix: start took {0:N0} ms until idle, {1:N0} ms CPU" -f $script:startWall, $script:startCpu)
Say "PERF keyboard fix: after start: $(Memory $gf)"
$pad = Open-Notepad
Say "Notepad edit box: $($pad.Edit)"
foreach ($c in $cases) { Check $pad $c[0] $c[1] $c[2] $c[3] $c[4] }
Say "PERF keyboard fix: after typing $($script:keys) keys in the checks: $(Memory $gf)"

# Fast typing: 8 ms between keys.
[E2E]::KeyDelay = 8
Check $pad 'Fast: Greek typed on English' $EN 'kalhm;era ti k;aneiwq ua se p;arv thl;efvno ' 'καλημέρα τι κάνεις; θα σε πάρω τηλέφωνο ' '0408'
Check $pad 'Fast: keys right after a colon' $GR 'Email: hello world ' 'Email: hello world ' '0409'
Check $pad 'Fast: mixed' $EN 'Ste;ile moy to report m;exri a;yrio. ' 'Στείλε μου το report μέχρι αύριο. ' '0408'
Say "PERF keyboard fix: typing: $(TypingCpu $gf $pad $paragraph)"
[E2E]::KeyDelay = 40
Check $pad 'Mixed again, for the screenshot' $EN 'Ste;ile moy to report m;exri a;yrio. Thanks! ' 'Στείλε μου το report μέχρι αύριο. Thanks! ' '0409'
Shot 'notepad-keyboard-fix'
Say "PERF keyboard fix: idle: $(IdleCpu $gf 15)"
Say "PERF keyboard fix: after 15 s idle: $(Memory $gf)"

if ($chrome) {
    # The address bar shows "ti" + a selected guess ("axa.localhost:8123/"): the fix must not leave the "t" ("tτι").
    ChromeCheck 'Chrome address bar with a suggestion' {
        [E2E]::Ctrl(0x4C); [E2E]::SetLayout($chrome, $EN)
        [E2E]::Type('ti'); Start-Sleep -Milliseconds 800; Shot 'chrome-address-bar-suggestion'
    } ' ' 'τι'
    Shot 'chrome-address-bar-fixed'
    # In a web page nothing changes: the "!" after the caret stays.
    ChromeCheck 'Chrome web page, in the middle of text' {
        [E2E]::Tap(0x1B, $false); [E2E]::Tap(0x1B, $false)   # Esc: leave the address bar as it was
        [E2E]::ClickIn($chrome, 0.4, 0.5); [E2E]::SetLayout($chrome, $EN)
    } 'ti ' 'τι !'
    Shot 'chrome-web-page'
    Get-Process chrome -ErrorAction SilentlyContinue | Stop-Process -Force
    Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue
}
WebBoxChecks 'keyboard fix' $true
Say "PERF keyboard fix: after the WebView2 checks: $(Memory $gf)"
Stop-GreekFlow $gf

# --- Greeklish mode, for comparison ---
Set-GreekFlow 'Greeklish'
$gf = Start-GreekFlow
Say ("PERF Greeklish: start took {0:N0} ms until idle, {1:N0} ms CPU" -f $script:startWall, $script:startCpu)
Say "PERF Greeklish: after start: $(Memory $gf)"
Check $pad 'Greeklish' $EN 'kalimera sas, sas stelnw thn prosfora ' 'καλημέρα σας, σας στέλνω την προσφορά ' '0409'
Check $pad 'Greeklish 2' $EN 'steile mou to arxeio mexri avrio. ' 'στείλε μου το αρχείο μέχρι αύριο. ' '0409'
[E2E]::KeyDelay = 8
Say "PERF Greeklish: typing: $(TypingCpu $gf $pad ('kalimera sas, sas stelnw thn prosfora gia to project kai tha sas enimeroso avrio gia to meeting. ' * 3))"
[E2E]::KeyDelay = 40
# Greeklish mode in a WebView2 box: Greek typed on the Greek keyboard must stay as it is.
WebBoxChecks 'Greeklish' $true @(
    @('Greeklish converted', @(,@($EN, 'kalimera sas, ti kaneis ')), 'καλημέρα σας, τι κάνεις ', '0409', -1),
    @('Greek on Greek, nothing retyped', @(,@($GR, 'ti ginetai den paei poly kala ')), 'τι γινεται δεν παει πολυ καλα ', '0408', 0))
Say "PERF Greeklish: idle: $(IdleCpu $gf 15)"
Say "PERF Greeklish: after 15 s idle: $(Memory $gf)"
Stop-GreekFlow $gf

# --- Settings kept under the old name (GreekFlow 1.1) come along ---
Remove-Item -Recurse -Force -ErrorAction SilentlyContinue 'HKCU:\Software\GreekReFlow', $appData
$oldKey = 'HKCU:\Software\GreekFlow'
New-Item -Force $oldKey | Out-Null
Set-ItemProperty $oldKey Mode 'KeyboardFix'
Set-ItemProperty $oldKey Sounds 0 -Type DWord
Set-ItemProperty $oldKey CheckForUpdates 0 -Type DWord
Set-ItemProperty $oldKey GettingStartedShown 1 -Type DWord
$oldFolder = Join-Path $env:APPDATA 'GreekFlow'
New-Item -ItemType Directory -Force $oldFolder | Out-Null
Set-Content -Encoding utf8 (Join-Path $oldFolder 'kept-words.txt') 'kal;a'
$gf = Start-GreekFlow
$moved = (Get-ItemProperty 'HKCU:\Software\GreekReFlow' -ErrorAction SilentlyContinue).Mode
$keptMoved = Test-Path (Join-Path $appData 'kept-words.txt')
$ok = ($moved -eq 'KeyboardFix') -and $keptMoved
if ($ok) { $script:passed++ } else { $script:failed++ }
Say ("{0} Settings from GreekFlow 1.1: mode {1}, kept words copied {2}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $moved, $keptMoved)
Check $pad 'A kept word from 1.1 stays as typed' $EN 'kal;a ' 'kal;a ' '0409'
Stop-GreekFlow $gf
Remove-Item -Recurse -Force $oldKey, $oldFolder

# --- First run: the welcome guide, four steps. The keyboard fix is first and already chosen; Enter goes on,
# and at the end the settings window opens ---
function FirstRun($name, $keys, $expected) {
    Set-GreekFlow 'Greeklish' $true
    Remove-ItemProperty 'HKCU:\Software\GreekReFlow' Mode
    Remove-ItemProperty 'HKCU:\Software\GreekReFlow' DoubleShift
    $gf = Start-Process $exe -PassThru
    Start-Sleep -Seconds 3
    $welcome = [E2E]::FindWindow([NullString]::Value, 'Welcome to GreekReFlow')
    if ($welcome -ne [IntPtr]::Zero) { [E2E]::SetForegroundWindow($welcome) | Out-Null; Start-Sleep -Milliseconds 300 }
    Shot "$name"
    foreach ($k in $keys) { [E2E]::Tap($k, $false); Start-Sleep -Milliseconds 300 }
    if ($keys.Count -gt 0) { Shot "$name-chosen" }
    for ($step = 2; $step -le 4; $step++) {
        [E2E]::Tap(0x0D, $false)   # Enter: Next
        Start-Sleep -Milliseconds 800
        Shot "$name-step$step"
    }
    [E2E]::Tap(0x0D, $false)   # Enter: Finish
    Start-Sleep -Seconds 4
    Shot "$name-settings"
    $key = Get-ItemProperty 'HKCU:\Software\GreekReFlow'
    $settingsOpen = [E2E]::FindWindow([NullString]::Value, 'GreekReFlow settings') -ne [IntPtr]::Zero
    $ok = $key.Mode -eq $expected -and $welcome -ne [IntPtr]::Zero -and $settingsOpen -and $key.GettingStartedShown -eq 1 -and $key.DoubleShift -ne 1
    if ($ok) { $script:passed++ } else { $script:failed++ }
    Say ("{0} First run, {1}: welcome guide shown {2}, mode {3} (expected {4}), settings window opened {5}, Double Shift off {6}; {7}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })),
        $name, ($welcome -ne [IntPtr]::Zero), $key.Mode, $expected, $settingsOpen, ($key.DoubleShift -ne 1), (Memory $gf))
    Stop-GreekFlow $gf
}
FirstRun 'welcome' @() 'KeyboardFix'
FirstRun 'welcome-greeklish' @(0x28) 'Greeklish'   # Down: the second option
$pad.Process.Kill()

# --- Updates, end to end, with no real release: an older Debug build is pointed at a made-up release on this
# machine (the exe just built, zipped, with its checksums). It must show the update window; Enter (Update)
# must download it, check it, swap it in and start it. Released builds ignore the test server ---
$debugExe = Join-Path (Get-Location) 'publish-debug\GreekReFlow.exe'
if (Test-Path $debugExe) {
    $feed = Join-Path $env:TEMP 'greekreflow-feed'
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $feed
    New-Item -ItemType Directory -Force $feed | Out-Null
    $v = [Version](Get-Item $exe).VersionInfo.FileVersion
    $tag = "v$($v.Major).$($v.Minor).$($v.Build)"
    $ver = $tag.Substring(1)
    # As released: GreekReFlow-<ver>-win-x64.zip (GreekReFlow-<ver>/GreekReFlow-<ver>.exe), and the fixed-name zip for old versions.
    $newZip = Join-Path $feed 'GreekReFlow-win-x64.zip'
    Compress-Archive -Force $exe $newZip
    $stage = Join-Path $feed "stage\GreekReFlow-$ver"
    New-Item -ItemType Directory -Force $stage | Out-Null
    Copy-Item $exe (Join-Path $stage "GreekReFlow-$ver.exe")
    $versionedZip = Join-Path $feed "GreekReFlow-$ver-win-x64.zip"
    Compress-Archive -Force $stage $versionedZip
    $exeHash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLower()
    $sums = "{0} *GreekReFlow-$ver-win-x64.zip`n{1} *GreekReFlow-$ver.exe`n{2} *GreekReFlow-win-x64.zip`n{1} *GreekReFlow.exe`n" -f (Get-FileHash $versionedZip -Algorithm SHA256).Hash.ToLower(), $exeHash, (Get-FileHash $newZip -Algorithm SHA256).Hash.ToLower()
    [IO.File]::WriteAllText((Join-Path $feed 'SHA256SUMS.txt'), $sums)
    $release = @{
        tag_name = $tag; draft = $false; prerelease = $false; html_url = 'http://127.0.0.1:8124/'
        body = "### What's new in $tag`n`n- **A test release** made by the end-to-end test.`n`n### SHA-256`n``````n$sums``````"
        assets = @(
            @{ name = "GreekReFlow-$ver-win-x64.zip"; browser_download_url = "http://127.0.0.1:8124/GreekReFlow-$ver-win-x64.zip" },
            @{ name = 'GreekReFlow-win-x64.zip'; browser_download_url = 'http://127.0.0.1:8124/GreekReFlow-win-x64.zip' },
            @{ name = 'SHA256SUMS.txt'; browser_download_url = 'http://127.0.0.1:8124/SHA256SUMS.txt' })
    }
    [IO.File]::WriteAllText((Join-Path $feed 'latest.json'), ($release | ConvertTo-Json -Depth 4))
    $server = Start-Process python -ArgumentList '-m', 'http.server', '8124', '--bind', '127.0.0.1', '--directory', $feed -PassThru -WindowStyle Hidden

    $oldFolder = Join-Path $env:TEMP 'greekreflow-old'
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $oldFolder
    New-Item -ItemType Directory -Force $oldFolder | Out-Null
    $oldExe = Join-Path $oldFolder 'GreekReFlow.exe'
    Copy-Item $debugExe $oldExe
    $oldVersion = (Get-Item $oldExe).VersionInfo.ProductVersion
    Set-GreekFlow 'KeyboardFix'
    Set-ItemProperty 'HKCU:\Software\GreekReFlow' CheckForUpdates 1 -Type DWord
    Remove-ItemProperty -ErrorAction SilentlyContinue 'HKCU:\Software\GreekReFlow' LastUpdateCheck, SkippedVersion
    $env:GREEKREFLOW_TEST_FEED = 'http://127.0.0.1:8124/latest.json'
    $old = Start-Process $oldExe -PassThru
    $env:GREEKREFLOW_TEST_FEED = $null

    # Someone is typing in Notepad when the update window comes up by itself (half a minute after start).
    # It must not take the keyboard: Notepad stays in front, and what is typed meanwhile goes to Notepad.
    $typing = Open-Notepad
    $dialog = [IntPtr]::Zero
    for ($i = 0; $i -lt 90 -and $dialog -eq [IntPtr]::Zero; $i++) {
        [E2E]::SetForegroundWindow($typing.Window) | Out-Null
        Start-Sleep -Seconds 1
        $dialog = [E2E]::FindWindow([NullString]::Value, 'GreekReFlow update')
    }
    $shown = $dialog -ne [IntPtr]::Zero
    $keptKeyboard = $false
    if ($shown) {
        Start-Sleep -Milliseconds 800
        $keptKeyboard = [E2E]::GetForegroundWindow() -eq $typing.Window
        [E2E]::Tap(0x0D, $false)   # Enter while "typing": must reach Notepad, not press Update
        Start-Sleep -Milliseconds 800
        $stillOpen = [E2E]::FindWindow([NullString]::Value, 'GreekReFlow update') -ne [IntPtr]::Zero
        $keptKeyboard = $keptKeyboard -and $stillOpen
        Say ("{0} Update window came up without taking the keyboard: Notepad kept it {1}, window still open after Enter {2}" -f ($(if ($keptKeyboard) { 'PASS' } else { 'FAIL' })), ([E2E]::GetForegroundWindow() -eq $typing.Window), $stillOpen)
        if ($keptKeyboard) { $script:passed++ } else { $script:failed++ }
        # Now the user clicks into it: the keyboard starts on Later, so Tab to Update and press Enter.
        [E2E]::SetForegroundWindow($dialog) | Out-Null
        Start-Sleep -Milliseconds 500
        Shot 'update-window'
        [E2E]::Tap(0x09, $false)   # Tab: Later -> Update
        Start-Sleep -Milliseconds 200
        [E2E]::Tap(0x0D, $false)   # Enter: Update
    }
    $typing.Process.Kill()
    $updatedTo = ''
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Seconds 1
        $updatedTo = (Get-Item $oldExe).VersionInfo.FileVersion
        if ($updatedTo -eq (Get-Item $exe).VersionInfo.FileVersion) { break }
    }
    Start-Sleep -Seconds 5
    Shot 'update-done'
    $running = @(Get-Process GreekReFlow -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $oldExe })
    $ok = $shown -and $updatedTo -eq (Get-Item $exe).VersionInfo.FileVersion -and $running.Count -eq 1
    if ($ok) { $script:passed++ } else { $script:failed++ }
    Say ("{0} Update from {1} to a test release {2}: window shown {3}, exe now {4}, new version running {5}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })),
        $oldVersion, $tag, $shown, $updatedTo, ($running.Count -eq 1))
    Get-Process GreekReFlow -ErrorAction SilentlyContinue | Stop-Process -Force

    # An exe named with its version (as downloaded from 1.3.3 on) takes the new version's name, the old one is
    # deleted, and "Start with Windows" follows it.
    $vFolder = Join-Path $env:TEMP 'greekreflow-old-versioned'
    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $vFolder
    New-Item -ItemType Directory -Force $vFolder | Out-Null
    $oldExe2 = Join-Path $vFolder 'GreekReFlow-1.2.0.exe'
    $newExe2 = Join-Path $vFolder "GreekReFlow-$ver.exe"
    Copy-Item $debugExe $oldExe2
    Set-GreekFlow 'KeyboardFix'
    Set-ItemProperty 'HKCU:\Software\GreekReFlow' CheckForUpdates 1 -Type DWord
    Remove-ItemProperty -ErrorAction SilentlyContinue 'HKCU:\Software\GreekReFlow' LastUpdateCheck, SkippedVersion
    $runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    Set-ItemProperty $runKey GreekReFlow "`"$oldExe2`" --startup"
    $env:GREEKREFLOW_TEST_FEED = 'http://127.0.0.1:8124/latest.json'
    $old2 = Start-Process $oldExe2 -PassThru
    $env:GREEKREFLOW_TEST_FEED = $null
    $dialog = [IntPtr]::Zero
    for ($i = 0; $i -lt 90 -and $dialog -eq [IntPtr]::Zero; $i++) {
        Start-Sleep -Seconds 1
        $dialog = [E2E]::FindWindow([NullString]::Value, 'GreekReFlow update')
    }
    if ($dialog -ne [IntPtr]::Zero) {
        [E2E]::SetForegroundWindow($dialog) | Out-Null
        Start-Sleep -Milliseconds 500
        [E2E]::Tap(0x09, $false)   # Tab: Later -> Update
        Start-Sleep -Milliseconds 200
        [E2E]::Tap(0x0D, $false)   # Enter: Update
    }
    for ($i = 0; $i -lt 60 -and -not (Test-Path $newExe2); $i++) { Start-Sleep -Seconds 1 }
    Start-Sleep -Seconds 8   # the new version deletes the old exe once that has closed
    $renamedVersion = if (Test-Path $newExe2) { (Get-Item $newExe2).VersionInfo.FileVersion } else { '' }
    $oldGone = -not (Test-Path $oldExe2) -and -not (Test-Path "$newExe2.old") -and -not (Test-Path "$newExe2.new")
    $running2 = @(Get-Process | Where-Object { $_.Path -eq $newExe2 })
    $startup = (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).GreekReFlow
    $ok = ($dialog -ne [IntPtr]::Zero) -and $renamedVersion -eq (Get-Item $exe).VersionInfo.FileVersion -and $oldGone -and $running2.Count -eq 1 -and "$startup" -like "*$newExe2*"
    if ($ok) { $script:passed++ } else { $script:failed++ }
    Say ("{0} Update of GreekReFlow-1.2.0.exe: window shown {1}, now GreekReFlow-{2}.exe version {3}, old exe gone {4}, running {5}, startup entry [{6}]" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })),
        ($dialog -ne [IntPtr]::Zero), $ver, $renamedVersion, $oldGone, ($running2.Count -eq 1), $startup)
    Get-Process | Where-Object { $_.ProcessName -like 'GreekReFlow*' } | Stop-Process -Force
    Remove-ItemProperty -ErrorAction SilentlyContinue $runKey GreekReFlow
    Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue
} else { Say "Update check skipped: no Debug build in publish-debug" }

# --- The same WebView2 checks with an earlier build (publish-compare, if the run was asked for one), for comparison
# only: its results are reported, not counted ---
$compareExe = Join-Path (Get-Location) 'publish-compare\GreekReFlow.exe'
if (Test-Path $compareExe) {
    Set-GreekFlow 'KeyboardFix'
    $exeSaved = $exe; $exe = $compareExe
    $gf = Start-GreekFlow
    Say "Comparison build: $((Get-Item $compareExe).VersionInfo.ProductVersion)"
    WebBoxChecks 'BEFORE (comparison build)' $false
    Stop-GreekFlow $gf
    $exe = $exeSaved
}

$errors = Join-Path $env:APPDATA 'GreekReFlow\errors.txt'
if (Test-Path $errors) { Say "errors.txt:"; Get-Content $errors | ForEach-Object { Say "  $_" } } else { Say "No errors logged" }

# --- Uninstall, last (it deletes the settings and errors.txt): Settings → Uninstall…. Enter answers No (the
# default), so nothing happens; Yes removes the settings, lists, startup entry, the exe and its own folder, and
# leaves the folder around that alone ---
$v = [Version](Get-Item $exe).VersionInfo.FileVersion
$ver = "$($v.Major).$($v.Minor).$($v.Build)"
$uFolder = Join-Path $env:TEMP 'uninstall-test'
Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $uFolder
$uApp = Join-Path $uFolder "GreekReFlow-$ver"
New-Item -ItemType Directory -Force $uApp | Out-Null
Set-Content (Join-Path $uFolder 'not-ours.txt') 'stays'
$uExe = Join-Path $uApp "GreekReFlow-$ver.exe"
Copy-Item $exe $uExe
Copy-Item LICENSE (Join-Path $uApp 'LICENSE.txt')
Copy-Item .github/release/README.txt (Join-Path $uApp 'README.txt')
Set-GreekFlow 'KeyboardFix' $true   # first run: the settings window opens after the welcome guide
New-Item -ItemType Directory -Force $appData | Out-Null
Set-Content -Encoding utf8 (Join-Path $appData 'kept-words.txt') 'kal;a'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
Set-ItemProperty $runKey GreekReFlow "`"$uExe`" --startup"
$u = Start-Process $uExe -PassThru
Start-Sleep -Seconds 3
$welcome = [E2E]::FindWindow([NullString]::Value, 'Welcome to GreekReFlow')
if ($welcome -ne [IntPtr]::Zero) { [E2E]::SetForegroundWindow($welcome) | Out-Null; Start-Sleep -Milliseconds 300 }
for ($step = 1; $step -le 4; $step++) { [E2E]::Tap(0x0D, $false); Start-Sleep -Milliseconds 800 }
Start-Sleep -Seconds 3
$settings = [E2E]::FindWindow([NullString]::Value, 'GreekReFlow settings')
[E2E]::SetForegroundWindow($settings) | Out-Null
Start-Sleep -Milliseconds 500
$link = [E2E]::ChildWithText($settings, 'Uninstall…')
Shot 'uninstall-settings'
$asked = $false; $cancelKept = $false; $asked2 = $false; $doneShown = $false
# Opens the confirmation: a click sent to the link; if that doesn't take, the screen reader's way; then a real click.
function Open-Uninstall {
    foreach ($how in 'posted click', 'accessible', 'mouse') {
        [E2E]::SetForegroundWindow($settings) | Out-Null
        Start-Sleep -Milliseconds 300
        switch ($how) {
            'posted click' { [E2E]::PostClick($link) }
            'accessible' { $err = [E2E]::AccessibleClick($link); if ($err) { $null = Say "  accessible click: $err" } }
            'mouse' { [E2E]::ClickIn($link, 0.2, 0.5) }
        }
        for ($i = 0; $i -lt 10; $i++) {
            Start-Sleep -Milliseconds 300
            $b = [E2E]::FindWindow('#32770', 'GreekReFlow')
            if ($b -ne [IntPtr]::Zero) { $null = Say "  Uninstall opened by: $how"; return $b }
        }
        $null = Say "  Uninstall not opened by: $how; app windows: $([E2E]::WindowsOf($u.Id))"
    }
    return [IntPtr]::Zero
}
if ($link -ne [IntPtr]::Zero) {
    $box = Open-Uninstall
    $asked = $box -ne [IntPtr]::Zero
    Shot 'uninstall-confirm'
    if ($asked) { [E2E]::SetForegroundWindow($box) | Out-Null; Start-Sleep -Milliseconds 300; [E2E]::Tap(0x0D, $false) }   # Enter: No
    Start-Sleep -Seconds 2
    $cancelKept = -not $u.HasExited -and (Test-Path 'HKCU:\Software\GreekReFlow') -and (Test-Path $uExe) -and (Test-Path (Join-Path $appData 'kept-words.txt'))
    $box = Open-Uninstall
    $yes = if ($box -ne [IntPtr]::Zero) { [E2E]::ChildWithText($box, '&Yes') } else { [IntPtr]::Zero }
    $asked2 = $yes -ne [IntPtr]::Zero
    if ($asked2) { [E2E]::SetForegroundWindow($box) | Out-Null; Start-Sleep -Milliseconds 300; [E2E]::PressButton($yes) }
    Start-Sleep -Seconds 2
    $done = [E2E]::FindWindow('#32770', 'GreekReFlow')
    $doneShown = $done -ne [IntPtr]::Zero
    Shot 'uninstall-done'
    if ($doneShown) { [E2E]::SetForegroundWindow($done) | Out-Null; Start-Sleep -Milliseconds 300; [E2E]::Tap(0x0D, $false) }   # OK
}
for ($i = 0; $i -lt 30 -and (Test-Path $uExe); $i++) { Start-Sleep -Seconds 1 }
Start-Sleep -Seconds 2
$u.Refresh()
$gone = [ordered]@{
    'closed' = $u.HasExited
    'exe' = -not (Test-Path $uExe)
    'its folder' = -not (Test-Path $uApp)
    'settings' = -not (Test-Path 'HKCU:\Software\GreekReFlow')
    'startup' = $null -eq (Get-ItemProperty $runKey -ErrorAction SilentlyContinue).GreekReFlow
    'lists' = -not (Test-Path $appData)
}
$othersKept = Test-Path (Join-Path $uFolder 'not-ours.txt')
$ok = $asked -and $cancelKept -and $asked2 -and $doneShown -and $othersKept -and -not ($gone.Values -contains $false)
if ($ok) { $script:passed++ } else { $script:failed++ }
Say ("{0} Uninstall: link found {1}, asked {2}, Enter kept everything {3}, Yes asked {4}, done shown {5}; removed: {6}; folder around it kept {7}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })),
    ($link -ne [IntPtr]::Zero), $asked, $cancelKept, $asked2, $doneShown, (($gone.GetEnumerator() | ForEach-Object { "$($_.Key) $($_.Value)" }) -join ', '), $othersKept)
if (-not $ok -and (Test-Path $errors)) { Say "errors.txt after the uninstall check:"; Get-Content $errors | ForEach-Object { Say "  $_" } }
Get-Process | Where-Object { $_.ProcessName -like 'GreekReFlow*' } | Stop-Process -Force -ErrorAction SilentlyContinue
$size = (Get-Item $exe).Length
$zip = Join-Path $env:TEMP 'GreekReFlow-win-x64.zip'
Compress-Archive -Force -CompressionLevel Optimal $exe $zip
Say ("PERF files: GreekReFlow.exe {0:N1} MB, zipped {1:N1} MB" -f ($size / 1MB), ((Get-Item $zip).Length / 1MB))
Say "Passed $script:passed, failed $script:failed"
