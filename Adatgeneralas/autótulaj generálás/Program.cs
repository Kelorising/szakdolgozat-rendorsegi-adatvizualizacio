using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ClosedXML.Excel;

internal class Program
{
    // ============================================================
    // BEÁLLÍTÁSOK
    // ============================================================

    private const int TotalOwners = 3_161_624;

// Tulajdonosok
    private const int NaturalPersonCount = 3_011_624;
    private const int LegalPersonCount = 150_000;

// Személygépkocsik
    private const int NaturalPersonVehicles = 3_824_763;
    private const int LegalPersonVehicles = 550_000;
    private const double SecondFirstNameProbability = 0.10;
    private const double SecondLastNameProbability = 0.10;

    private const string NamesDirectory =
        @"nevek";

    private static readonly string LastNamesFile =
        Path.Combine(NamesDirectory, "kozerdeku_csaladnev_2025.xlsx");

    private static readonly string FirstNamesFile =
        Path.Combine(NamesDirectory, "kozerdeku_utonevek_2025.xlsx");

    private static readonly string OutputFile =
        @"jarmutulajdonosok.csv";

    private static readonly Random Random = new();

    // ============================================================
    // MAIN
    // ============================================================

    private static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        Console.WriteLine("Járműtulajdonos-generátor");
        Console.WriteLine("========================");
        Console.WriteLine();

        ValidateInputFiles();

        Console.WriteLine("Névstatisztikák betöltése...");

        List<WeightedName> lastNames = LoadLastNames(LastNamesFile);

        FirstNameData firstNames = LoadFirstNames(FirstNamesFile);

        Console.WriteLine($"Vezetéknevek: {lastNames.Count:N0}");
        Console.WriteLine($"Férfi keresztnevek: {firstNames.Male.Count:N0}");
        Console.WriteLine($"Női keresztnevek: {firstNames.Female.Count:N0}");
        Console.WriteLine();

        // Gyors súlyozott választáshoz kumulatív eloszlást készítünk.
        WeightedNameSelector lastNameSelector = new(lastNames);
        WeightedNameSelector maleNameSelector = new(firstNames.Male);
        WeightedNameSelector femaleNameSelector = new(firstNames.Female);

        if (TotalOwners != NaturalPersonCount + LegalPersonCount)
        {
            throw new InvalidOperationException(
                "A TotalOwners nem egyezik meg a két tulajdonostípus összegével.");
        }

        if (NaturalPersonVehicles < NaturalPersonCount ||
            LegalPersonVehicles < LegalPersonCount)
        {
            throw new InvalidOperationException(
                "Egy tulajdonosra legalább egy járműnek kell jutnia.");
        }

        Console.WriteLine("Járműszámok generálása...");

        int[] naturalVehicleCounts = GenerateNaturalPersonVehicleCounts(
            NaturalPersonCount,
            NaturalPersonVehicles);

        int[] legalVehicleCounts = GenerateLegalPersonVehicleCounts(
            LegalPersonCount,
            LegalPersonVehicles);

        // Összekeverjük, hogy ne az első rekordok kapják mindig
        // a több járművet.
        Shuffle(naturalVehicleCounts);
        Shuffle(legalVehicleCounts);

        Console.WriteLine($"Céges járművek összesen: {legalVehicleCounts.Sum():N0}");
        Console.WriteLine($"Átlagos céges flotta: {(double)legalVehicleCounts.Sum() / legalVehicleCounts.Length:F2} jármű");
        Console.WriteLine($"Legnagyobb céges flotta: {legalVehicleCounts.Max():N0} jármű");
        Console.WriteLine($"1 járműves cégek: {legalVehicleCounts.Count(v => v == 1):N0}");
        Console.WriteLine($"2 járműves cégek: {legalVehicleCounts.Count(v => v == 2):N0}");
        Console.WriteLine($"3–5 járműves cégek: {legalVehicleCounts.Count(v => v >= 3 && v <= 5):N0}");
        Console.WriteLine($"6–15 járműves cégek: {legalVehicleCounts.Count(v => v >= 6 && v <= 15):N0}");
        Console.WriteLine($"16–60 járműves cégek: {legalVehicleCounts.Count(v => v >= 16 && v <= 60):N0}");
        Console.WriteLine($"61+ járműves cégek: {legalVehicleCounts.Count(v => v >= 61):N0}");
        Console.WriteLine();

