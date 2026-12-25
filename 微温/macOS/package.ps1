param([string]$Dotnet="dotnet",[string]$Signer="rcodesign",[string]$Feed="",[string]$Output="$PSScriptRoot/../build/Mac")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
./share.ps1
$opts=@('-p:DisableTransitiveFrameworkReferenceDownloads=true')
if($Feed){$opts+=@('-s',$Feed)}
& $Dotnet restore @opts
if($LASTEXITCODE){throw 'Restore failed'}
$project=([xml](Get-Content -Raw Weiwen.csproj)).Project.PropertyGroup
$version=$project.Version
$name=$project.AssemblyName
if(!$version -or !(Select-String -Path Info.plist -SimpleMatch "<key>CFBundleShortVersionString</key><string>$version</string>")){throw 'Version mismatch between Info.plist and Weiwen.csproj'}
if(!$name -or !(Select-String -Path Info.plist -CaseSensitive -SimpleMatch "<key>CFBundleExecutable</key><string>$name</string>")){throw 'Executable name mismatch between Info.plist and Weiwen.csproj'}
foreach($rid in 'osx-arm64','osx-x64'){
    $app=Join-Path $Output "$rid/$name.app"
    if(Test-Path $app){throw "Use a fresh output directory: $app"}
    $bin=Join-Path $app 'Contents/MacOS'
    $res=Join-Path $app 'Contents/Resources'
    New-Item -ItemType Directory -Force -Path $bin,$res | Out-Null
    & $Dotnet publish -r $rid -c Release --no-restore --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o $bin
    if($LASTEXITCODE){throw 'Publish failed'}
    Copy-Item Info.plist -Destination "$app/Contents"
    Copy-Item Weiwen.icns -Destination "$res/$name.icns"
    Copy-Item ../licenses/* -Destination $res
    if($IsMacOS){
        & /usr/bin/codesign --force --deep --sign - $app
    }else{
        & $Signer sign $app
    }
    if($LASTEXITCODE){throw 'Signing failed'}
    $zip=Join-Path $Output "$name-$version-$rid.zip"
    if($IsMacOS){ & /usr/bin/ditto -c -k --keepParent $app $zip }
    else{
        # Preserve the Unix executable mode when a Windows host writes the Mac archive.
        $out=[IO.Compression.ZipFile]::Open($zip,[IO.Compression.ZipArchiveMode]::Create)
        try{
            foreach($f in Get-ChildItem -LiteralPath $app -File -Force -Recurse){
                $path="$name.app/"+[IO.Path]::GetRelativePath($app,$f.FullName).Replace('\','/')
                $entry=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($out,$f.FullName,$path)
                $entry.ExternalAttributes=if($f.Name -in $name,'createdump' -or $f.Extension -eq '.dylib'){0x81ED0000}else{0x81A40000}
            }
        }finally{$out.Dispose()}
        $bytes=[IO.File]::ReadAllBytes($zip)
        $end=$bytes.Length-22
        if([BitConverter]::ToUInt32($bytes,$end) -ne 0x06054b50){throw 'ZIP footer'}
        $i=[BitConverter]::ToUInt32($bytes,$end+16)
        while($i -lt $end){
            if([BitConverter]::ToUInt32($bytes,$i) -ne 0x02014b50){throw 'ZIP directory'}
            $bytes[$i+5]=3
            $i+=46+[BitConverter]::ToUInt16($bytes,$i+28)+[BitConverter]::ToUInt16($bytes,$i+30)+[BitConverter]::ToUInt16($bytes,$i+32)
        }
        [IO.File]::WriteAllBytes($zip,$bytes)
    }
}
