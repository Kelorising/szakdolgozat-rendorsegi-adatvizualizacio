# Rendőrségi mérési adatok feldolgozása és vizualizációja

Kelemen Tibor szakdolgozati projektje az Óbudai Egyetem Neumann János Informatikai Karán, 2026.

A rendszer kamerás közlekedési mérések és drónos helyszínelések adatainak előállítását, SSIS-alapú feldolgozását, SQL Server-adattárházi tárolását és interaktív webes megjelenítését mutatja be.

**A mérési események szintetikusak.** A generálás nyilvános statisztikákra, földrajzi referenciaadatokra és modellezési feltevésekre támaszkodik. A kimutatások a demonstrációs adathalmaz jellemzőit ábrázolják; az alkalmazás nem hivatalos rendőrségi szolgáltatás.

## Tartalom

| Mappa | Tartalom |
| --- | --- |
| `SzakdolgozatApi` | ASP.NET Core Minimal API, engedélyezett analitikai mezőkkel, paraméterezett szűréssel és backendtesztekkel |
| `SzakdolgozatFrontend` | React/Vite, Chart.js és Leaflet; diagramkészítő, térképek és frontendtesztek |
| `Adatgeneralas` | Nyolc C# generátorprojekt és a szükséges kisebb referenciaadatok |
| `SSIS` | Extract, Transform és Load projektek |
| `Adatbazis` | A DW adatbázis sémaexportja |
| `Docs` | A dolgozat nyilvános változata, a prezentáció és a kezdeti adatmodell melléklete |

Az adatbázisokban két ténytábla használ közös dimenziókat. A drónos eseményekhez kapcsolódó járműveket kapcsolótábla kezeli. A backend a kiválasztott ténytábla felől csoportosít és összesít, a frontend logikai mezőazonosítókat küld SQL-részletek helyett.

## Dokumentumok

- [Szakdolgozat – nyilvános PDF](Docs/Szakdolgozat_nyilvanos.pdf)
- [Védési prezentáció](Docs/Kelemen_Tibor_szakdolgozat_vedes.pptx)
- [Kezdeti adatszerkezetek](Docs/Tervezesi_adatszerkezetek.pdf)
- [Indítás és adatfeldolgozás](Docs/Inditas.md)
- [Adatforrások és attribúciók](Docs/Forrasok.md)

A nyilvános dolgozatból kimaradtak az aláírt, szkennelt előlapok és a hallgatói azonosítók. A nyilvános prezentáció nem tartalmaz hallgatói azonosítót és előadói jegyzeteket. A szakmai főszöveg megmaradt. A beadáshoz használt eredeti fájlok nem részei ennek a repónak.

## Adatok letöltése

A nagy CSV-k és a feltöltött adatbázisok mentései külön csomagként érhetők el:

[Szakdolgozati adatállományok – v1.0](https://github.com/Kelorising/szakdolgozat-rendorsegi-adatvizualizacio/releases/tag/v1.0)

A `Szakdolgozat_adatallomanyok.zip` állományt a repó gyökerébe kicsomagolva létrejön az `Adatallomanyok` mappa. A csomag tartalma 11 CSV, valamint a `stage`, `TRF` és `DW` mentése. A webalkalmazás bemutatásához a DW visszaállítása elegendő.

## Gyors indítás

Szükséges: .NET 10 SDK, Node.js 20.19 vagy legalább 22.12, npm és SQL Server 2017 vagy újabb verzió. A mentéseket SQL Server Management Studióval lehet visszaállítani.

Az `Adatallomanyok/Adatbazisok/DW.bak` visszaállítása után két terminálban:

```powershell
Set-Location SzakdolgozatApi
dotnet restore
dotnet run --launch-profile http
```

```powershell
Set-Location SzakdolgozatFrontend
npm.cmd ci
npm.cmd run dev -- --host localhost --port 5173 --strictPort
```

Frontend: `http://localhost:5173`, backend: `http://localhost:5134`.

Az alapértelmezett kapcsolati karakterlánc a helyi `DW` adatbázist használja Windows-hitelesítéssel. Más SQL Server-példányhoz az API-t indító terminálban állítsd be:

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=localhost\SQLEXPRESS;Database=DW;Integrated Security=True;TrustServerCertificate=True;Encrypt=False'
```

## Ellenőrzés

A frontend mappájában:

```powershell
npm.cmd run build
node --test src/services/cartesianService.test.js src/services/chartServices.test.js src/services/errorMessage.test.js src/services/filterConfiguration.test.js src/services/mapServices.test.js src/services/radarService.test.js
```

A backend mappájában:

```powershell
dotnet build
dotnet run --project Verification/BackendVerification.csproj
```

Az adatbázissal összehasonlító vizsgálatokhoz a megfelelő kapcsolati beállítás után a backend ellenőrzőprogramjának `--database` kapcsolója használható. A CSV-generálás és az SSIS-betöltés ismételt futtatása külön munkapéldányt igényel; a kiadott mentések már feltöltött adatbázisok.

## A nyilvános másolat előkészítése

A nyilvános változatban a személyes gépre mutató útvonalakat általános vagy relatív útvonalak váltják fel, az SSIS-projektek `DontSaveSensitive` védelemmel szerepelnek. Az alkalmazás lekérdezési és megjelenítési logikája megmaradt. A dokumentálást és a nyilvános csomag előkészítését OpenAI Codex támogatta.