        Console.WriteLine("CSV generálása...");
        Console.WriteLine();

        GenerateCsv(
            lastNameSelector,
            maleNameSelector,
            femaleNameSelector,
            naturalVehicleCounts,
            legalVehicleCounts);

        Console.WriteLine();
        Console.WriteLine("Generálás kész.");
        Console.WriteLine($"CSV: {OutputFile}");
        Console.WriteLine();

        Console.WriteLine($"Tulajdonosok száma: {TotalOwners:N0}");
        Console.WriteLine($"  Természetes személy: {NaturalPersonCount:N0}");
        Console.WriteLine($"  Jogi személy:        {LegalPersonCount:N0}");
        Console.WriteLine();

        Console.WriteLine(
            $"Természetes személyek járművei: {naturalVehicleCounts.Sum():N0}");

        Console.WriteLine(
            $"Jogi személyek járművei:        {legalVehicleCounts.Sum():N0}");

        Console.WriteLine(
            $"Összes jármű:                    " +
            $"{naturalVehicleCounts.Sum() + legalVehicleCounts.Sum():N0}");

        System.Console.WriteLine("a program véget ért");    
    }

    // ============================================================
    // FÁJLOK ELLENŐRZÉSE
    // ============================================================

    private static void ValidateInputFiles()
    {
        if (!File.Exists(LastNamesFile))
        {
            throw new FileNotFoundException(
                $"Nem található a családnév fájl:\n{LastNamesFile}");
        }

        if (!File.Exists(FirstNamesFile))
        {
            throw new FileNotFoundException(
                $"Nem található az utónév fájl:\n{FirstNamesFile}");
        }
    }

    // ============================================================
    // VEZETÉKNEVEK BETÖLTÉSE
    // ============================================================

    private static List<WeightedName> LoadLastNames(string path)
    {
        var result = new List<WeightedName>();

        using var workbook = new XLWorkbook(path);
        bool foundExpectedColumns = false;

        foreach (IXLWorksheet worksheet in workbook.Worksheets)
        {
            // A kozerdeku_csaladnev_2025.xlsx tényleges felépítése:
            // A: dátum (az első sorban), B: sorszám,
            // C: születési családi név, D: előfordulás.
            // A fejlécet és a sorszámokat nem kezeljük névként/súlyként.
            string nameHeader = worksheet.Cell(1, 3)
                .GetFormattedString().Trim();
            string frequencyHeader = worksheet.Cell(1, 4)
                .GetFormattedString().Trim();

            if (!nameHeader.Equals("Születési családi név",
                    StringComparison.OrdinalIgnoreCase) ||
                !frequencyHeader.Equals("Előfordulás",
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foundExpectedColumns = true;
            int lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 1;

            // A fejléc az 1. sorban található; csak adatokat olvasunk.
            for (int rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                string rawName = worksheet.Cell(rowNumber, 3)
                    .GetFormattedString().Trim();
                string rawFrequency = worksheet.Cell(rowNumber, 4)
                    .GetFormattedString().Trim();

                if (string.IsNullOrWhiteSpace(rawName) &&
                    string.IsNullOrWhiteSpace(rawFrequency))
                {
                    continue;
                }

                if (!LooksLikeName(rawName))
                {
                    throw new InvalidDataException(
                        $"Érvénytelen családnév: {worksheet.Name}, " +
                        $"{rowNumber}. sor, C oszlop: '{rawName}'.");
                }

                if (!TryParseNumber(rawFrequency, out long frequency) ||
                    frequency <= 0)
                {
                    throw new InvalidDataException(
                        $"Érvénytelen családnév-gyakoriság: " +
                        $"{worksheet.Name}, {rowNumber}. sor, " +
                        $"D oszlop: '{rawFrequency}'.");
                }

                result.Add(new WeightedName(
                    NormalizeName(rawName), frequency));
            }
        }

        if (!foundExpectedColumns)
        {
            throw new InvalidDataException(
                "Nem található a várt családnév-tábla. " +
                "A C1 cella 'Születési családi név', " +
                "a D1 cella 'Előfordulás' legyen.");
        }

        result = MergeDuplicateNames(result);

        if (result.Count == 0)
        {
            throw new InvalidDataException(
                "Nem sikerült családneveket beolvasni az Excel-fájlból.");
        }

        return result;
    }

    // ============================================================
    // ============================================================
    // KERESZTNEVEK BETÖLTÉSE
    // ============================================================

    private static FirstNameData LoadFirstNames(string path)
    {
        var male = new List<WeightedName>();
        var female = new List<WeightedName>();

        using var workbook = new XLWorkbook(path);

        foreach (IXLWorksheet worksheet in workbook.Worksheets)
        {
            string sheetName = worksheet.Name.ToLowerInvariant();

            bool maleSheet =
                sheetName.Contains("férfi") ||
                sheetName.Contains("ferfi") ||
                sheetName.Contains("male");

            bool femaleSheet =
                sheetName.Contains("nő") ||
                sheetName.Contains("no") ||
                sheetName.Contains("female");

            var rows = worksheet.RowsUsed().ToList();

            foreach (IXLRow row in rows)
            {
                var cells = row.CellsUsed()
                    .Select(c => c.GetFormattedString().Trim())
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .ToList();

                // Megpróbálunk név + gyakoriság párokat találni.
                for (int i = 0; i < cells.Count - 1; i++)
                {
                    string possibleName = cells[i];
                    string possibleNumber = cells[i + 1];

                    if (!LooksLikeName(possibleName))
                        continue;

                    if (!TryParseNumber(possibleNumber, out long frequency))
                        continue;

                    if (frequency <= 0)
                        continue;

                    string name = NormalizeName(possibleName);

                    if (maleSheet)
                    {
                        male.Add(new WeightedName(name, frequency));
                    }
                    else if (femaleSheet)
                    {
                        female.Add(new WeightedName(name, frequency));
                    }
                }
            }
        }

        /*
         * Ha az Excel munkalapnevei alapján nem sikerült
         * elkülöníteni a férfi/női neveket, akkor megpróbáljuk
         * az oszlopfejlécek alapján.
         */
        if (male.Count == 0 || female.Count == 0)
        {
            ReadFirstNamesByHeaders(path, male, female);
        }

        male = MergeDuplicateNames(male);
        female = MergeDuplicateNames(female);

        if (male.Count == 0)
        {
            throw new Exception(
                "Nem sikerült férfi keresztneveket beolvasni.");
        }

        if (female.Count == 0)
        {
            throw new Exception(
                "Nem sikerült női keresztneveket beolvasni.");
        }

        return new FirstNameData(male, female);
    }

    private static void ReadFirstNamesByHeaders(
        string path,
        List<WeightedName> male,
        List<WeightedName> female)
    {
        using var workbook = new XLWorkbook(path);

        foreach (IXLWorksheet worksheet in workbook.Worksheets)
        {
            int lastColumn = worksheet.LastColumnUsed()?.ColumnNumber() ?? 0;
            int lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;

            for (int col = 1; col <= lastColumn; col++)
            {
                string header = worksheet.Cell(1, col)
                    .GetFormattedString()
                    .ToLowerInvariant();

                bool isMale =
                    header.Contains("férfi") ||
                    header.Contains("ferfi");

                bool isFemale =
                    header.Contains("nő") ||
                    header.Contains("noi") ||
                    header.Contains("női");

                if (!isMale && !isFemale)
                    continue;

                for (int row = 2; row <= lastRow; row++)
                {
                    string name = worksheet.Cell(row, col)
                        .GetFormattedString()
                        .Trim();

                    if (!LooksLikeName(name))
                        continue;

                    long frequency = 1;

                    // A következő oszlopot gyakoriságnak feltételezzük.
                    if (col + 1 <= lastColumn)
                    {
                        string value = worksheet.Cell(row, col + 1)
                            .GetFormattedString();

                        if (TryParseNumber(value, out long parsed) &&
                            parsed > 0)
                        {
                            frequency = parsed;
                        }
                    }

                    name = NormalizeName(name);

                    if (isMale)
                        male.Add(new WeightedName(name, frequency));

                    if (isFemale)
                        female.Add(new WeightedName(name, frequency));
                }
            }
        }
    }

    // ============================================================
    // CSV GENERÁLÁS
    // ============================================================

    private static void GenerateCsv(
        WeightedNameSelector lastNames,
        WeightedNameSelector maleNames,
        WeightedNameSelector femaleNames,
        int[] naturalVehicles,
        int[] legalVehicles)
    {
        Directory.CreateDirectory(
            Path.GetDirectoryName(OutputFile)!);

        using var writer = new StreamWriter(
            OutputFile,
            false,
            new UTF8Encoding(true),
            bufferSize: 1024 * 1024);

        writer.WriteLine(
            "id;vezeteknev;masodik_vezeteknev;" +
            "keresztnev;masodik_keresztnev;" +
            "jogi_szemely;jarmuvek_szama");

        long id = 1;

        // --------------------------------------------------------
        // TERMÉSZETES SZEMÉLYEK
        // --------------------------------------------------------

        for (int i = 0; i < NaturalPersonCount; i++)
        {
            bool male = Random.NextDouble() < 0.48;

            WeightedNameSelector firstNameSelector =
                male ? maleNames : femaleNames;

            string lastName = lastNames.Next();

            string secondLastName =
                Random.NextDouble() < SecondLastNameProbability
                    ? GetDifferentName(lastNames, lastName)
                    : "";

            string firstName = firstNameSelector.Next();

            string secondFirstName =
                Random.NextDouble() < SecondFirstNameProbability
                    ? GetDifferentName(firstNameSelector, firstName)
                    : "";

            WriteCsvRow(
                writer,
                id,
                lastName,
                secondLastName,
                firstName,
                secondFirstName,
                0,
                naturalVehicles[i]);

            id++;

            PrintProgress(id - 1);
        }

        // --------------------------------------------------------
        // JOGI SZEMÉLYEK
        // --------------------------------------------------------
        //
        // Mivel a kért rekordstruktúra minden rekordnál
        // vezeték- és keresztnevet tartalmaz, a jogi személyekhez
        // is generálunk egy személynevet.
        //
        // Ez értelmezhető például a céghez tartozó kapcsolattartó /
        // képviselő neveként.
        // --------------------------------------------------------

        for (int i = 0; i < LegalPersonCount; i++)
        {
            bool male = Random.NextDouble() < 0.48;

            WeightedNameSelector firstNameSelector =
                male ? maleNames : femaleNames;

            string lastName = lastNames.Next();

            string secondLastName =
                Random.NextDouble() < SecondLastNameProbability
                    ? GetDifferentName(lastNames, lastName)
                    : "";

            string firstName = firstNameSelector.Next();

            string secondFirstName =
                Random.NextDouble() < SecondFirstNameProbability
                    ? GetDifferentName(firstNameSelector, firstName)
                    : "";

            WriteCsvRow(
                writer,
                id,
                lastName,
                secondLastName,
                firstName,
                secondFirstName,
                1,
                legalVehicles[i]);

            id++;

            PrintProgress(id - 1);
        }
    }

    private static void WriteCsvRow(
        StreamWriter writer,
        long id,
        string lastName,
        string secondLastName,
        string firstName,
        string secondFirstName,
        int legalPerson,
        int vehicleCount)
    {
        writer.Write(id);
        writer.Write(';');

        writer.Write(EscapeCsv(lastName));
        writer.Write(';');

        writer.Write(EscapeCsv(secondLastName));
        writer.Write(';');

        writer.Write(EscapeCsv(firstName));
        writer.Write(';');

        writer.Write(EscapeCsv(secondFirstName));
        writer.Write(';');

        writer.Write(legalPerson);
        writer.Write(';');

        writer.WriteLine(vehicleCount);
    }

    // ============================================================
    // TERMÉSZETES SZEMÉLYEK JÁRMŰSZÁMA
    // ============================================================

    private static int[] GenerateNaturalPersonVehicleCounts(
        int ownerCount,
        int totalVehicles)
    {
        /*
         * Minden tulajdonosnak legalább 1 járműve van.
         *
         * 3 391 650 tulajdonos
         * 4 470 202 jármű
         *
         * Tehát 1 078 552 "plusz" járművet kell elosztanunk.
         *
         * A súlyozás célja:
         *
         * 1 jármű -> nagyon gyakori
         * 2 jármű -> gyakori
         * 3 jármű -> ritkább
         * 4+       -> egyre ritkább
         */

        int[] vehicles = Enumerable
            .Repeat(1, ownerCount)
            .ToArray();

        int remaining = totalVehicles - ownerCount;

        if (remaining < 0)
            throw new Exception(
                "Kevesebb jármű van, mint tulajdonos.");

        // Először véletlenszerűen osztjuk a plusz járműveket,
        // egyre csökkenő valószínűséggel.

        while (remaining > 0)
        {
            int index = Random.Next(ownerCount);

            int current = vehicles[index];

            double probability = current switch
            {
                1 => 1.00,
                2 => 0.30,
                3 => 0.10,
                4 => 0.04,
                5 => 0.015,
                _ => 0.005
            };

            if (Random.NextDouble() <= probability)
            {
                vehicles[index]++;
                remaining--;
            }
        }

        return vehicles;
    }

    // ============================================================
    // JOGI SZEMÉLYEK JÁRMŰSZÁMA
    // ============================================================

    private static int[] GenerateLegalPersonVehicleCounts(
        int ownerCount,
        int totalVehicles)
    {
        // Szintetikus (modellezési feltételezés), nem hivatalos flottastatisztika.
        // Kb. 50%: 1 jármű; 24%: 2; 16%: 3–5; 7,5%: 6–15;
        // 2,25%: 16–60; 0,23%: 61–200; 0,02%: 201–500.
        // A végén pontosan a megadott teljes járműszámra korrigálunk.

        if (ownerCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(ownerCount));

        if (totalVehicles < ownerCount)
            throw new ArgumentException(
                "Nem lehet kevesebb jármű, mint legalább egy járműves tulajdonos.");

        int[] vehicles = new int[ownerCount];

        for (int i = 0; i < ownerCount; i++)
        {
            double chance = Random.NextDouble();

            vehicles[i] = chance switch
            {
                < 0.50 => 1,
                < 0.74 => 2,
                < 0.90 => Random.Next(3, 6),
                < 0.975 => Random.Next(6, 16),
                < 0.9975 => Random.Next(16, 61),
                < 0.9998 => Random.Next(61, 201),
                _ => Random.Next(201, 501)
            };
        }

        // Kiigazítás az összesített darabszámhoz. Enélkül az első
        // sorsolás 550 000 körüli, de nem pontosan ennyi járművet adna.
        int difference = totalVehicles - vehicles.Sum();

        if (difference > 0)
        {
            // Többletet inkább a többjárműves cégekhez rendelünk:
            // az egy- és kétjárműves vállalkozások alaparánya megmarad.
            int[] multiVehicleIndices = Enumerable.Range(0, ownerCount)
                .Where(i => vehicles[i] >= 3)
                .ToArray();

            if (multiVehicleIndices.Length == 0)
                multiVehicleIndices = Enumerable.Range(0, ownerCount).ToArray();

            while (difference > 0)
            {
                int index = multiVehicleIndices[Random.Next(multiVehicleIndices.Length)];
                vehicles[index]++;
                difference--;
            }
        }
        else
        {
            // Ha a sorsolás túl sok járművet adott, a minimum 1-et
            // megtartva csökkentünk, amíg pontosan elérjük a célszámot.
            while (difference < 0)
            {
                int index = Random.Next(ownerCount);

                if (vehicles[index] > 1)
                {
                    vehicles[index]--;
                    difference++;
                }
            }
        }

        if (vehicles.Sum() != totalVehicles || vehicles.Any(v => v < 1))
            throw new InvalidOperationException("A céges járműkiosztás hibás.");

        return vehicles;
    }

    // ============================================================
    // SEGÉDFÜGGVÉNYEK
    // ============================================================

    private static string GetDifferentName(
        WeightedNameSelector selector,
        string original)
    {
        for (int i = 0; i < 20; i++)
        {
            string result = selector.Next();

            if (!result.Equals(
                    original,
                    StringComparison.OrdinalIgnoreCase))
            {
                return result;
            }
        }

        return selector.Next();
    }

    private static void Shuffle(int[] array)
    {
        for (int i = array.Length - 1; i > 0; i--)
        {
            int j = Random.Next(i + 1);

            (array[i], array[j]) =
                (array[j], array[i]);
        }
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        if (value.Contains(';') ||
            value.Contains('"') ||
            value.Contains('\n') ||
            value.Contains('\r'))
        {
            return "\"" +
                   value.Replace("\"", "\"\"") +
                   "\"";
        }

        return value;
    }

    private static bool TryParseNumber(
        string value,
        out long number)
    {
        string cleaned = value
            .Replace(" ", "")
            .Replace("\u00A0", "")
            .Replace(".", "")
            .Replace(",", "");

        return long.TryParse(
            cleaned,
            NumberStyles.Integer,
            CultureInfo.InvariantCulture,
            out number);
    }

    private static bool LooksLikeName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (value.Length < 2 || value.Length > 50)
            return false;

        string lower = value.ToLowerInvariant();

        string[] forbidden =
        {
            "név",
            "nev",
            "sorszám",
            "sorszam",
            "darab",
            "szám",
            "szam",
            "gyakoriság",
            "gyakorisag",
            "összes",
            "osszes",
            "férfi",
            "ferfi",
            "női",
            "noi",
            "helyezés",
            "helyezes"
        };

        if (forbidden.Any(x => lower.Contains(x)))
            return false;

        return value.Any(char.IsLetter);
    }

    private static string NormalizeName(string name)
    {
        name = name.Trim();

        if (name.All(c =>
                !char.IsLetter(c) ||
                char.IsUpper(c)))
        {
            TextInfo textInfo =
                CultureInfo.GetCultureInfo("hu-HU").TextInfo;

            name = textInfo.ToTitleCase(
                name.ToLower(
                    CultureInfo.GetCultureInfo("hu-HU")));
        }

        return name;
    }

    private static List<WeightedName> MergeDuplicateNames(
        List<WeightedName> source)
    {
        return source
            .GroupBy(
                x => x.Name,
                StringComparer.Create(
                    CultureInfo.GetCultureInfo("hu-HU"),
                    true))
            .Select(g =>
                new WeightedName(
                    g.First().Name,
                    g.Max(x => x.Weight)))
            .OrderByDescending(x => x.Weight)
            .ToList();
    }

    private static void PrintProgress(long generated)
    {
        if (generated % 100_000 != 0)
            return;

        double percent =
            generated / (double)TotalOwners * 100.0;

        Console.Write(
            $"\rGenerálva: {generated:N0} / " +
            $"{TotalOwners:N0} ({percent:F1}%)");
    }
}

