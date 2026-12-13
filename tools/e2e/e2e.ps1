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

# --- First run: the welcome window. The keyboard fix is first and already chosen: Enter keeps it ---
function FirstRun($name, $keys, $expected) {
    Set-GreekFlow 'Greeklish' $true
    Remove-ItemProperty 'HKCU:\Software\GreekReFlow' Mode
    $gf = Start-Process $exe -PassThru
    Start-Sleep -Seconds 3
    Shot "$name"
    foreach ($k in $keys) { [E2E]::Tap($k, $false); Start-Sleep -Milliseconds 300 }
    if ($keys.Count -gt 0) { Shot "$name-chosen" }
    [E2E]::Tap(0x0D, $false)   # Enter: Got it
    Start-Sleep -Seconds 3
    $mode = (Get-ItemProperty 'HKCU:\Software\GreekReFlow').Mode
    $ok = $mode -eq $expected
    if ($ok) { $script:passed++ } else { $script:failed++ }
    Say ("{0} First run, {1}: mode {2} (expected {3}); {4}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name, $mode, $expected, (Memory $gf))
    Stop-GreekFlow $gf
}
FirstRun 'welcome' @() 'KeyboardFix'
FirstRun 'welcome-greeklish' @(0x28) 'Greeklish'   # Down: the second option
$pad.Process.Kill()

$errors = Join-Path $env:APPDATA 'GreekReFlow\errors.txt'
if (Test-Path $errors) { Say "errors.txt:"; Get-Content $errors | ForEach-Object { Say "  $_" } } else { Say "No errors logged" }
$size = (Get-Item $exe).Length
$zip = Join-Path $env:TEMP 'GreekReFlow-win-x64.zip'
Compress-Archive -Force -CompressionLevel Optimal $exe $zip
Say ("PERF files: GreekReFlow.exe {0:N1} MB, zipped {1:N1} MB" -f ($size / 1MB), ((Get-Item $zip).Length / 1MB))
Say "Passed $script:passed, failed $script:failed"
