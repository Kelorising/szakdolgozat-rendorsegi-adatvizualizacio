using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

record Camera(string Id, string County, string Town, string SiteType,
              string RoadNumber, string Kilometer, double Lat, double Lon);
record Officer(string Id, string County, string Station);

class Program
{
    const int GenerationCount = 1010000;
    const bool OnlyViolations = true;
    const double UrbanCameraWeight = 1.3;

    // Saját modellparaméterek: kb. 80% hétfő–péntek, 20% hétvége; ünnepnapok nélkül.
    const double WeekendMeasurementWeight = 0.625;
    const double RushHourSpeedingBoost = 0.40;

    // Szintetikus, szemléltető valószínűségek, nem mért statisztikák.
    const int NormalSpeedPercent = 85;
    const int SlightSpeedingPercent = 12;
    const int MajorSpeedingPercent = 3;
    const double SeatbeltProbability = 0.15;
    const double RedLightProbability = 0.05;
    const double BusLaneProbability = 0.001;
    const double WrongDirectionProbability = 0.05;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly Regex PlateFormat = new Regex(@"^[A-Z]{3}-[0-9]{3}$", RegexOptions.Compiled);
    static readonly DateTime StartDate = new(2025, 1, 1, 0, 0, 0);
    static readonly DateTime EndDate = new(2026, 10, 18, 23, 59, 0);

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            string dir = Directory.GetCurrentDirectory();
            Console.WriteLine("[1/3] Bemeneti CSV-k betöltése...");
            var cameras = ReadCameras(Path.Combine(dir, "veda_helyszinek_ID.csv"));
            var plates = ReadPlates(Path.Combine(dir, "autok.csv"));
            var officers = ReadOfficers(Path.Combine(dir, "police_officer_data.csv"));

            // Nem engedünk más vármegyéből származó rendőrt hozzárendelni.
            var missing = cameras.Select(c => c.County).Distinct()
                .Where(c => !officers.ContainsKey(Key(c))).ToArray();
            if (missing.Length > 0)
                throw new InvalidDataException("Nincs rendőr ezekhez a vármegyékhez: " + string.Join(", ", missing));

            Console.WriteLine($"Betöltve: {cameras.Count} fix kamera, {plates.Count} rendszám, " +
                              $"{officers.Sum(kv => kv.Value.Count)} rendőr.");
            string output = Path.Combine(dir, "fixKKEP_meresi_eredmenyek.csv");
            using var writer = new StreamWriter(output, false, new UTF8Encoding(true));
            WriteCsv(writer, "Sorszám", "Kamera azonosító", "Vármegye", "Település",
                "GPS szélesség", "GPS hosszúság", "Telepítési hely jellege", "Útszám",
                "Kilométer-szelvény", "date", "Rendszám", "Rendor_ID", "Rendőrkapitányság",
                "road_type", "speed_limit", "measured_speed", "speeding", "direction",
                "seatbelt_violation", "red_light_violation", "bus_lane_violation", "wrong_direction");

