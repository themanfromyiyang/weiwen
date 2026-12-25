param([switch]$Test,[switch]$Smoke)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
# Reuse the product's build inputs, but never compile over the standard edition.
$compiler = Get-Item -Path "${env:ProgramFiles(x86)}\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe","$env:ProgramFiles\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
$driver=@()
if (!$compiler) {
    $driver=@(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName)
    if (!$driver) { throw 'No Roslyn compiler' }
    $compiler='dotnet'
}
$pf=[Environment]::GetFolderPath('ProgramFilesX86')
$winmd=(Get-ChildItem -Path "$pf\Windows Kits\10\UnionMetadata\10.*\Windows.winmd" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
$ref=Join-Path $pf 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
$rt=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$libs='mscorlib','System','System.Core','System.Xaml','WindowsBase','PresentationFramework','PresentationCore','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions','System.Xml','System.Configuration','Facades\System.Runtime','Facades\System.Runtime.InteropServices.WindowsRuntime','Facades\System.Runtime.InteropServices','System.Security'
$refs=foreach($lib in $libs) {
  $path=Join-Path $ref "$lib.dll"
  if (!(Test-Path $ref)) {
    $dll=(Split-Path $lib -Leaf)+".dll"
    $path=Join-Path $rt $dll
    if (!(Test-Path $path)) { $path=Join-Path "$rt\WPF" $dll }
  }
  "/r:$path"
}
$opts=@('/nologo','/nostdlib+','/noconfig','/langversion:latest','/platform:x64','/optimize+','/warn:4','/utf8output','/codepage:65001','/deterministic+','/unsafe+','/win32manifest:src\app.manifest',"/r:$winmd","/r:$rt\System.Runtime.WindowsRuntime.dll",'/resource:licenses\Jello-Physics.txt,Jello-Physics.License.txt')+$refs
$files=@(Get-ChildItem -Path 'src\*.cs','Experiment\Lab*.cs' | ForEach-Object FullName)
if (!(Test-Path 'build\WeiWen.ico')) { & .\build.ps1 -OnlyTools }
if ($Test) {
  & $compiler @driver @opts /target:exe /out:build\LabCheck.exe /main:WeiWen.LabCheck @files Experiment\Check.cs Experiment\GuideChecks.cs
  if ($LASTEXITCODE) {throw 'Test build failed'}
  if ($Smoke) { & .\build\LabCheck.exe --smoke } else { & .\build\LabCheck.exe }
  if ($LASTEXITCODE) {throw 'Lab checks failed'}
} else {
  & $compiler @driver @opts /target:winexe '/out:THERMIND 实验版.exe' /win32icon:build\WeiWen.ico /main:WeiWen.LabApp @files
  if ($LASTEXITCODE) {throw 'Build failed'}
  Get-Item -LiteralPath 'THERMIND 实验版.exe'
}
