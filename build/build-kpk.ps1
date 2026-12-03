param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Resolve-Path (Join-Path $scriptDir "..")
$projDir = Join-Path $root "KiloLedger\KiloLedger"
$outDir = Join-Path $projDir "bin\$Configuration"
$objDir = Join-Path $projDir "obj\$Configuration"
$cfDir = Join-Path $root "build\cf35\WindowsCE"

New-Item -ItemType Directory -Force -Path $outDir | Out-Null
New-Item -ItemType Directory -Force -Path $objDir | Out-Null

$csc = @(
    "${env:ProgramFiles}\Microsoft.NET\Framework\v3.5\csc.exe",
    "${env:ProgramFiles(x86)}\Microsoft.NET\Framework\v3.5\csc.exe",
    "C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

if (-not $csc) {
    $csc = Get-ChildItem @("C:\Windows\Microsoft.NET\Framework64", "C:\Windows\Microsoft.NET\Framework") `
        -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match "v3\.5" } |
        Select-Object -ExpandProperty FullName | Select-Object -First 1
}
if (-not $csc) { throw "csc.exe v3.5 not found" }

$resgen = @(
    "${env:ProgramFiles}\Microsoft SDKs\Windows\v6.0A\Bin\ResGen.exe",
    "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\ResGen.exe",
    "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.7.2 Tools\ResGen.exe",
    "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.6.1 Tools\ResGen.exe",
    "${env:ProgramFiles(x86)}\Microsoft SDKs\Windows\v8.1A\bin\NETFX 4.5.1 Tools\ResGen.exe"
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

if (-not $resgen) {
    $resgen = Get-ChildItem @("${env:ProgramFiles}\Microsoft SDKs", "${env:ProgramFiles(x86)}\Microsoft SDKs", "${env:ProgramFiles(x86)}\Microsoft Visual Studio") `
        -Recurse -Filter ResGen.exe -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $resgen) { throw "ResGen.exe not found" }

$refNames = @(
    "mscorlib.dll", "System.dll", "System.Core.dll", "System.Data.dll",
    "System.Drawing.dll", "System.Windows.Forms.dll", "System.Xml.dll",
    "System.Xml.Linq.dll", "Microsoft.Windowsce.Forms.dll"
)

$refs = @()
foreach ($name in $refNames) {
    $p = Join-Path $cfDir $name
    if (-not (Test-Path $p)) { throw "Missing CF ref: $p" }
    $refs += $p
}

$formResx = Join-Path $projDir "Form1.resx"
$formResources = Join-Path $objDir "CarExpenses.Form1.resources"
$rg1 = Start-Process -FilePath $resgen -ArgumentList "`"$formResx`" `"$formResources`"" -Wait -PassThru -NoNewWindow
if ($rg1.ExitCode -ne 0) { throw "ResGen Form1.resx failed" }

$propResx = Join-Path $projDir "Properties\Resources.resx"
$propResources = Join-Path $objDir "KiloLedger.Properties.Resources.resources"
$rg2 = Start-Process -FilePath $resgen -ArgumentList "`"$propResx`" `"$propResources`"" -Wait -PassThru -NoNewWindow
if ($rg2.ExitCode -ne 0) { throw "ResGen Resources.resx failed" }

$sources = @(
    (Join-Path $projDir "Form1.cs"),
    (Join-Path $projDir "Form1.Designer.cs"),
    (Join-Path $projDir "Form1.Records.cs"),
    (Join-Path $projDir "Form1.Features.cs"),
    (Join-Path $projDir "Form1.Summary.cs"),
    (Join-Path $projDir "Form1.Sync.cs"),
    (Join-Path $projDir "CarsMeta.cs"),
    (Join-Path $projDir "RecordTemplates.cs"),
    (Join-Path $projDir "DateReminders.cs"),
    (Join-Path $projDir "CarNotes.cs"),
    (Join-Path $projDir "DataStore.cs"),
    (Join-Path $projDir "DataStore.Categories.cs"),
    (Join-Path $projDir "DataStore.SyncNet.cs"),
    (Join-Path $projDir "EntryEditorForm.cs"),
    (Join-Path $projDir "RecordIds.cs"),
    (Join-Path $projDir "DuplicateFinder.cs"),
    (Join-Path $projDir "CarCompare.cs"),
    (Join-Path $projDir "PeriodCompare.cs"),
    (Join-Path $projDir "PeriodReport.cs"),
    (Join-Path $projDir "ForecastInsights.cs"),
    (Join-Path $projDir "DataIntegrity.cs"),
    (Join-Path $projDir "ToSettings.cs"),
    (Join-Path $projDir "SyncCrypto.cs"),
    (Join-Path $projDir "SyncMerge.cs"),
    (Join-Path $projDir "SyncOptionsForm.cs"),
    (Join-Path $projDir "Program.cs"),
    (Join-Path $projDir "Localization.cs"),
    (Join-Path $projDir "Properties\AssemblyInfo.cs"),
    (Join-Path $projDir "Properties\Resources.Designer.cs")
)

$outExe = Join-Path $outDir "KiloLedger.exe"
$icon = Join-Path $projDir "KiloLedger.ico"
$rsp = Join-Path $objDir "KiloLedger.csc.rsp"
$define = "TRACE;PocketPC"
if ($Configuration -eq "Debug") { $define = "DEBUG;TRACE;PocketPC" }

function Q([string]$path) {
    if ($path -match '\s') { return '"' + $path + '"' }
    return $path
}

function QRes([string]$path, [string]$name) {
    return "/resource:" + (Q $path) + "," + $name
}

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add("/nologo")
$lines.Add("/nostdlib+")
$lines.Add("/target:winexe")
$lines.Add("/platform:anycpu")
$lines.Add("/optimize+")
$lines.Add("/define:$define")
$lines.Add("/out:" + (Q $outExe))
$lines.Add("/win32icon:" + (Q $icon))
$lines.Add((QRes $formResources "CarExpenses.Form1.resources"))
$lines.Add((QRes $propResources "KiloLedger.Properties.Resources.resources"))
$lines.Add((QRes (Join-Path $projDir "SeedData\Repairs.seed") "KiloLedger.SeedData.Repairs.seed"))
$lines.Add((QRes (Join-Path $projDir "SeedData\Utilities.seed") "KiloLedger.SeedData.Utilities.seed"))
$lines.Add((QRes (Join-Path $projDir "SeedData\Vehicles.seed") "KiloLedger.SeedData.Vehicles.seed"))
$lines.Add((QRes (Join-Path $projDir "resources\strings.ru.json") "strings.ru.json"))
$lines.Add((QRes (Join-Path $projDir "resources\strings.en.json") "strings.en.json"))
$lines.Add((QRes (Join-Path $projDir "resources\strings.es.json") "strings.es.json"))
$lines.Add((QRes (Join-Path $projDir "resources\strings.fr.json") "strings.fr.json"))
$lines.Add((QRes (Join-Path $projDir "resources\strings.de.json") "strings.de.json"))

foreach ($r in $refs) { $lines.Add("/r:" + (Q $r)) }
foreach ($s in $sources) { $lines.Add((Q $s)) }

[System.IO.File]::WriteAllLines($rsp, $lines)

$p = Start-Process -FilePath $csc -ArgumentList "/noconfig `"@$rsp`"" -Wait -PassThru -NoNewWindow
if ($p.ExitCode -ne 0) { throw "KPK build failed with exit $($p.ExitCode)" }
Write-Host "Successfully built $outExe"
