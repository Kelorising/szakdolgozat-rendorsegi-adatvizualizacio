
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

record Coord(double Lon, double Lat);

record Area(
    string Name,
    List<List<Coord>> Rings
)
{
    public double MinLon { get; } = Rings[0].Min(p => p.Lon);
    public double MaxLon { get; } = Rings[0].Max(p => p.Lon);
    public double MinLat { get; } = Rings[0].Min(p => p.Lat);
    public double MaxLat { get; } = Rings[0].Max(p => p.Lat);
}

record Station(
    string Name,
    string Town,
    string County,
    Coord Location
);

record SourceStation(
    string Name,
    string Town,
    string County
);

record Camera(string Id, string County);

record PoliceOfficer(string Id, string County, string Station);

class Program
{
    // SZINTETIKUS ADATOK KONFIGURÁCIÓJA
    const int GenerationCount = 990000;
    const bool OnlyViolations = true; // true: csak legalább egy kihágást tartalmazó mérés
    const double BudapestMeasurementProbability = 0.10;

    // Saját modellparaméterek: kb. 80% hétfő–péntek, 20% hétvége; ünnepnapok nélkül.
    const double WeekendMeasurementWeight = 0.625;
    const double RushHourSpeedingBoost = 0.40;

    // Úttípusok súlyai (%), összesen 100.
    const int UrbanRoadPercent = 45;
    const int RuralRoadPercent = 35;
    const int ExpresswayPercent = 10;
    const int MotorwayPercent = 10;

    // Sebességeloszlás: 85% nem lépi túl a határt,
    // 12% kis mértékben, 3% jelentősen túllépi.
    const int NormalSpeedPercent = 85;
    const int SlightSpeedingPercent = 12;
    const int MajorSpeedingPercent = 3;

    // A nem gyorshajtók a sebességhatár 75-100%-án közlekednek.
    const double MinNormalSpeedFraction = 0.75;
    const int SlightSpeedingMinKmh = 1;
    const int SlightSpeedingMaxKmh = 20;
    const int MajorSpeedingMinKmh = 21;
    const int MajorSpeedingMaxKmh = 60;

    // Szabálysértési esélyek (jelenleg szándékosan szemléltető értékek).
    const double SeatbeltViolationProbability = 0.15;
    const double RedLightViolationProbability = 0.05;
    const double BusLaneViolationProbability = 0.001;
    const double WrongDirectionViolationProbability = 0.05;

    static readonly CultureInfo Inv =
        CultureInfo.InvariantCulture;

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        string dataDir = Path.Combine(
        Directory.GetCurrentDirectory(), "Data"
        );

        Console.WriteLine("[1/4] Bemeneti adatok betöltése...");

        var areas = ReadAreas(
            Path.Combine(dataDir, "counties.geojson")
        );

        var rawStations = ReadStations(
            Path.Combine(dataDir, "rendorsegek.csv")
        );

        // Kameraadatok: Data mappából, vagy a projekt gyökeréből.
        string camerasPath = Path.Combine(dataDir, "kamerak.csv");
        if (!File.Exists(camerasPath))
            camerasPath = Path.Combine(Directory.GetCurrentDirectory(), "kamerak.csv");
        var camerasByCounty = ReadCameras(camerasPath);

        // Rendőrök betöltése: először Data, majd a projekt gyökere.
        string officersPath = Path.Combine(dataDir, "police_officer_data.csv");
        if (!File.Exists(officersPath))
            officersPath = Path.Combine(Directory.GetCurrentDirectory(), "police_officer_data.csv");
        var officersByCounty = ReadPoliceOfficers(officersPath);
        var officersByStation = officersByCounty.ToDictionary(kv => kv.Key,
            kv => kv.Value.GroupBy(o => Key(o.Station))
                .ToDictionary(g => g.Key, g => g.ToList()));

        // Járművek/rendszámok betöltése: először Data, majd a projekt gyökere.
        string carsPath = Path.Combine(dataDir, "autok.csv");
        if (!File.Exists(carsPath))
            carsPath = Path.Combine(Directory.GetCurrentDirectory(), "autok.csv");
        var licensePlates = ReadLicensePlates(carsPath);

