# Candidate compile helper. This script is not an installer.
# It does not launch Premiere, copy into Adobe folders, or change startup.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
  $fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
  $csc = Join-Path $fw 'csc.exe'
}
if (-not (Test-Path -LiteralPath $csc)) { throw 'csc .NET Framework 4.8 introuvable.' }
$wpf = Join-Path $fw 'WPF'
$windowsBase = Join-Path $wpf 'WindowsBase.dll'
$uiaClient = Join-Path $wpf 'UIAutomationClient.dll'
$uiaTypes = Join-Path $wpf 'UIAutomationTypes.dll'
foreach ($dll in @($windowsBase, $uiaClient, $uiaTypes)) {
  if (-not (Test-Path -LiteralPath $dll)) { throw "WPF assembly missing: $dll" }
}

$refs = @(
  '/r:System.dll',
  '/r:System.Core.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll',
  '/r:System.Xml.dll',
  "/r:$windowsBase",
  "/r:$uiaClient",
  "/r:$uiaTypes"
)

$app = @(
  (Join-Path $root 'Palette.cs'),
  (Join-Path $root 'AdobePresetIndex.cs'),
  (Join-Path $root 'NativeApply.cs'),
  (Join-Path $root 'NativeApplyPlanner.cs'),
  (Join-Path $root 'NativePlanner.cs'),
  (Join-Path $root 'Ocr.cs')
)

$candidateOut = Join-Path $root 'Searchouille.exe'
& $csc /nologo /t:winexe /platform:anycpu "/out:$candidateOut" @refs @app
if ($LASTEXITCODE -ne 0) { throw 'Compilation candidate failed.' }

$plannerOut = Join-Path $root 'NativeApplyPlannerTests.exe'
& $csc /nologo /t:exe /platform:anycpu "/out:$plannerOut" /r:System.dll /r:System.Core.dll (Join-Path $root 'NativeApplyPlanner.cs') (Join-Path $root 'NativeApplyPlannerTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Planner tests compile failed.' }

$nativeOut = Join-Path $root 'NativePlannerTests.exe'
& $csc /nologo /t:exe /platform:anycpu "/out:$nativeOut" @refs (Join-Path $root 'NativeApplyPlanner.cs') (Join-Path $root 'NativePlanner.cs') (Join-Path $root 'NativePlannerTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Native planner tests compile failed.' }

Write-Output 'Compiled candidate outputs in this directory only. Not installed. Premiere host QA is still required.'

