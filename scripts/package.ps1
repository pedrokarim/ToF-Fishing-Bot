param([string]$Tag)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot -Parent)
$project = 'ToF_Fishing_Bot/ToF_Fishing_Bot.csproj'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$' -or ($Tag -and $Tag -cne "v$version")) {
    throw "Le tag doit correspondre à la version v$version du projet."
}

dotnet run --project Checks -c Release
$folder = Join-Path $PWD "artifacts/build-$([guid]::NewGuid())"
$archive = Join-Path $PWD "artifacts/ToF-Fishing-Bot-$version-win-x64.zip"
dotnet publish $project -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $folder
Copy-Item -LiteralPath LICENSE.txt -Destination $folder

foreach ($name in 'ToF_Fishing_Bot.exe','OpenCvSharpExtern.dll','coreclr.dll','PresentationFramework.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $folder $name))) { throw "Fichier absent : $name" }
}
if (Get-ChildItem $folder -Recurse -Force -File | Where-Object Name -Match '^(settings\.json|\.env.*|.*\.(log|pdb|dmp))$') {
    throw "Un fichier local figure dans la publication."
}
if (Test-Path $archive) { throw "L’archive existe déjà dans artifacts." }
[IO.Compression.ZipFile]::CreateFromDirectory($folder, $archive)
$hash = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $archive -Leaf)" | Set-Content "$archive.sha256" -Encoding ascii
Write-Output $archive
