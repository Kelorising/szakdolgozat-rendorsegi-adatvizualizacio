$ErrorActionPreference = 'Stop'
$csvRoot = Join-Path (Split-Path -Parent $PSScriptRoot) 'Adatallomanyok/CSV_forrasok'
$copies = @(
    @('autok.csv', 'autógenerálás/autok.csv'),
    @('jarmutulajdonosok.csv', 'autótulaj generálás/jarmutulajdonosok.csv'),
    @('magyar_rendorsegi_szervek_2026.csv', 'járőr generálás/magyar_rendorsegi_szervek_2026.csv'),
    @('autok.csv', 'drón mérések/autok.csv'),
    @('dronok_javitott_UTF8.csv', 'drón mérések/dronok_javitott_UTF8.csv'),
    @('drone operator officers.csv', 'drón mérések/drone operator officers.csv'),
    @('autok.csv', 'vhKKEP mérés/autok.csv'),
    @('vhKKEP.csv', 'vhKKEP mérés/kamerak.csv'),
    @('police_officer_data.csv', 'vhKKEP mérés/police_officer_data.csv'),
    @('autok.csv', 'véda kapuk/autok.csv'),
    @('fixKKEP.csv', 'véda kapuk/veda_helyszinek_ID.csv'),
    @('police_officer_data.csv', 'véda kapuk/police_officer_data.csv')
)
foreach ($copy in $copies) {
    $source = Join-Path $csvRoot $copy[0]
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Hiányzó adatfájl: $source" }
    Copy-Item -LiteralPath $source -Destination (Join-Path $PSScriptRoot $copy[1]) -Force
}
$droneOutput = Join-Path $PSScriptRoot 'drónok/bin/Debug/net10.0'
if (Test-Path -LiteralPath $droneOutput) {
    foreach ($name in @('dronok_javitott_UTF8.csv', 'magyar_rendorsegi_szervek_2026.csv', 'police_officer_data.csv')) {
        Copy-Item -LiteralPath (Join-Path $csvRoot $name) -Destination (Join-Path $droneOutput $name) -Force
    }
}
Write-Output 'A generátorok bemenetei előkészítve.'
