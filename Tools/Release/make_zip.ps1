# Makes the release zip with the Explorer compressor (same engine as right-click > "Compresser dans un fichier ZIP"),
# then checks it with a different tool (.NET ZipFile). Never use tar from Git Bash: it writes a tar named .zip.
#   powershell -ExecutionPolicy Bypass -File Tools\Release\make_zip.ps1 -Version 0.1.0
param([Parameter(Mandatory = $true)][string]$Version, [int]$TimeoutMinutes = 20)
$ErrorActionPreference = 'Stop'
$builds = Join-Path $PSScriptRoot '..\..\GTA_CASABLANCA\Builds' | Resolve-Path | Select-Object -ExpandProperty Path
$src = Join-Path $builds 'TaxiRouge'
$final = Join-Path $builds "TaxiRouge_${Version}_Windows.zip"
$zip = Join-Path $builds "TaxiRouge_${Version}_Windows.partial.zip"
if (-not (Test-Path (Join-Path $src 'TaxiRouge.exe'))) { throw "No build in $src" }
$items = @(Get-ChildItem -LiteralPath $src | Where-Object { $_.Name -notlike '*DontShipItWithYourGame*' -and $_.Name -notlike '*DoNotShip*' })
$files = @($items | ForEach-Object { if ($_.PSIsContainer) { Get-ChildItem -LiteralPath $_.FullName -Recurse -File -Force } else { $_ } })
$bytes = ($files | Measure-Object Length -Sum).Sum

Add-Type -AssemblyName System.IO.Compression.FileSystem
# An empty zip is just its 22-byte end record; the shell then compresses into it.
[IO.File]::WriteAllBytes($zip, [byte[]](@(0x50, 0x4B, 5, 6) + (@(0) * 18)))
$folder = (New-Object -ComObject Shell.Application).NameSpace($zip)
$deadline = (Get-Date).AddMinutes($TimeoutMinutes)
function Wait-Entry([string]$Name) {
    # CopyHere is asynchronous: an item is done when the shell lists it and the file can be opened exclusively.
    while ($true) {
        if ((Get-Date) -gt $deadline) { throw "Compression timed out on $Name" }
        Start-Sleep -Milliseconds 300
        if ($null -eq $folder.ParseName($Name)) { continue }
        try { $h = [IO.File]::Open($zip, 'Open', 'Read', 'None'); $h.Close(); return } catch { }
    }
}
foreach ($i in $items) { $folder.CopyHere($i.FullName, 0x614); Wait-Entry $i.Name }

# Independent check: real zip signature, same files, same sizes, every byte readable with a matching SHA-256.
$sig = New-Object byte[] 4; $fs = [IO.File]::OpenRead($zip); [void]$fs.Read($sig, 0, 4); $fs.Close()
if ([BitConverter]::ToString($sig) -ne '50-4B-03-04') { throw 'Not a zip (wrong signature)' }
$sha = [Security.Cryptography.SHA256]::Create()
$z = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $entries = @{}; foreach ($e in $z.Entries) { if ($e.Name) { $entries[$e.FullName.Replace('\', '/')] = $e } }
    if ($entries.Count -ne $files.Count) { throw "File count differs: zip $($entries.Count), build $($files.Count)" }
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($src.Length + 1).Replace('\', '/')
        $e = $entries[$rel]; if ($null -eq $e) { throw "Missing in zip: $rel" }
        $s = $e.Open(); $a = [BitConverter]::ToString($sha.ComputeHash($s)); $s.Close()
        $s = [IO.File]::OpenRead($f.FullName); $b = [BitConverter]::ToString($sha.ComputeHash($s)); $s.Close()
        if ($a -ne $b) { throw "Content differs: $rel" }
    }
} finally { $z.Dispose() }
Move-Item -LiteralPath $zip -Destination $final -Force
"OK $final"
"files=$($files.Count) uncompressed=$bytes zip_bytes=$((Get-Item -LiteralPath $final).Length)"
