using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;

// .NET 6+; nincs szükség külső NuGet-csomagra.
// A bemeneti fájlok a projektmappában legyenek. Futás: dotnet run
class Program
{
    const int RecordCount = 200;
    const string VehiclesFile = "autok.csv"; // Az autók CSV-jének neve; rendszám az első oszlopban.
    const string OutputFile = "dron_meresek.csv";
    static readonly DateTime Start = new(2025, 1, 1, 0, 0, 0);
    static readonly DateTime End = new(2026, 10, 18, 23, 59, 0);
    static readonly Random Rng = new();
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    record Drone(string Id, string County, string Headquarters);
    record Officer(string Badge, string County, string Station, string Headquarters);
    record Town(string Name, string County, double Latitude, double Longitude);
    record Polygon(List<List<(double Lon, double Lat)>> Rings);
    record CountyGeometry(string Name, List<Polygon> Polygons);

    static void Main()
    {
        try
        {
            string dir = FindProjectFolder();
            var drones = ReadDrones(Path.Combine(dir, "dronok_javitott_UTF8.csv"));
            var officers = ReadOfficers(Path.Combine(dir, "drone operator officers.csv"));
            var boundaries = ReadBoundaries(Path.Combine(dir, "counties.geojson"));
            var towns = ReadTowns(Path.Combine(dir, "HU.zip"))
                .Where(t => boundaries.TryGetValue(t.County, out var g) && InsideCounty(t.Latitude, t.Longitude, g))
                .ToList();
            var plates = ReadPlates(Path.Combine(dir, VehiclesFile));
            // Az állományról kizárólag olvasunk; a forrásfájlokat nem módosítjuk.

            var byCountyOfficers = officers.GroupBy(o => o.County).ToDictionary(g => g.Key, g => g.ToList());
            var byCountyTowns = towns.GroupBy(t => t.County).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var d in drones)
            {
                if (!byCountyOfficers.ContainsKey(d.County) || !byCountyTowns.ContainsKey(d.County) || !boundaries.ContainsKey(d.County))
                    throw new InvalidDataException($"Hiányzó rendőr / település / megyehatár: {d.County}");
                if (!byCountyOfficers[d.County].Any(o => o.Headquarters == d.Headquarters))
                    throw new InvalidDataException($"Nincs a(z) {d.Id} drón szervezetéhez tartozó rendőr.");
            }
            if (plates.Count < 10) throw new InvalidDataException("Legalább 10 különböző rendszám szükséges az autók CSV-jében.");

            string output = Path.Combine(dir, OutputFile);
            using var writer = new StreamWriter(output, false, new UTF8Encoding(true));
            writer.WriteLine("dron_id;latitude;longitude;megye;rendorkapitanysag;telepules;rendori_jelvenyszam;date;helyszin_merete_m2;erintett_jarmuvek_szama;rendszamok");
            for (int i = 0; i < RecordCount; i++)
            {
                var drone = drones[Rng.Next(drones.Count)];
                var eligibleOfficers = byCountyOfficers[drone.County].Where(o => o.Headquarters == drone.Headquarters).ToList();
                var officer = eligibleOfficers[Rng.Next(eligibleOfficers.Count)];
                var townCandidates = byCountyTowns[drone.County];
                var town = townCandidates[Rng.Next(townCandidates.Count)];
                var (lat, lon) = RandomLocationNearTown(town, boundaries[drone.County]);
                int vehicleCount = RandomVehicleCount();
                int area = RandomArea(vehicleCount);
                var selected = UniqueRandomPlates(plates, vehicleCount);
                var minutes = (int)(End - Start).TotalMinutes;
                var timestamp = Start.AddMinutes(Rng.Next(minutes + 1));
                string[] fields = {
                    drone.Id,
                    lat.ToString("F6", Invariant),
                    lon.ToString("F6", Invariant),
                    drone.County,
                    officer.Station,
                    town.Name,
                    officer.Badge,
                    timestamp.ToString("yyyy-MM-dd HH:mm", Invariant),
                    area.ToString(Invariant),
                    vehicleCount.ToString(Invariant),
                    string.Join("|", selected)
                };
                writer.WriteLine(string.Join(";", fields.Select(EscapeCsv)));
            }
            Console.WriteLine($"Elkészült {RecordCount} mérési rekord: {output}");
            Console.WriteLine("Módosítatlan forrásfájlok; a kimenet felülíródik új futtatáskor.");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("HIBA: " + e.Message);
            Environment.ExitCode = 1;
        }
    }

    static string FindProjectFolder()
    {
        string? dir = Directory.GetCurrentDirectory();
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir, "dronok_javitott_UTF8.csv")) && File.Exists(Path.Combine(dir, "counties.geojson"))) return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new FileNotFoundException("A projektmappa nem található. A projektmappából indítsd: dotnet run");
    }

    static string NormalizeCounty(string text)
    {
        string s = text.Trim().Replace(" vármegye", "", StringComparison.OrdinalIgnoreCase).Replace(" megye", "", StringComparison.OrdinalIgnoreCase);
        if (s.StartsWith("Szabolcs-Szatmár", StringComparison.OrdinalIgnoreCase)) return "Szabolcs-Szatmár-Bereg";
        return s;
    }

    static string NormalizeHeadquarters(string text)
    {
        // A drónlistában rövidítve szerepel Szabolcs-Szatmár-Bereg megnevezése.
        return text.Trim().Replace("Szabolcs-Szatmár Vármegyei", "Szabolcs-Szatmár-Bereg Vármegyei", StringComparison.OrdinalIgnoreCase);
    }

    static string CountyFromHeadquarters(string h)
    {
        if (h.StartsWith("Budapesti", StringComparison.OrdinalIgnoreCase)) return "Budapest";
        string result = h.Replace(" Vármegyei Rendőr-főkapitányság", "", StringComparison.OrdinalIgnoreCase);
        return NormalizeCounty(result);
    }

    static List<Drone> ReadDrones(string path)
    {
        var lines = File.ReadLines(path, Encoding.UTF8).Skip(1).Where(s => !string.IsNullOrWhiteSpace(s));
        var items = lines.Select(line => ParseDelimited(line, ';')).Select(parts =>
        {
            if (parts.Count < 2) throw new InvalidDataException("Hibás drónsor: " + string.Join(";", parts));
            string h = NormalizeHeadquarters(parts[1]);
            return new Drone(parts[0].Trim(), CountyFromHeadquarters(h), h);
        }).ToList();
        if (items.Count != 4 || items.Select(x => x.County).Distinct().Count() != 4)
            throw new InvalidDataException("A drón-CSV jelenlegi változatában pontosan 4 különböző működési területet várunk.");
        return items;
    }

    static List<Officer> ReadOfficers(string path)
    {
        return File.ReadLines(path, Encoding.UTF8).Skip(1).Where(s => !string.IsNullOrWhiteSpace(s)).Select(line =>
        {
            var x = ParseDelimited(line, ';');
            if (x.Count < 5) throw new InvalidDataException("Hibás rendőrsor: " + line);
            return new Officer(x[0].Trim(), NormalizeCounty(x[1]), x[2].Trim(), NormalizeHeadquarters(x[4]));
        }).ToList();
    }

    static List<Town> ReadTowns(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.GetEntry("HU.txt") ?? throw new InvalidDataException("A HU.zip nem tartalmaz HU.txt-t.");
        using var stream = new StreamReader(entry.Open(), Encoding.UTF8);
        var result = new List<Town>();
        string? line;
        while ((line = stream.ReadLine()) is not null)
        {
            var x = line.Split('\t');
            if (x.Length < 11 || !double.TryParse(x[9], NumberStyles.Float, Invariant, out double lat)
                || !double.TryParse(x[10], NumberStyles.Float, Invariant, out double lon)) continue;
            result.Add(new Town(x[2].Trim(), NormalizeCounty(x[3]), lat, lon));
        }
        return result;
    }

    static Dictionary<string, CountyGeometry> ReadBoundaries(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path, Encoding.UTF8));
        var result = new Dictionary<string, CountyGeometry>();
        foreach (var feature in doc.RootElement.GetProperty("features").EnumerateArray())
        {
            string name = NormalizeCounty(feature.GetProperty("properties").GetProperty("megye").GetString() ?? "");
            var geom = feature.GetProperty("geometry");
            string kind = geom.GetProperty("type").GetString() ?? "";
            var polygons = new List<Polygon>();
            if (kind == "Polygon") polygons.Add(ReadPolygon(geom.GetProperty("coordinates")));
            else if (kind == "MultiPolygon")
                foreach (var poly in geom.GetProperty("coordinates").EnumerateArray()) polygons.Add(ReadPolygon(poly));
            else throw new InvalidDataException("Nem kezelt megyegeometria: " + kind);
            result[name] = new CountyGeometry(name, polygons);
        }
        return result;
    }

    static Polygon ReadPolygon(JsonElement el)
    {
        var rings = new List<List<(double Lon, double Lat)>>();
        foreach (var ring in el.EnumerateArray())
        {
            var pts = new List<(double Lon, double Lat)>();
            foreach (var p in ring.EnumerateArray()) pts.Add((p[0].GetDouble(), p[1].GetDouble()));
            rings.Add(pts);
        }
        return new Polygon(rings);
    }

    static bool InsideRing(double lat, double lon, List<(double Lon, double Lat)> ring)
    {
        bool inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            var a = ring[i]; var b = ring[j];
            if ((a.Lat > lat) != (b.Lat > lat) && lon < (b.Lon - a.Lon) * (lat - a.Lat) / (b.Lat - a.Lat) + a.Lon)
                inside = !inside;
        }
        return inside;
    }

    static bool InsideCounty(double lat, double lon, CountyGeometry county)
    {
        foreach (var p in county.Polygons)
        {
            if (p.Rings.Count == 0 || !InsideRing(lat, lon, p.Rings[0])) continue;
            if (p.Rings.Skip(1).Any(hole => InsideRing(lat, lon, hole))) continue;
            return true;
        }
        return false;
    }

    static (double Lat, double Lon) RandomLocationNearTown(Town town, CountyGeometry county)
    {
        // Pár száz méteres szórás a GeoNames települési pont körül.
        // Minden koordináta csak akkor fogadható el, ha benne marad a megfelelő vármegyében.
        for (int tries = 0; tries < 120; tries++)
        {
            double lat = town.Latitude + (Rng.NextDouble() * 2 - 1) * 0.003;
            double lon = town.Longitude + (Rng.NextDouble() * 2 - 1) * 0.004;
            if (InsideCounty(lat, lon, county)) return (lat, lon);
        }
        if (InsideCounty(town.Latitude, town.Longitude, county)) return (town.Latitude, town.Longitude);
        throw new InvalidDataException($"Településpont nem esik a vármegyén belül: {town.Name}, {county.Name}");
    }

    static int RandomVehicleCount()
    {
        // 1: 25%, 2: 50%, 3: 12%, 4: 6%, 5-6: 4%, 7-8: 2%, 9-10: 1%.
        int r = Rng.Next(100);
        if (r < 25) return 1;
        if (r < 75) return 2;
        if (r < 87) return 3;
        if (r < 93) return 4;
        if (r < 97) return Rng.Next(5, 7);
        if (r < 99) return Rng.Next(7, 9);
        return Rng.Next(9, 11);
    }

    static int RandomArea(int vehicles)
    {
        (int min, int max) = vehicles switch
        {
            1 => (100, 600), 2 => (200, 1200), 3 => (400, 2000), 4 => (600, 3000),
            5 or 6 => (1000, 5000), 7 or 8 => (2000, 7500), _ => (3500, 10000)
        };
        return Rng.Next(min, max + 1);
    }

    static List<string> ReadPlates(string path)
    {
        if (!File.Exists(path)) throw new FileNotFoundException($"Hiányzik a járművek CSV-je: {path}. Másold a projektmappába autok.csv néven, vagy állítsd át a VehiclesFile konstans értékét.");
        var lines = File.ReadLines(path, Encoding.UTF8).Where(s => !string.IsNullOrWhiteSpace(s));
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            char delim = line.Count(c => c == ';') >= line.Count(c => c == ',') ? ';' : ',';
            string plate = ParseDelimited(line, delim)[0].Trim().Trim('\uFEFF').ToUpperInvariant();
            // Fejlécet és hibás első oszlopokat automatikusan átugorjuk.
            if (System.Text.RegularExpressions.Regex.IsMatch(plate, @"^[A-Z]{3}-[0-9]{3}$")) result.Add(plate);
        }
        return result.ToList();
    }

    static List<string> UniqueRandomPlates(List<string> source, int count)
    {
        var indices = new HashSet<int>();
        while (indices.Count < count) indices.Add(Rng.Next(source.Count));
        return indices.Select(i => source[i]).ToList();
    }

    static string EscapeCsv(string s) => s.Contains(';') || s.Contains('"') || s.Contains('\n') || s.Contains('\r')
        ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    static List<string> ParseDelimited(string s, char delimiter)
    {
        var fields = new List<string>(); var current = new StringBuilder(); bool quoted = false;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '"')
            {
                if (quoted && i + 1 < s.Length && s[i + 1] == '"') { current.Append('"'); i++; }
                else quoted = !quoted;
            }
            else if (s[i] == delimiter && !quoted) { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(s[i]);
        }
        fields.Add(current.ToString()); return fields;
    }
}