        var cities = ReadCities(
            Path.Combine(dataDir, "HU.zip"),
            Path.Combine(dataDir, "varos_koordinatak.csv")
        );

        Console.WriteLine($"Adatok betöltve: {areas.Count} terület, {rawStations.Count} kapitányság, " +
            $"{camerasByCounty.Sum(x => x.Value.Count)} kamera, " +
            $"{officersByCounty.Sum(x => x.Value.Count)} rendőr, " +
            $"{licensePlates.Count} rendszám.");
        Console.WriteLine("[2/4] Területi adatok ellenőrzése...");

        // Ellenőrizzük, hogy minden székhelyhez
        // rendelkezésre áll-e koordináta.
        var missing = rawStations
            .Select(s => s.Town)
            .Distinct()
            .Where(t => !cities.ContainsKey(Key(t)))
            .ToList();

        if (missing.Count > 0)
        {
            Console.WriteLine("Hiányzó települések:");

            foreach (var town in missing)
                Console.WriteLine(town);

            return;
        }

        var stations = rawStations.Select(s =>
            new Station(
                s.Name,
                s.Town,
                s.County,
                cities[Key(s.Town)]
            )
        ).ToList();

        // Ellenőrizzük a vármegyékhez tartozást.
        foreach (var station in stations)
        {
            bool valid = areas.Any(a =>
                Key(a.Name) == Key(station.County)
                && Contains(station.Location, a)
            );

            if (!valid)
            {
                Console.WriteLine(
                    $"Hibás vagy pontatlan koordináta: " +
                    $"{station.Town} ({station.County})"
                );

                return;
            }
        }

        // Minden generálható vármegyéhez legyen legalább egy kamera.
        var missingCameraCounties = areas
            .Select(a => a.Name)
            .Distinct()
            .Where(name => !camerasByCounty.TryGetValue(Key(name), out var list)
                || list.Count < 1)
            .ToList();

        if (missingCameraCounties.Count > 0)
        {
            Console.WriteLine("Nincs kamera az alábbi területekhez:");
            foreach (var name in missingCameraCounties)
                Console.WriteLine(name);
            return;
        }

        // Minden vármegyében kell lennie legalább egy választható rendőrnek.
        var missingOfficerCounties = areas
            .Select(a => a.Name)
            .Distinct()
            .Where(name => !officersByCounty.TryGetValue(CountyKey(name), out var list)
                || list.Count == 0)
            .ToList();
        if (missingOfficerCounties.Count > 0)
            throw new InvalidDataException("Nincs rendőr az alábbi vármegyékhez: "
                + string.Join(", ", missingOfficerCounties));

        // Magyarország befoglaló téglalapja.
        double minLon = areas
            .SelectMany(a => a.Rings[0])
            .Min(p => p.Lon);

        double maxLon = areas
            .SelectMany(a => a.Rings[0])
            .Max(p => p.Lon);

        double minLat = areas
            .SelectMany(a => a.Rings[0])
            .Min(p => p.Lat);

        double maxLat = areas
            .SelectMany(a => a.Rings[0])
            .Max(p => p.Lat);

        var budapestRing = areas.Single(a => Key(a.Name) == "BUDAPEST").Rings[0];
        var budapestBounds = (
            MinLon: budapestRing.Min(p => p.Lon), MaxLon: budapestRing.Max(p => p.Lon),
            MinLat: budapestRing.Min(p => p.Lat), MaxLat: budapestRing.Max(p => p.Lat));

        Console.WriteLine("RENŐRKAPITÁNYSÁG KERESŐ");
        Console.WriteLine("----------------------");
        Console.WriteLine(
            $"Betöltve: {stations.Count} rendőrkapitányság"
        );

        if (UrbanRoadPercent + RuralRoadPercent + ExpresswayPercent + MotorwayPercent != 100 ||
            NormalSpeedPercent + SlightSpeedingPercent + MajorSpeedingPercent != 100)
            throw new InvalidOperationException("A konfigurált százalékok összege 100 legyen.");

        string outputPath = Path.Combine(
            Directory.GetCurrentDirectory(), "meresi_eredmenyek.csv"
        );