// ================================================================
// SÚLYOZOTT NÉV
// ================================================================

internal sealed class WeightedName
{
    public string Name { get; }
    public long Weight { get; }

    public WeightedName(string name, long weight)
    {
        Name = name;
        Weight = weight;
    }
}

// ================================================================
// SÚLYOZOTT NÉVVÁLASZTÓ
// ================================================================
//
// Nem minden választáskor járjuk végig a teljes névlistát.
// Egyszer elkészítjük a kumulatív súlyokat, utána bináris
// kereséssel választunk.
//
// Ez 3,6 millió rekordnál jelentősen gyorsabb.
// ================================================================

internal sealed class WeightedNameSelector
{
    private readonly string[] _names;
    private readonly long[] _cumulativeWeights;
    private readonly long _totalWeight;

    public WeightedNameSelector(
        IReadOnlyList<WeightedName> names)
    {
        if (names.Count == 0)
            throw new ArgumentException(
                "A névlista nem lehet üres.");

        _names = new string[names.Count];
        _cumulativeWeights = new long[names.Count];

        long cumulative = 0;

        for (int i = 0; i < names.Count; i++)
        {
            _names[i] = names[i].Name;

            cumulative += Math.Max(1, names[i].Weight);

            _cumulativeWeights[i] = cumulative;
        }

        _totalWeight = cumulative;
    }

    public string Next()
    {
        long value = Random.Shared.NextInt64(
            1,
            _totalWeight + 1);

        int index = Array.BinarySearch(
            _cumulativeWeights,
            value);

        if (index < 0)
            index = ~index;

        return _names[index];
    }
}

// ================================================================
// KERESZTNÉV ADATOK
// ================================================================

internal sealed class FirstNameData
{
    public List<WeightedName> Male { get; }
    public List<WeightedName> Female { get; }

    public FirstNameData(
        List<WeightedName> male,
        List<WeightedName> female)
    {
        Male = male;
        Female = female;
    }
}
 
