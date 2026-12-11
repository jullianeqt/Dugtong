<#
.SYNOPSIS
    Rebuilds wwwroot/data/hospitals-metro-manila.json (hospitals and blood banks in Metro Manila) from OpenStreetMap.

.DESCRIPTION
    Queries an Overpass API endpoint for amenity=hospital and healthcare=blood_donation|blood_bank inside the
    Metro Manila box (lat 14.34-14.79, lng 120.90-121.14, the same box as Data/MetroManilaCities.cs) and writes a
    compact JSON file that the /Hospitals page loads and filters in the browser. Each place is one row:
    [name, lat, lng, kind, address, phone, emergency], where kind is "h" (hospital) or "b" (blood bank) and
    emergency is 1 when tagged emergency=yes.
    Data: (c) OpenStreetMap contributors, ODbL 1.0. Works in Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/Update-HospitalData.ps1 -Endpoint https://maps.mail.ru/osm/tools/overpass/api/interpreter
#>
[CmdletBinding()]
param(
    [string]$Endpoint = 'https://overpass-api.de/api/interpreter',
    # Defaults to ..\wwwroot\data\hospitals-metro-manila.json (set below: $PSScriptRoot is empty in param defaults on 5.1).
    [string]$OutFile = '',
    # Allow writing fewer than half as many places as the existing file has (e.g. after shrinking the box).
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
if (-not $OutFile) { $OutFile = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\wwwroot\data\hospitals-metro-manila.json' }
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$inv = [Globalization.CultureInfo]::InvariantCulture

# Keep in sync with Data/MetroManilaCities.cs (MinLatitude, MaxLatitude, MinLongitude, MaxLongitude).
$box = @{ MinLat = 14.34; MaxLat = 14.79; MinLng = 120.90; MaxLng = 121.14 }
$bbox = '{0},{1},{2},{3}' -f $box.MinLat.ToString($inv), $box.MinLng.ToString($inv), $box.MaxLat.ToString($inv), $box.MaxLng.ToString($inv)
$query = "[out:json][timeout:60];(nwr[""amenity""=""hospital""]($bbox);nwr[""healthcare""~""^(blood_donation|blood_bank)`$""]($bbox););out center tags;"
# Read the body as UTF-8 ourselves: Windows PowerShell 5.1 decodes responses without a charset as ISO-8859-1.
$raw = Invoke-WebRequest -Uri $Endpoint -Method Post -Body @{ data = $query } -TimeoutSec 180 -UseBasicParsing
$response = [Text.Encoding]::UTF8.GetString($raw.RawContentStream.ToArray()) | ConvertFrom-Json
if ($null -eq $response.elements) { throw "The Overpass response from $Endpoint has no 'elements'." }
# Overpass reports timeouts and out-of-memory as HTTP 200 with a 'remark' and partial results: never save those.
if ($response.remark) { throw "Overpass ($Endpoint) did not finish: $($response.remark)" }

function Get-Tag($tags, [string]$name) {
    $value = $tags.$name
    if ($null -eq $value) { return '' }
    return ([string]$value).Trim()
}

# Decimal, not double: ConvertTo-Json writes a double's full round-trip form (16.401979999999998).
function Get-Coordinate([double]$value) {
    return [math]::Round([decimal]$value, 5)
}

$bloodNamePattern = '(?i)\b(blood\s*(bank|center|centre|service)|red\s*cross)\b'
$rows = New-Object System.Collections.Generic.List[object]

foreach ($el in $response.elements) {
    $tags = $el.tags
    if ($null -eq $tags) { continue }
    $name = Get-Tag $tags 'name'
    if (-not $name) { continue }

    if ($null -ne $el.lat) { $lat = [double]$el.lat; $lng = [double]$el.lon }
    elseif ($null -ne $el.center) { $lat = [double]$el.center.lat; $lng = [double]$el.center.lon }
    else { continue }
    # A large site can match the box while its centre lies just outside: keep only centres inside.
    if ($lat -lt $box.MinLat -or $lat -gt $box.MaxLat -or $lng -lt $box.MinLng -or $lng -gt $box.MaxLng) { continue }

    $healthcare = Get-Tag $tags 'healthcare'
    $kind = if ($healthcare -eq 'blood_donation' -or $healthcare -eq 'blood_bank' -or $name -match $bloodNamePattern) { 'b' } else { 'h' }

    $street = ('{0} {1}' -f (Get-Tag $tags 'addr:housenumber'), (Get-Tag $tags 'addr:street')).Trim()
    $city = Get-Tag $tags 'addr:city'
    if (-not $city) { $city = Get-Tag $tags 'addr:municipality' }
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($part in @($street, $city, (Get-Tag $tags 'addr:province'))) {
        if ($part -and -not ($parts | Where-Object { $_ -ieq $part })) { $parts.Add($part) }
    }
    $address = $parts -join ', '

    $phone = Get-Tag $tags 'phone'
    if (-not $phone) { $phone = Get-Tag $tags 'contact:phone' }
    if ($phone) { $phone = $phone.Split(';')[0].Trim() }

    $emergency = if ((Get-Tag $tags 'emergency') -eq 'yes') { 1 } else { 0 }

    $rows.Add(@($name, (Get-Coordinate $lat), (Get-Coordinate $lng), $kind, $address, $phone, $emergency))
}

# Stable order (name, then latitude) keeps diffs small between runs.
$sorted = $rows.ToArray()
[Array]::Sort($sorted, [Comparison[object]] {
    param($a, $b)
    $c = [StringComparer]::OrdinalIgnoreCase.Compare($a[0], $b[0])
    if ($c -ne 0) { return $c }
    return $a[1].CompareTo($b[1])
})

# OSM sometimes maps one place twice (a node and the building outline). Merge rows with the same name less than
# 200 m apart, keeping whichever address and phone are filled in. Same-name branches farther apart stay separate.
$places = New-Object System.Collections.Generic.List[object]
foreach ($row in $sorted) {
    $twin = $null
    for ($i = $places.Count - 1; $i -ge 0 -and $places[$i][0] -ieq $row[0]; $i--) {
        $dLat = ([double]$places[$i][1] - [double]$row[1]) * 111.32
        $dLng = ([double]$places[$i][2] - [double]$row[2]) * 111.32 * [math]::Cos([double]$row[1] * [math]::PI / 180)
        if ([math]::Sqrt($dLat * $dLat + $dLng * $dLng) -lt 0.2) { $twin = $places[$i]; break }
    }
    if ($null -eq $twin) { $places.Add($row); continue }
    if ($row[3] -eq 'b') { $twin[3] = 'b' }
    if (-not $twin[4]) { $twin[4] = $row[4] }
    if (-not $twin[5]) { $twin[5] = $row[5] }
    if ($row[6] -eq 1) { $twin[6] = 1 }
}

$payload = [ordered]@{
    source    = "$([char]0x00A9) OpenStreetMap contributors, ODbL 1.0"   # (c) as a char: 5.1 reads BOM-less scripts as ANSI
    generated = (Get-Date).ToString('yyyy-MM-dd', $inv)
    fields    = @('name', 'lat', 'lng', 'kind', 'address', 'phone', 'emergency')
    places    = $places.ToArray()
}
if ($places.Count -eq 0) { throw "No places in the Overpass response from $Endpoint; $OutFile was not changed." }

$OutFile = [IO.Path]::GetFullPath($OutFile)
# A mirror with a stale or incomplete database can answer without a remark. Refuse a sudden drop in size.
if (-not $Force -and (Test-Path -LiteralPath $OutFile)) {
    $existing = @(([IO.File]::ReadAllText($OutFile, [Text.Encoding]::UTF8) | ConvertFrom-Json).places).Count
    if ($places.Count * 2 -lt $existing) {
        throw "Only $($places.Count) places from $Endpoint, but $OutFile has $existing. Try another endpoint, or pass -Force if the drop is expected; the file was not changed."
    }
}
$json = ConvertTo-Json -InputObject $payload -Compress -Depth 5
$dir = Split-Path -Parent $OutFile
if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
[IO.File]::WriteAllText($OutFile, $json, (New-Object Text.UTF8Encoding($false)))

"$($places.Count) places written to $OutFile ($($sorted.Count - $places.Count) duplicates merged)"
