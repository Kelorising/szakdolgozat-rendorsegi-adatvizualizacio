# Indítás és adatfeldolgozás

## Az adatállományok

A [v1.0 kiadás](https://github.com/Kelorising/szakdolgozat-rendorsegi-adatvizualizacio/releases/tag/v1.0) adatcsomagját a repó gyökerébe csomagold ki. Az `Adatallomanyok/CSV_forrasok` az ETL bemeneteit, az `Adatallomanyok/Adatbazisok` a feltöltött adatbázisok mentéseit tartalmazza.

A kamerás mérések száma 2 000 000, a drónos eseményeké 200, a drónos esemény–jármű kapcsolatoké 453. A járműállomány 4 374 763 generált rekordból áll. Az egyedi mérési események és személyes jellegű adatok szintetikusak.

## SQL Server

Az adatbázismentések SQL Server 2017-es környezetben készültek. Az SSMS Adatbázis visszaállítása menüjében Eszköz forrásként válaszd ki a megfelelő `.bak` állományt. A Fájlok lapon a fizikai adat- és naplófájlok helyét a saját SQL Server-példányod könyvtáraira kell igazítani.

A bemutatóhoz a céladatbázis neve `DW` legyen. Az ETL vizsgálatához a `stage` és `TRF` mentését is vissza lehet állítani. Olyan SQL Server-példányt használj, ahol ezek a nevek még nem jelölnek megőrzendő adatbázisokat.

A kiadott mentéseken ellenőrzőösszeges `RESTORE VERIFYONLY` vizsgálat történt; külön adatbázisba végzett teljes visszaállítási próba nem történt a közzététel előkészítésekor.

## Webalkalmazás

Az indítóparancsokat a gyökérben található README tartalmazza. A backend `appsettings.Development.json` fájlja `localhost` SQL Serverre és `DW` adatbázisra mutat, Windows-hitelesítéssel. A `ConnectionStrings__DefaultConnection` környezeti változóval felülírható.

A frontend API-címének mintája a `.env.example` fájlban szerepel. Alapértelmezésben `http://localhost:5134/api` a cím; módosítás esetén saját `.env.local` állományban add meg a `VITE_API_BASE_URL` értékét. A frontend a `http://localhost:5173` címen indítandó, hogy a backend CORS-beállításához igazodjon.

A háttértérkép OpenStreetMap-csempéi és a függőségek első letöltése internetkapcsolatot igényelnek. A helyi fejlesztői folyamatok a terminálokban Ctrl+C billentyűvel állíthatók le.

## SSIS

Sorrend: `SSIS/szakdolgozat import` → `SSIS/transform` → `SSIS/Load`. A projektek Visual Studio és az Integration Services Projects bővítmény segítségével nyithatók meg. A célverzió SQL Server 2019; a kapcsolatok SQL Server Native Client 11-et (`SQLNCLI11.1`) használnak.

A Flat File kapcsolatokban `C:\Szakdolgozat\Adatallomanyok\CSV_forrasok` példaútvonal szerepel. Ezt állítsd a kicsomagolt CSV-k tényleges helyére. A SQL-kapcsolatokban a saját SQL Server-példányt kell megadni. A projekt és a csomag védelmi beállítása `DontSaveSensitive`.

A kiadott mentések feltöltött állapotot tartalmaznak, ezért a webes bemutatóhoz az ETL-t nem kell újrafuttatni. A teljes betöltés újrajátszását külön munkapéldányon, a céltáblák kezdeti állapotának és a dimenzió–ténytábla–kapcsolótábla betöltési sorrendjének figyelembevételével kell előkészíteni.

## Generátorok

A generátorok .NET 10-es konzolprojektek. A saját projektmappájukból indíthatók `dotnet run` paranccsal. Az `Adatgeneralas/Elokeszites.ps1` a letöltött CSV-kből bemásolja a futtatáshoz szükséges bemeneteket a generátorok munkamappáiba.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File Adatgeneralas/Elokeszites.ps1
```

A tulajdonosgenerátor névlistái a `nevek` almappában vannak. Az autógenerátor a `Referenciaadatok` márkatáblázatát és a tulajdonosgenerátor mappájának CSV-jét használja. A `drónok` projekt az alkalmazás fordítási mappájából olvas: annak `dotnet build` futása után ismét indítsd az előkészítő scriptet.

Az újragenerálás véletlen rekordokat állít elő és módosíthatja a munkamappák kimeneti fájljait. A dolgozatban vizsgált adatállomány megtekintéséhez a letöltött CSV-k és mentések használhatók.
