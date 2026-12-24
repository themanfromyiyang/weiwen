[CmdletBinding()]
param([switch]$Test, [switch]$Preview, [switch]$OnlyTools, [switch]$DesktopCheck, [switch]$Stage, [string]$Compiler)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$kit = "\Windows Kits\10\UnionMetadata"
$pf = [Environment]::GetFolderPath('ProgramFilesX86')
if (!$Compiler) { $compiler = Get-Item -Path "$pf\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe","$env:ProgramFiles\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$driver=@()
if (!$compiler) {
    $driver=@(Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName)
    if (!$driver) { throw 'Cannot find Roslyn C# compiler.' }
    $compiler='dotnet'
}
$meta = Get-ChildItem -LiteralPath ($pf+$kit) -Directory | Where-Object { $_.Name -match '^\d+\.' } | Sort-Object { [Version]$_.Name } -Descending | Select-Object -First 1
if (!$meta) { throw 'A Windows 10/11 SDK is required to compile OCR support.' }
$winmd = Join-Path $meta.FullName 'Windows.winmd'
$ref = Join-Path $pf 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
$managed = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll'
$files = @(Get-ChildItem -LiteralPath 'src' -Filter '*.cs' | ForEach-Object FullName)
$testFiles = @(Get-ChildItem -LiteralPath 'tests' -Filter '*.cs' | ForEach-Object FullName)
$libs = 'mscorlib','System','System.Core','System.Xaml','WindowsBase','PresentationFramework','PresentationCore','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions','System.Xml','System.Configuration','Facades\System.Runtime','Facades\System.Runtime.InteropServices.WindowsRuntime','Facades\System.Runtime.InteropServices'
$libs += 'System.Security'
$refs = $libs | ForEach-Object { '/r:' + (Join-Path $ref "$_.dll") }
$refs += '/resource:licenses\Jello-Physics.txt,Jello-Physics.License.txt'
if (!(Test-Path $ref)) {
    $runtime = Split-Path $managed
    $refs = foreach ($lib in $libs) {
        $dll = (Split-Path $lib -Leaf) + ".dll"
        $path = Join-Path $runtime $dll
        if (!(Test-Path $path)) { $path = Join-Path "$runtime\WPF" $dll }
        "/r:$path"
    }
    $refs += "/resource:licenses\Jello-Physics.txt,Jello-Physics.License.txt"
}
$opts = @('/nologo','/nostdlib+','/noconfig','/target:exe','/langversion:latest','/platform:x64','/optimize+','/warn:4','/utf8output','/codepage:65001','/deterministic+','/unsafe+','/win32manifest:src\app.manifest',"/r:$winmd","/r:$managed") + $refs
New-Item -ItemType Directory -Force -Path 'build' | Out-Null
& $compiler @driver @opts /out:build\Checks.exe /main:WeiWen.Checks @files @testFiles
if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
& .\build\Checks.exe --icon
if ($LASTEXITCODE -ne 0) { throw 'Icon build failed.' }
if (!$OnlyTools) {
    $name = 'THERMIND.exe'
    if ($Stage) {
        New-Item -ItemType Directory -Force -Path 'build\next' | Out-Null
        $name = Join-Path 'build\next' $name
    }
    & $compiler @driver @opts /target:winexe "/out:$name" /win32icon:build\WeiWen.ico /main:WeiWen.Program @files
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
    Write-Host "Built $name"
}
if ($Test) {
    & .\build\Checks.exe --test
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed.' }
}
if ($Preview) {
    & .\build\Checks.exe --preview
    if ($LASTEXITCODE -ne 0) { throw 'Preview failed.' }
}
if ($DesktopCheck) {
    & $compiler @driver @opts /target:winexe /out:build\WeiWenCheck.exe /win32icon:build\WeiWen.ico /main:WeiWen.DeskCheck @files @testFiles
    if ($LASTEXITCODE -ne 0) { throw 'Desktop check build failed.' }
}
