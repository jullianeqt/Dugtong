<#
.SYNOPSIS
    Rebuilds wwwroot/data/hospitals-ph.json (hospitals and blood banks in the Philippines) from OpenStreetMap.

.DESCRIPTION
    Queries an Overpass API endpoint for amenity=hospital and healthcare=blood_donation|blood_bank inside the
    Philippines (OSM relation 443174) and writes a compact JSON file that the /Hospitals page loads and filters
    in the browser. Each place is one row: [name, lat, lng, kind, address, phone, emergency], where kind is
    "h" (hospital) or "b" (blood bank) and emergency is 1 when tagged emergency=yes.
    Data: (c) OpenStreetMap contributors, ODbL 1.0. Works in Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File tools/Update-HospitalData.ps1 -Endpoint https://maps.mail.ru/osm/tools/overpass/api/interpreter
#>
[CmdletBinding()]
param(
    [string]$Endpoint = 'https://overpass-api.de/api/interpreter',
    # Defaults to ..\wwwroot\data\hospitals-ph.json (set below: $PSScriptRoot is empty in param defaults on 5.1).
    [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'
if (-not $OutFile) { $OutFile = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\wwwroot\data\hospitals-ph.json' }
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$inv = [Globalization.CultureInfo]::InvariantCulture

$query = '[out:json][timeout:120];area(3600443174)->.ph;(nwr["amenity"="hospital"](area.ph);nwr["healthcare"~"^(blood_donation|blood_bank)$"](area.ph););out center tags;'
# Read the body as UTF-8 ourselves: Windows PowerShell 5.1 decodes responses without a charset as ISO-8859-1.
$raw = Invoke-WebRequest -Uri $Endpoint -Method Post -Body @{ data = $query } -TimeoutSec 180 -UseBasicParsing
$response = [Text.Encoding]::UTF8.GetString($raw.RawContentStream.ToArray()) | ConvertFrom-Json
if ($null -eq $response.elements) { throw "The Overpass response from $Endpoint has no 'elements'." }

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
    if ($lat -lt 4.0 -or $lat -gt 21.5 -or $lng -lt 116.0 -or $lng -gt 127.0) { continue }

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

$payload = [ordered]@{
    source    = "$([char]0x00A9) OpenStreetMap contributors, ODbL 1.0"   # (c) as a char: 5.1 reads BOM-less scripts as ANSI
    generated = (Get-Date).ToString('yyyy-MM-dd', $inv)
    fields    = @('name', 'lat', 'lng', 'kind', 'address', 'phone', 'emergency')
    places    = $sorted
}
$json = ConvertTo-Json -InputObject $payload -Compress -Depth 5

$OutFile = [IO.Path]::GetFullPath($OutFile)
$dir = Split-Path -Parent $OutFile
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
[IO.File]::WriteAllText($OutFile, $json, (New-Object Text.UTF8Encoding($false)))

"$($sorted.Count) places written to $OutFile"
