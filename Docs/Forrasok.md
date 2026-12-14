# Adatforrások és attribúciók

A mérési események, járművek, rendszámok, járműtulajdonosok és járőr-hozzárendelések demonstrációs célú szintetikus adatok. A generálás nyilvános statisztikákat és referenciaadatokat is felhasznált. A teljes szakirodalmi és AI-használati jegyzék a dolgozatban szerepel.

- KSH: [személygépkocsi-állomány gyártmány és üzemanyag szerint](https://www.ksh.hu/stadat_files/sza/hu/sza0025.html), [közúti gépjárművek száma](https://www.ksh.hu/stadat_files/sza/hu/sza0023.html). A generátor márkatáblázata a helyileg használt munkapéldány.
- Rendőrség: [fix telepítésű KKEP-helyszínlista](https://www.police.hu/sites/default/files/fix_telepitesu_kkep_helyszinlista.pdf).
- GeoNames: [magyarországi irányítószám-adatok](https://download.geonames.org/export/zip/HU.zip), [formátumleírás](https://download.geonames.org/export/zip/readme.txt). A generátorok `HU.zip` állományai ebből származnak.
- geoHungary: [vármegyehatárok](https://github.com/wuerdo/geoHungary/blob/master/counties.geojson), a generátorok területi ellenőrzéséhez.
- Eurostat/GISCO: [NUTS 2024](https://gisco-services.ec.europa.eu/distribution/v2/nuts/geojson/NUTS_RG_03M_2024_4326_LEVL_3.geojson) és [Countries 2024](https://gisco-services.ec.europa.eu/distribution/v2/countries/geojson/CNTR_RG_10M_2024_4326.geojson). A frontend adataihoz tartozó részletes forrásjelölések a `SzakdolgozatFrontend/public/data/*.source.json` fájlokban szerepelnek. © EuroGeographics for the administrative boundaries.
- [OpenStreetMap](https://www.openstreetmap.org/copyright): a részletes térképi nézet háttércsempéi.

A webes eszközismertető képeihez tartozó források az alkalmazás eszközbemutató oldalán szerepelnek. A külső adatok és képek saját forrásmegjelöléseit és felhasználási feltételeit a saját fejlesztésű kódtól elkülönítve kell figyelembe venni.