        // Folyamatos kiírás: nem tartjuk memóriában az összes rekordot.
        // UTF-8 BOM és pontosvessző: magyar Excelben is kényelmesen megnyitható.
        using var writer = new StreamWriter(outputPath, false, new UTF8Encoding(true));
        writer.WriteLine(string.Join(";", new[]
        {
            "Sorszám", "Szélesség", "Hosszúság", "Vármegye",
            "Rendőrkapitányság", "Székhely", "Távolság (km)",
            "Kamera azonosító", "date", "Rendor_ID", "Rendszam", "road_type",
            "speed_limit", "measured_speed", "speeding", "direction",
            "seatbelt_violation", "red_light_violation", "bus_lane_violation",
            "wrong_direction"
        }));

        // A teljes dátumtartomány, 2026. október 18. 23:59-ig bezárólag.
        DateTime startDate = new DateTime(2025, 1, 1, 0, 0, 0);
        DateTime endDate = new DateTime(2026, 10, 18, 23, 59, 0);
        long possibleMinutes = (long)(endDate - startDate).TotalMinutes + 1;

        Console.WriteLine($"[3/4] {GenerationCount:N0} mérés generálása...");

        for (int i = 1; i <= GenerationCount; i++)
        {
            // A szabálysértéseknek konzisztensnek kell lenniük az úttípussal.
            // Autópályán és autóúton nincs modellezett jelzőlámpa/busz-sáv.
            // Ez egyszerűsített szintetikus modell, nem úthálózati adatbázis.
            string roadType = GenerateRoadType();
            int speedLimit = SpeedLimitFor(roadType);
            int measuredSpeed = GenerateSpeed(speedLimit);
            bool speeding = measuredSpeed > speedLimit;
            string direction = Random.Shared.Next(2) == 0 ? "közeledő" : "távolodó";
            bool seatbeltViolation = Chance(SeatbeltViolationProbability);
            bool isHighSpeedRoad = roadType == "autópálya" || roadType == "autóút";
            bool redLightViolation = !isHighSpeedRoad && Chance(RedLightViolationProbability);
            bool busLaneViolation = !isHighSpeedRoad && Chance(BusLaneViolationProbability);
            bool wrongDirection = Chance(WrongDirectionViolationProbability);

            bool hasViolation = speeding || seatbeltViolation || redLightViolation ||
                busLaneViolation || wrongDirection;
            if (OnlyViolations && !hasViolation)
            {
                i--; // A kihagyott esetek nem számítanak bele a kívánt darabszámba.
                continue;
            }

            Coord point;
            Area? county;

            // Budapest 10%, a többi vármegye egymáshoz képest továbbra is területarányos.
            bool selectBudapest = Chance(BudapestMeasurementProbability);
            var bounds = selectBudapest ? budapestBounds
                : (MinLon: minLon, MaxLon: maxLon, MinLat: minLat, MaxLat: maxLat);
            do
            {
                double lon = bounds.MinLon +
                    Random.Shared.NextDouble()
                    * (bounds.MaxLon - bounds.MinLon);

                double lat = bounds.MinLat +
                    Random.Shared.NextDouble()
                    * (bounds.MaxLat - bounds.MinLat);

                point = new Coord(lon, lat);

                county = areas.FirstOrDefault(
                    a => Contains(point, a)
                );

            } while (county == null || (Key(county.Name) == "BUDAPEST") != selectBudapest);

            // Csak az adott vármegye rendőrkapitányságai közül választunk.
            var nearest = stations
                .Where(s =>
                    Key(s.County) == Key(county.Name)
                )
                .Select(s => new
                {
                    Station = s,
                    Distance = DistanceKm(
                        point, s.Location
                    )
                })
                .OrderBy(s => s.Distance)
                .FirstOrDefault();

            // Véletlenszerű kamera kizárólag a generált vármegyéből.
            var countyCameras = camerasByCounty[Key(county.Name)];
            int cameraIndex = Random.Shared.Next(countyCameras.Count);

            if (i % 1000 == 0 || i == GenerationCount)
                Console.WriteLine($"Generálás: {i:N0}/{GenerationCount:N0} ({i * 100.0 / GenerationCount:0}%)");

            // Elsősorban a méréshez választott kapitánysághoz tartozó rendőr.
            // Ha nincs ilyen a CSV-ben, kizárólag azonos vármegyéből választunk.
            var countyOfficers = officersByCounty[CountyKey(county.Name)];
            var stationOfficers = nearest != null && officersByStation[CountyKey(county.Name)]
                .TryGetValue(Key(nearest.Station.Name), out var matchingOfficers)
                ? matchingOfficers : new List<PoliceOfficer>();
            var eligibleOfficers = stationOfficers.Count > 0 ? stationOfficers : countyOfficers;
            var selectedOfficer = eligibleOfficers[Random.Shared.Next(eligibleOfficers.Count)];

            // Véletlenszerű jármű/rendszám a betöltött autóállományból.
            // Ugyanaz a rendszám több mérésben is szerepelhet, ami valósághű:
            // ugyanazt a járművet különböző időpontokban többször is megmérhetik.
            string selectedLicensePlate = licensePlates[Random.Shared.Next(licensePlates.Count)];

            // Súlyozott dátum és idő, perc pontossággal.
            DateTime measurementDate = GenerateMeasurementDate(startDate, possibleMinutes, speeding);

            // Egy rekord CSV-be írása. Minden mezőt biztonságosan idézőjelezünk.
            string[] fields =
            {
                i.ToString(Inv),
                point.Lat.ToString("F6", Inv),
                point.Lon.ToString("F6", Inv),
                county.Name,
                nearest?.Station.Name ?? "Nem található rendőrkapitányság",
                nearest?.Station.Town ?? "",
                nearest == null ? "" : nearest.Distance.ToString("F2", Inv),
                countyCameras[cameraIndex],
                measurementDate.ToString("yyyy-MM-dd HH:mm", Inv),
                selectedOfficer.Id,
                selectedLicensePlate,
                roadType,
                speedLimit.ToString(Inv),
                measuredSpeed.ToString(Inv),
                speeding.ToString().ToLowerInvariant(),
                direction,
                seatbeltViolation.ToString().ToLowerInvariant(),
                redLightViolation.ToString().ToLowerInvariant(),
                busLaneViolation.ToString().ToLowerInvariant(),
                wrongDirection.ToString().ToLowerInvariant()
            };
            writer.WriteLine(string.Join(";", fields.Select(CsvEscape)));
        }