            Console.WriteLine($"[2/3] {GenerationCount:N0} rekord generálása...");
            long possibleMinutes = (long)(EndDate - StartDate).TotalMinutes + 1;
            int saved = 0;
            while (saved < GenerationCount)
            {
                // Egy teljes mérésnek ugyanahhoz a rögzített kamerához kell tartoznia.
                // Belterületi kamerák súlya 1,3; minden más kameráé 1,0.
                Camera cam;
                do
                {
                    cam = cameras[Random.Shared.Next(cameras.Count)];
                } while (!Key(cam.SiteType).Contains("BELTERÜLET") && !Chance(1.0 / UrbanCameraWeight));
                string roadType = GuessRoadType(cam);
                int speedLimit = ModelSpeedLimit(roadType);
                int speed = GenerateSpeed(speedLimit);
                bool speeding = speed > speedLimit;
                bool highSpeedRoad = roadType is "autópálya" or "autóút";
                bool seatbelt = Chance(SeatbeltProbability);
                bool redLight = !highSpeedRoad && Chance(RedLightProbability);
                bool busLane = roadType == "lakott terület" && Chance(BusLaneProbability);
                bool wrongDirection = Chance(WrongDirectionProbability);
                bool violation = speeding || seatbelt || redLight || busLane || wrongDirection;
                if (OnlyViolations && !violation) continue;

                var countyOfficers = officers[Key(cam.County)];
                var officer = countyOfficers[Random.Shared.Next(countyOfficers.Count)];
                string plate = plates[Random.Shared.Next(plates.Count)];
                string direction = Random.Shared.Next(2) == 0 ? "közeledő" : "távolodó";
                DateTime date = GenerateMeasurementDate(StartDate, possibleMinutes, speeding);

                saved++;
                WriteCsv(writer,
                    saved.ToString(Inv), cam.Id, cam.County, cam.Town,
                    cam.Lat.ToString("F6", Inv), cam.Lon.ToString("F6", Inv),
                    cam.SiteType, cam.RoadNumber, cam.Kilometer,
                    date.ToString("yyyy-MM-dd HH:mm", Inv), plate, officer.Id, officer.Station,
                    roadType, speedLimit.ToString(Inv), speed.ToString(Inv), B(speeding), direction,
                    B(seatbelt), B(redLight), B(busLane), B(wrongDirection));
                if (saved % 1000 == 0 || saved == GenerationCount)
                    Console.WriteLine($"{saved:N0}/{GenerationCount:N0}");
            }
            Console.WriteLine("[3/3] Kész: " + output);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Hiba: " + ex.Message);
            Environment.ExitCode = 1;
        }
    }

    static string B(bool b) => b ? "true" : "false";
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

    static int GenerateSpeed(int limit)
    {
        int roll = Random.Shared.Next(100);
        if (roll < NormalSpeedPercent)
            return Random.Shared.Next((int)Math.Ceiling(limit * 0.75), limit + 1);
        if (roll < NormalSpeedPercent + SlightSpeedingPercent)
            return limit + Random.Shared.Next(1, 21);
        return limit + Random.Shared.Next(21, 61);
    }

    // FONTOS: csak modell, nem a tényleges helyszíni sebességkorlát!
    // A kamera CSV-je nem tartalmaz útkategóriát vagy kitáblázott limitet.
    static string GuessRoadType(Camera camera)
    {
        string site = Key(camera.SiteType);
        string road = Key(camera.RoadNumber);
        if (site.Contains("GYORS-FORGALMI"))
            return road.StartsWith("M0") ? "autóút" : "autópálya";
        if (site.Contains("BELTERÜLET")) return "lakott terület";
        return "országút";
    }

    static int ModelSpeedLimit(string roadType) => roadType switch
    {
        "lakott terület" => 50,
        "országút" => 90,
        "autóút" => 110,
        "autópálya" => 130,
        _ => throw new InvalidDataException("Ismeretlen úttípus: " + roadType)
    };

    static List<Camera> ReadCameras(string path)
    {
        var (header, rows) = ReadCsv(path);
        int id = Column(header, "ID");
        int county = Column(header, "Vármegye");
        int town = Column(header, "Település neve");
        int site = Column(header, "Telepítési hely jellege");
        int road = Column(header, "Útszám");
        int km = Column(header, "Kilométer-szelvény (km+m)");
        int lat = Column(header, "GPS szélesség");
        int lon = Column(header, "GPS hosszúság");
        var result = new List<Camera>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (!ids.Add(row[id]))
                throw new InvalidDataException("Duplikált kameraazonosító: " + row[id]);
            double latitude = double.Parse(row[lat].Replace(',', '.'), Inv);
            double longitude = double.Parse(row[lon].Replace(',', '.'), Inv);
            if (latitude is < 45 or > 49 || longitude is < 16 or > 23)
                throw new InvalidDataException("Hibás GPS-koordináta: " + row[id]);
            result.Add(new Camera(row[id], row[county], row[town], row[site],
                row[road], row[km], latitude, longitude));
        }
        if (result.Count == 0) throw new InvalidDataException("Nincs kamera a CSV-ben.");
        return result;
    }

    static List<string> ReadPlates(string path)
    {
        var (header, rows) = ReadCsv(path);
        // Az autok.csv első oszlopában vannak a rendszámok.
        // Nem feltételezünk konkrét fejlécnevet; csak AAA-111 formát fogadunk el.
        var plates = rows.Select(row => row[0].Trim().ToUpperInvariant()).ToList();
        // Fejléc nélküli autok.csv esetén az első sort is megtartjuk.
        if (header.Count > 0 && PlateFormat.IsMatch(header[0].Trim().ToUpperInvariant()))
            plates.Insert(0, header[0].Trim().ToUpperInvariant());
        if (plates.Count == 0) throw new InvalidDataException("Az autok.csv üres.");
        for (int i = 0; i < plates.Count; i++)
            if (!PlateFormat.IsMatch(plates[i]))
                throw new InvalidDataException($"Érvénytelen rendszám az autok.csv fájlban: {plates[i]}");
        return plates;
    }

    static Dictionary<string, List<Officer>> ReadOfficers(string path)
    {
        var (header, rows) = ReadCsv(path);
        int id = Column(header, "Rendor_ID");
        int county = Column(header, "Megye");
        int station = Column(header, "Kapitanysag");
        var result = new Dictionary<string, List<Officer>>();
        foreach (var row in rows)
        {
            string k = Key(row[county]);
            if (!result.TryGetValue(k, out var list))
                result[k] = list = new List<Officer>();
            if (string.IsNullOrWhiteSpace(row[id]) || string.IsNullOrWhiteSpace(row[station]))
                throw new InvalidDataException("Hiányos rendőrrekord.");
            list.Add(new Officer(row[id], row[county], row[station]));
        }
        return result;
    }

    static string Key(string value) => value.Trim()
        .Replace(" vármegye", "", StringComparison.OrdinalIgnoreCase)
        .ToUpperInvariant().Normalize(NormalizationForm.FormC);

    static int Column(List<string> header, string column)
    {
        int index = header.FindIndex(h => Key(h) == Key(column));
        if (index < 0) throw new InvalidDataException("Hiányzó CSV-oszlop: " + column);
        return index;
    }

    static (List<string> Header, List<List<string>> Rows) ReadCsv(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException("Nem található a bemeneti fájl", path);
        using var reader = new StreamReader(path, Encoding.UTF8, true);
        string first = reader.ReadLine()?.TrimStart('\uFEFF')
            ?? throw new InvalidDataException("Üres CSV: " + path);
        char sep = DetectSeparator(first);
        var header = ParseRow(first, sep);
        var rows = new List<List<string>>();
        string? line;
        int number = 1;
        while ((line = reader.ReadLine()) != null)
        {
            number++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var row = ParseRow(line, sep);
            if (row.Count != header.Count)
                throw new InvalidDataException($"Hibás oszlopszám: {Path.GetFileName(path)}, {number}. sor (várt: {header.Count}, kapott: {row.Count}).");
            rows.Add(row);
        }
        return (header, rows);
    }

    static char DetectSeparator(string first) =>
        first.Count(c => c == ';') >= first.Count(c => c == '\t') &&
        first.Count(c => c == ';') >= first.Count(c => c == ',') ? ';' :
        first.Count(c => c == '\t') >= first.Count(c => c == ',') ? '\t' : ',';

    static List<string> ParseRow(string line, char separator)
    {
        var fields = new List<string>();
        var buffer = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    buffer.Append('"'); i++;
                }
                else quoted = !quoted;
            }
            else if (c == separator && !quoted)
            {
                fields.Add(buffer.ToString().Trim()); buffer.Clear();
            }
            else buffer.Append(c);
        }
        if (quoted) throw new InvalidDataException("Lezáratlan idézőjel a CSV-ben.");
        fields.Add(buffer.ToString().Trim());
        return fields;
    }

    static void WriteCsv(StreamWriter writer, params string[] fields)
    {
        writer.WriteLine(string.Join(";", fields.Select(value =>
            value.IndexOfAny(new[] { ';', '"', '\r', '\n' }) >= 0
                ? "\"" + value.Replace("\"", "\"\"") + "\"" : value)));
    }
}
