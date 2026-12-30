# Opens the app on real Windows with a fake Windscribe CLI and checks the window. Meant for CI only.
param([string]$Exe)
$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This script writes to Program Files. Run it in CI only.' }
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes

$cli = 'C:\Program Files\Windscribe\windscribe-cli.exe'
if (-not (Test-Path $cli)) {
    New-Item -ItemType Directory -Force (Split-Path $cli) | Out-Null
    Add-Type -OutputType ConsoleApplication -OutputAssembly $cli -TypeDefinition @'
class P { static int Main(string[] a) {
    if (a.Length > 0 && a[0] == "locations") System.Console.Write("US East - New York - Empire\r\nUS Central - Dallas - Ranch\r\nUS West - Los Angeles - Pac\r\nCanada East - Toronto - The 6\r\n");
    return 0; } }
'@
}

$p = Start-Process (Resolve-Path $Exe) -PassThru
Start-Sleep 7
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$bitmap = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
[System.Drawing.Graphics]::FromImage($bitmap).CopyFromScreen(0, 0, 0, 0, $bitmap.Size)
$bitmap.Save("$PWD\$(Split-Path (Split-Path $Exe) -Leaf).png")

$p.Refresh()
if ($p.HasExited) { Write-Output "::error::The app closed with code $($p.ExitCode)"; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::RootElement
$mine = New-Object System.Windows.Automation.PropertyCondition ([System.Windows.Automation.AutomationElement]::ProcessIdProperty), $p.Id
$names = @($root.FindAll('Descendants', $mine) | ForEach-Object { $_.Current.Name } | Where-Object { $_ })
$cpu = $p.TotalProcessorTime.TotalMilliseconds; Start-Sleep 5; $p.Refresh()
$idle = [math]::Round($p.TotalProcessorTime.TotalMilliseconds - $cpu)
$memory = [math]::Round($p.PrivateMemorySize64 / 1MB)
$closed = $p.CloseMainWindow() -and $p.WaitForExit(5000)
if (-not $closed) { Stop-Process $p -Force }

$text = ($names -join ' | ') -replace '\s+', ' '
Write-Output "::notice::$Exe idle CPU $idle ms in 5 s, private memory $memory MB, closed $closed. Window: $($text.Substring(0, [math]::Min(900, $text.Length)))"
if ($names -notcontains 'Choose a city' -or -not $closed) { Write-Output "::error::$Exe did not open its main window correctly"; exit 1 }