        Console.WriteLine("[4/4] CSV mentésének befejezése...");
        writer.Flush();
        Console.WriteLine($"Kész. {GenerationCount:N0} jogsértéses rekord elmentve ide:");
        Console.WriteLine(outputPath);
    }

    static string CsvEscape(string value)
    {
        if (value.Contains(';') || value.Contains('"') ||
            value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    // Egyszerű százalékos Bernoulli-választás.
    static bool Chance(double probability) => Random.Shared.NextDouble() < probability;

    static DateTime GenerateMeasurementDate(DateTime startDate, long possibleMinutes, bool speeding)
    {
        while (true)
        {
            DateTime date = startDate.AddMinutes(Random.Shared.NextInt64(possibleMinutes));
            double dayWeight = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
                ? WeekendMeasurementWeight : 1.0;
            double hour = date.TimeOfDay.TotalHours;

            // Folytonos háromszögcsúcsok: 06–09 (07:30), illetve 14–18 (16:00).
            // Csak a gyorshajtásos rekordok időpontját súlyozzuk ezekkel.
            double morningPeak = Math.Max(0.0, 1.0 - Math.Abs(hour - 7.5) / 1.5);
            double afternoonPeak = Math.Max(0.0, 1.0 - Math.Abs(hour - 16.0) / 2.0);
            double timeWeight = speeding ? 1.0 + RushHourSpeedingBoost * (morningPeak + afternoonPeak) : 1.0;
            double maxTimeWeight = speeding ? 1.0 + RushHourSpeedingBoost : 1.0;

            if (Chance(dayWeight * timeWeight / maxTimeWeight))
                return date;
        }
    }

    static string GenerateRoadType()
    {
        int roll = Random.Shared.Next(100);
        if (roll < UrbanRoadPercent) return "lakott terület";
        roll -= UrbanRoadPercent;
        if (roll < RuralRoadPercent) return "országút";
        roll -= RuralRoadPercent;
        if (roll < ExpresswayPercent) return "autóút";
        return "autópálya";
    }

    // Egyszerűsített személygépkocsi-sebességhatárok, helyi táblák nélkül.
    static int SpeedLimitFor(string roadType) => roadType switch
    {
        "lakott terület" => 50,
        "országút" => 90,
        "autóút" => 110,
        "autópálya" => 130,
        _ => throw new ArgumentException("Ismeretlen úttípus: " + roadType)
    };

    static int GenerateSpeed(int speedLimit)
    {
        int roll = Random.Shared.Next(100);
        if (roll < NormalSpeedPercent)
        {
            int minimum = (int)Math.Ceiling(speedLimit * MinNormalSpeedFraction);
            return Random.Shared.Next(minimum, speedLimit + 1);
        }
        if (roll < NormalSpeedPercent + SlightSpeedingPercent)
            return speedLimit + Random.Shared.Next(SlightSpeedingMinKmh, SlightSpeedingMaxKmh + 1);
        return speedLimit + Random.Shared.Next(MajorSpeedingMinKmh, MajorSpeedingMaxKmh + 1);
    }

    // GEOJSON BETÖLTÉSE
    static List<Area> ReadAreas(string path)
    {
        using var doc = JsonDocument.Parse(
            File.ReadAllText(path)
        );

        var result = new List<Area>();

        foreach (var feature in doc.RootElement
            .GetProperty("features").EnumerateArray())
        {
            var geometry =
                feature.GetProperty("geometry");

            var rings = new List<List<Coord>>();

            foreach (var ring in geometry
                .GetProperty("coordinates").EnumerateArray())
            {
                var points = new List<Coord>();

                foreach (var p in ring.EnumerateArray())
                {
                    points.Add(new Coord(
                        p[0].GetDouble(),
                        p[1].GetDouble()
                    ));
                }

                rings.Add(points);
            }

            string name = feature
                .GetProperty("properties")
                .GetProperty("megye")
                .GetString()!;

            result.Add(new Area(name, rings));
        }

        return result;
    }

    // RENDŐRKAPITÁNYSÁGOK BETÖLTÉSE
    static List<SourceStation> ReadStations(
        string path)
    {
        var lines = File.ReadAllLines(
            path, Encoding.UTF8
        );

        var header = CsvFields(
            lines[0].TrimStart('\uFEFF')
        );

        int name = header.IndexOf("Megnevezés");
        int type = header.IndexOf("Típus");
        int town = header.IndexOf("Székhely");
        int county = header.IndexOf(
            "Vármegye / főváros"
        );

        var result = new List<SourceStation>();

        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var fields = CsvFields(line);

            // A főkapitányságokat kihagyjuk.
            if (fields[type].Trim() !=
                "Rendőrkapitányság")
                continue;

            string countyName = fields[county]
                .Replace(
                    " vármegye", "",
                    StringComparison.OrdinalIgnoreCase
                )
                .Trim();

            result.Add(new SourceStation(
                fields[name].Trim(),
                fields[town].Trim(),
                countyName
            ));
        }

        return result;
    }

    // KAMERÁK BETÖLTÉSE VÁRMEGYÉNKÉNT
    static Dictionary<string, List<string>> ReadCameras(string path)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8);
        if (lines.Length == 0)
            throw new InvalidDataException("A kamerak.csv üres.");

        var header = CsvFields(lines[0].TrimStart('\uFEFF'));
        int idIndex = header.IndexOf("KameraAzonosito");
        int countyIndex = header.IndexOf("Megye");
        if (idIndex < 0 || countyIndex < 0)
            throw new InvalidDataException(
                "A kamerak.csv kötelező oszlopai: KameraAzonosito;Megye");

        var cameras = new Dictionary<string, List<string>>();
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var fields = CsvFields(line);
            if (fields.Count <= Math.Max(idIndex, countyIndex))
                throw new InvalidDataException("Hiányos kamerasor: " + line);

            string id = fields[idIndex].Trim();
            string county = Key(fields[countyIndex]);
            if (id.Length == 0 || county.Length == 0)
                throw new InvalidDataException("Üres kameraazonosító vagy megye: " + line);

            if (!cameras.TryGetValue(county, out var ids))
            {
                ids = new List<string>();
                cameras[county] = ids;
            }
            if (!ids.Contains(id))
                ids.Add(id);
        }
        return cameras;
    }

    // RENDSZÁMOK BETÖLTÉSE AZ autok.csv FÁJLBÓL
    static List<string> ReadLicensePlates(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Nem található az autok.csv", path);

        using var reader = new StreamReader(path, Encoding.UTF8);
        var firstLine = reader.ReadLine()
            ?? throw new InvalidDataException("Az autok.csv üres.");

        var header = CsvFields(firstLine.TrimStart('\uFEFF'));
        int plateIndex = header.FindIndex(h =>
            string.Equals(h.Trim(), "auto_id", StringComparison.OrdinalIgnoreCase));

        if (plateIndex < 0)
            throw new InvalidDataException(
                "Az autok.csv kötelező oszlopa: auto_id");

        var plates = new List<string>();
        string? line;
        int lineNumber = 1;

        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            var fields = CsvFields(line);
            if (fields.Count <= plateIndex)
                throw new InvalidDataException(
                    $"Hiányos autósor ({lineNumber}).");

            string plate = fields[plateIndex].Trim();
            if (plate.Length == 0)
                throw new InvalidDataException(
                    $"Üres rendszám az autok.csv {lineNumber}. sorában.");

            plates.Add(plate);
        }

        if (plates.Count == 0)
            throw new InvalidDataException(
                "Az autok.csv nem tartalmaz választható rendszámot.");

        return plates;
    }

    // A " vármegye" utótag eltávolítása a két CSV és a GeoJSON összevetéséhez.
    static string CountyKey(string county) => Key(
        county.Replace(" vármegye", "", StringComparison.OrdinalIgnoreCase));

    // RENDŐRÖK BETÖLTÉSE VÁRMEGYÉNKÉNT
    static Dictionary<string, List<PoliceOfficer>> ReadPoliceOfficers(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Nem található a police_officer_data.csv", path);

        using var reader = new StreamReader(path, Encoding.UTF8);
        var firstLine = reader.ReadLine()
            ?? throw new InvalidDataException("A police_officer_data.csv üres.");
        var header = CsvFields(firstLine.TrimStart('\uFEFF'));
        int idIndex = header.IndexOf("Rendor_ID");
        int countyIndex = header.IndexOf("Megye");
        int stationIndex = header.IndexOf("Kapitanysag");
        if (idIndex < 0 || countyIndex < 0 || stationIndex < 0)
            throw new InvalidDataException(
                "A police_officer_data.csv kötelező oszlopai: Rendor_ID;Megye;Kapitanysag");

        var result = new Dictionary<string, List<PoliceOfficer>>();
        string? line;
        int lineNumber = 1;
        while ((line = reader.ReadLine()) != null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var fields = CsvFields(line);
            if (fields.Count <= Math.Max(idIndex, Math.Max(countyIndex, stationIndex)))
                throw new InvalidDataException($"Hiányos rendőrsor ({lineNumber}).");
            string id = fields[idIndex].Trim();
            string county = CountyKey(fields[countyIndex]);
            string station = fields[stationIndex].Trim();
            if (id.Length == 0 || county.Length == 0 || station.Length == 0)
                throw new InvalidDataException($"Üres rendőradat ({lineNumber}).");
            if (!result.TryGetValue(county, out var officers))
            {
                officers = new List<PoliceOfficer>();
                result[county] = officers;
            }
            officers.Add(new PoliceOfficer(id, county, station));
        }
        return result;
    }

    // TELEPÜLÉSKOORDINÁTÁK BETÖLTÉSE
    static Dictionary<string, Coord> ReadCities(
        string zipPath,
        string overridePath)
    {
        var result = new Dictionary<string, Coord>();

        using var archive = ZipFile.OpenRead(zipPath);

        var entry = archive.GetEntry("HU.txt")
            ?? throw new Exception(
                "HU.txt nem található a ZIP-ben."
            );

        var allPoints =
            new Dictionary<string, List<Coord>>();

        using var reader = new StreamReader(
            entry.Open(), Encoding.UTF8
        );

        string? line;

        while ((line = reader.ReadLine()) != null)
        {
            var f = line.Split('\t');

            if (f.Length < 11)
                continue;

            if (!double.TryParse(
                f[9], NumberStyles.Float, Inv,
                out double lat))
                continue;

            if (!double.TryParse(
                f[10], NumberStyles.Float, Inv,
                out double lon))
                continue;

            string town = Key(f[2]);

            if (!allPoints.ContainsKey(town))
                allPoints[town] = new List<Coord>();

            allPoints[town].Add(
                new Coord(lon, lat)
            );
        }

        // Több irányítószám esetén átlagolunk.
        foreach (var city in allPoints)
        {
            result[city.Key] = new Coord(
                city.Value.Average(p => p.Lon),
                city.Value.Average(p => p.Lat)
            );
        }

        // Opcionális kézi koordinátajavítások.
        if (File.Exists(overridePath))
        {
            foreach (var row in File.ReadLines(
                overridePath).Skip(1))
            {
                if (string.IsNullOrWhiteSpace(row))
                    continue;

                var f = CsvFields(row);

                result[Key(f[0])] = new Coord(
                    double.Parse(f[2], Inv),
                    double.Parse(f[1], Inv)
                );
            }
        }

        return result;
    }

    // CSV SOR FELDOLGOZÁSA
    static List<string> CsvFields(string line)
    {
        var result = new List<string>();
        var value = new StringBuilder();

        bool quoted = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (quoted && i + 1 < line.Length
                    && line[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (c == ';' && !quoted)
            {
                result.Add(value.ToString());
                value.Clear();
            }
            else
            {
                value.Append(c);
            }
        }

        result.Add(value.ToString());

        return result;
    }

    static string Key(string value)
    {
        return value.Trim()
            .ToUpperInvariant()
            .Normalize(NormalizationForm.FormC);
    }

    // PONT A VÁRMEGYÉBEN?
    static bool Contains(Coord p, Area area)
    {
        if (area.Rings.Count == 0)
            return false;

        if (p.Lon < area.MinLon || p.Lon > area.MaxLon ||
            p.Lat < area.MinLat || p.Lat > area.MaxLat)
            return false;

        if (!InsideRing(p, area.Rings[0]))
            return false;

        // Belső lyukak kizárása.
        for (int i = 1; i < area.Rings.Count; i++)
        {
            if (InsideRing(p, area.Rings[i]))
                return false;
        }

        return true;
    }

    // RAY CASTING ALGORITMUS
    static bool InsideRing(
        Coord p, List<Coord> ring)
    {
        bool inside = false;

        for (int i = 0, j = ring.Count - 1;
             i < ring.Count;
             j = i++)
        {
            var a = ring[i];
            var b = ring[j];

            if ((a.Lat > p.Lat) != (b.Lat > p.Lat)
                && p.Lon <
                (b.Lon - a.Lon)
                * (p.Lat - a.Lat)
                / (b.Lat - a.Lat)
                + a.Lon)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    // LÉGVONALBELI TÁVOLSÁG (HAVERSINE)
    static double DistanceKm(Coord a, Coord b)
    {
        const double earthRadius = 6371.0088;

        static double Rad(double degree)
        {
            return degree * Math.PI / 180.0;
        }

        double deltaLat = Rad(b.Lat - a.Lat);
        double deltaLon = Rad(b.Lon - a.Lon);

        double h =
            Math.Pow(Math.Sin(deltaLat / 2), 2)
            + Math.Cos(Rad(a.Lat))
            * Math.Cos(Rad(b.Lat))
            * Math.Pow(Math.Sin(deltaLon / 2), 2);

        return 2 * earthRadius *
            Math.Asin(
                Math.Min(1.0, Math.Sqrt(h))
            );
    }
}
