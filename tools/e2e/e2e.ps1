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

$exe = Join-Path (Get-Location) 'publish\GreekFlow.exe'
$appData = Join-Path $env:APPDATA 'GreekFlow'

function Set-GreekFlow($mode, $firstRun = $false) {
    $key = 'HKCU:\Software\GreekFlow'
    New-Item -Force $key | Out-Null
    Set-ItemProperty $key Mode $mode
    Set-ItemProperty $key Sounds 0 -Type DWord
    Set-ItemProperty $key CheckForUpdates 0 -Type DWord
    Set-ItemProperty $key GettingStartedShown ([int](-not $firstRun)) -Type DWord
    Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $appData 'kept-words.txt')
}

function Start-GreekFlow {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $exe -PassThru
    Start-Sleep -Seconds 4
    $p.Refresh()
    return $p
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
    "{0:N1} MB private, {1:N1} MB working set, CPU {2:N0} ms" -f ($p.PrivateMemorySize64 / 1MB), ($p.WorkingSet64 / 1MB), $p.TotalProcessorTime.TotalMilliseconds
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
    @('Greek with English words', $EN, 'St;eile mou to report m;exri a;yrio. ', 'Στείλε μου το report μέχρι αύριο. ', '0408'),
    @('Greek with English words, Greek first', $GR, 'To email to ;esteila ston N;iko. ', 'Το email το έστειλα στον Νίκο. ', '0408'),
    @('Capitals', $EN, 'KALHMERA ', 'ΚΑΛΗΜΕΡΑ ', '0408'),
    @('Colon on the Greek keyboard', $GR, 'Email: hi ', 'Email: hi ', '0409'),
    @('Contractions on the Greek keyboard', $GR, "I'm sure it's fine ", "I'm sure it's fine ", '0409'),
    @('Address left alone', $EN, 'nikos@site.gr ', 'nikos@site.gr ', '0409'),
    @('Password-like left alone', $EN, 'kalhmera123 ', 'kalhmera123 ', '0409'),
    @('Undo with Backspace twice', $EN, "kalhm;era `b`b", 'kalhm;era', '0409'),
    @('Double Shift swaps', $EN, 'Tsasakow §', 'Τσασακος ', '0408'),
    @('Enter ends a line', $EN, "ti k;aneiwq`nkal;a ", "τι κάνεις;`r`nκαλά ", '0408')
)

# --- Keyboard fix mode ---
Set-GreekFlow 'KeyboardFix'
$gf = Start-GreekFlow
Say "Keyboard fix mode after start: $(Memory $gf)"
$pad = Open-Notepad
Say "Notepad edit box: $($pad.Edit)"
$cpuBefore = $gf.TotalProcessorTime
foreach ($c in $cases) { Check $pad $c[0] $c[1] $c[2] $c[3] $c[4] }
$gf.Refresh()
$cpu = ($gf.TotalProcessorTime - $cpuBefore).TotalMilliseconds
Say ("Keyboard fix mode after typing {0} keys: {1}; {2:N3} ms CPU per key" -f $script:keys, (Memory $gf), ($cpu / $script:keys))

# Fast typing: 8 ms between keys.
[E2E]::KeyDelay = 8
Check $pad 'Fast: Greek typed on English' $EN 'kalhm;era ti k;aneiwq ua se p;arv thl;efvno ' 'καλημέρα τι κάνεις; θα σε πάρω τηλέφωνο ' '0408'
Check $pad 'Fast: mixed' $EN 'St;eile mou to report m;exri a;yrio. ' 'Στείλε μου το report μέχρι αύριο. ' '0408'
[E2E]::KeyDelay = 40
Check $pad 'Mixed again, for the screenshot' $EN 'St;eile mou to report m;exri a;yrio. Thanks! ' 'Στείλε μου το report μέχρι αύριο. Thanks! ' '0409'
Shot 'notepad-keyboard-fix'
Stop-GreekFlow $gf

# --- Greeklish mode, for comparison ---
Set-GreekFlow 'Greeklish'
$gf = Start-GreekFlow
Say "Greeklish mode after start: $(Memory $gf)"
$cpuBefore = $gf.TotalProcessorTime
$script:keys = 0
Check $pad 'Greeklish' $EN 'kalimera ti kaneis; tha se paro tilefono ' 'καλημέρα τι κάνεις; θα σε πάρω τηλέφωνο ' '0409'
Check $pad 'Greeklish 2' $EN 'steile mou to arxeio mexri avrio. ' 'στείλε μου το αρχείο μέχρι αύριο. ' '0409'
$gf.Refresh()
$cpu = ($gf.TotalProcessorTime - $cpuBefore).TotalMilliseconds
Say ("Greeklish mode after typing {0} keys: {1}; {2:N3} ms CPU per key" -f $script:keys, (Memory $gf), ($cpu / $script:keys))
Stop-GreekFlow $gf

# --- First run: the welcome window, then pick the second mode with the keyboard ---
Set-GreekFlow 'Greeklish' $true
Remove-ItemProperty 'HKCU:\Software\GreekFlow' Mode
$gf = Start-Process $exe -PassThru
Start-Sleep -Seconds 3
Shot 'welcome'
[E2E]::Tap(0x28, $false)   # Down: the second option
Start-Sleep -Milliseconds 300
Shot 'welcome-second-option'
[E2E]::Tap(0x0D, $false)   # Enter: Got it
Start-Sleep -Seconds 3
$mode = (Get-ItemProperty 'HKCU:\Software\GreekFlow').Mode
Say "First run: mode chosen with the keyboard = $mode; $(Memory $gf)"
Stop-GreekFlow $gf
$pad.Process.Kill()

$errors = Join-Path $env:APPDATA 'GreekFlow\errors.txt'
if (Test-Path $errors) { Say "errors.txt:"; Get-Content $errors | ForEach-Object { Say "  $_" } } else { Say "No errors logged" }
Say "Passed $script:passed, failed $script:failed"
