# Opens the app on real Windows with a fake Windscribe CLI and checks the window. Meant for CI only.
param([string]$Exe)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This script writes to Program Files. Run it in CI only.' }
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes

Add-Type 'public class Mouse {
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern void mouse_event(uint f, uint x, uint y, uint d, int e); }'

$cli = 'C:\Program Files\Windscribe\windscribe-cli.exe'
if (-not (Test-Path $cli)) {
    New-Item -ItemType Directory -Force (Split-Path $cli) | Out-Null
    Add-Type -OutputType ConsoleApplication -OutputAssembly $cli -TypeDefinition @'
class P { static int Main(string[] a) {
    if (a.Length > 0 && a[0] == "locations") System.Console.Write("US East - New York - Empire\r\nUS Central - Dallas - Ranch\r\nUS West - Los Angeles - Pac\r\nCanada East - Toronto - The 6\r\n");
    return 0; } }
'@
}

# Dallas is remembered from last time, and any existing .exe stands in for Riot Client.
$settings = "$env:LOCALAPPDATA\VPNPotz\settings.txt"
New-Item -ItemType Directory -Force (Split-Path $settings) | Out-Null
Set-Content $settings "location=US Central - Dallas - Ranch", "riot=C:\Windows\System32\where.exe"

$p = Start-Process (Resolve-Path $Exe) -PassThru
Start-Sleep 7
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
[System.Drawing.Graphics]::FromImage($bitmap).CopyFromScreen(0, 0, 0, 0, $bitmap.Size)
$bitmap.Save("$PWD\$(Split-Path (Split-Path $Exe) -Leaf).png")

#TEMP
$ms = New-Object System.IO.MemoryStream; $bitmap.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
$b = [Convert]::ToBase64String($ms.ToArray()); for ($i = 0; $i -lt $b.Length; $i += 4000) { Write-Output "IMG:$($b.Substring($i, [math]::Min(4000, $b.Length - $i)))" }
#END
$p.Refresh()
if ($p.HasExited) { Write-Output "::error::The app closed with code $($p.ExitCode)"; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::RootElement
$mine = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id
$names = @($root.FindAll('Descendants', $mine) | ForEach-Object { $_.Current.Name } | Where-Object { $_ })
$cpu = $p.TotalProcessorTime.TotalMilliseconds; Start-Sleep 5; $p.Refresh()
$idle = [math]::Round($p.TotalProcessorTime.TotalMilliseconds - $cpu)
$memory = [math]::Round($p.PrivateMemorySize64 / 1MB)

# The fake VPN cannot change the IP, so Riot must not open.
$result = ''
$button = $root.FindAll('Descendants', $mine) | Where-Object { $_.Current.Name -eq 'Connect and open Riot' } | Select-Object -First 1
if ($button) {
    $spot = $button.Current.BoundingRectangle
    [Mouse]::SetCursorPos($spot.X + $spot.Width / 2, $spot.Y + $spot.Height / 2) | Out-Null
    [Mouse]::mouse_event(2, 0, 0, 0, 0); [Mouse]::mouse_event(4, 0, 0, 0, 0)
    for ($i = 0; $i -lt 40 -and -not $result; $i++) {
        Start-Sleep 1
        $result = $root.FindAll('Descendants', $mine) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -match 'Riot was not opened|Could not' } | Select-Object -First 1
    }
}
$closed = $p.CloseMainWindow() -and $p.WaitForExit(5000)
if (-not $closed) { Stop-Process $p -Force }

$text = ($names -join ' | ') -replace '\s+', ' '
Write-Output "::notice::$Exe idle CPU $idle ms in 5 s, private memory $memory MB, closed $closed, connect said '$result'. Window: $($text.Substring(0, [math]::Min(900, $text.Length)))"
if ($names -notcontains 'Log in from Dallas' -or $result -notmatch 'IP did not change' -or -not $closed) { Write-Output "::error::$Exe did not behave as expected"; exit 1 }
