using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.IO.Compression;
using System.Xml.Linq;

internal class Program
{
    // ============================================================
    // BEÁLLÍTÁSOK
    // ============================================================

    private const long ELOIRT_AUTO_DB = 4_374_763;

    private const string MARKA_XLSX =
        @"..\Referenciaadatok\autok márka szerint.xlsx";

    private const string TULAJDONOS_CSV =
        @"..\autótulaj generálás\jarmutulajdonosok.csv";

    private const string KIMENET_CSV =
        @"autok.csv";

    // ABC-123:
    // 26^3 * 1000 = 17 576 000 lehetséges rendszám
    private const int RENDSZAM_TER_MERETE = 17_576_000;

    // A rendszám-generátor paraméterei.
    //
    // A rendszámokat nem Random + HashSet segítségével generáljuk,
    // hanem egy permutációval. Így az egyediség garantált.
    private const int RENDSZAM_SZORZO = 7_919;
    private const int RENDSZAM_ELTOLAS = 3_571_337;

    private static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        try
        {
            Console.WriteLine("============================================");
            Console.WriteLine("        AUTÓREKORD GENERÁLÓ PROGRAM");
            Console.WriteLine("============================================");
            Console.WriteLine();

            EllenorizFajlokat();

            // --------------------------------------------------------
            // 1. Márkák beolvasása
            // --------------------------------------------------------

            Console.WriteLine("1. Márkaadatok beolvasása...");

            List<MarkaAdat> markak = BeolvasMarkakatXlsx(MARKA_XLSX);

            long markaOsszeg = markak.Sum(x => x.Darabszam);

Console.WriteLine($"   XLSX-ben felsorolt márkák száma: {markak.Count:N0}");
Console.WriteLine($"   Felsorolt márkákhoz tartozó autók: {markaOsszeg:N0}");

// A KSH táblázat összesített értéke tartalmaz olyan
// gyártmányokat is, amelyek nincsenek külön felsorolva.
long egyebDarabszam = ELOIRT_AUTO_DB - markaOsszeg;

if (egyebDarabszam < 0)
{
    throw new InvalidOperationException(
        $"A márkák összege ({markaOsszeg:N0}) nagyobb, " +
        $"mint a teljes járműállomány ({ELOIRT_AUTO_DB:N0})!");
}

if (egyebDarabszam > 0)
{
    markak.Add(new MarkaAdat("Egyéb", egyebDarabszam));

    Console.WriteLine(
        $"   Egyéb gyártmányok: {egyebDarabszam:N0}");
}

long vegsoOsszeg = markak.Sum(x => x.Darabszam);

if (vegsoOsszeg != ELOIRT_AUTO_DB)
{
    throw new InvalidOperationException(
        $"A végleges darabszám hibás: {vegsoOsszeg:N0}");
}

Console.WriteLine($"   Végleges autószám: {vegsoOsszeg:N0}");
Console.WriteLine("   OK - márkák darabszáma megfelelő.");
Console.WriteLine();


            Console.WriteLine();

            // --------------------------------------------------------
            // 2. Tulajdonosok beolvasása
            // --------------------------------------------------------

            Console.WriteLine("2. Tulajdonosok beolvasása...");

            List<Tulajdonos> tulajdonosok =
                BeolvasTulajdonosokat(TULAJDONOS_CSV);

            long tulajdonosiAutoOsszeg =
                tulajdonosok.Sum(x => (long)x.JarmuvekSzama);

            Console.WriteLine(
                $"   Tulajdonosok száma: {tulajdonosok.Count:N0}");

            Console.WriteLine(
                $"   Tulajdonosokhoz tartozó autók: {tulajdonosiAutoOsszeg:N0}");

            if (tulajdonosiAutoOsszeg != ELOIRT_AUTO_DB)
            {
                throw new InvalidOperationException(
                    $"A jarmuvek_szama oszlop összege nem {ELOIRT_AUTO_DB:N0}!\n" +
                    $"A fájl alapján kapott összeg: {tulajdonosiAutoOsszeg:N0}");
            }

            Console.WriteLine(
                "   OK - tulajdonosi járműszám megfelelő.");

            Console.WriteLine();

            // --------------------------------------------------------
            // 3. Rendszámgenerátor ellenőrzése
            // --------------------------------------------------------

            Console.WriteLine("3. Rendszám-generátor ellenőrzése...");

            if (ELOIRT_AUTO_DB > RENDSZAM_TER_MERETE)
            {
                throw new InvalidOperationException(
                    "Nincs elegendő ABC-123 formátumú egyedi rendszám.");
            }

            if (LegnagyobbKozosOszto(
                    RENDSZAM_SZORZO,
                    RENDSZAM_TER_MERETE) != 1)
            {
                throw new InvalidOperationException(
                    "A rendszám-generátor szorzója nem relatív prím " +
                    "a rendszámtér méretéhez.");
            }

            Console.WriteLine(
                $"   Lehetséges rendszámok: {RENDSZAM_TER_MERETE:N0}");

            Console.WriteLine(
                $"   Felhasznált rendszámok: {ELOIRT_AUTO_DB:N0}");

            Console.WriteLine("   OK.");
            Console.WriteLine();

            // --------------------------------------------------------
            // 4. Generálás
            // --------------------------------------------------------

            Console.WriteLine("4. Autók generálása...");
            Console.WriteLine();

            GeneralAutokat(markak, tulajdonosok);

            Console.WriteLine();
            Console.WriteLine("============================================");
            Console.WriteLine("             GENERÁLÁS KÉSZ");
            Console.WriteLine("============================================");
            Console.WriteLine();

            Console.WriteLine(
                $"Létrehozott autók: {ELOIRT_AUTO_DB:N0}");

            Console.WriteLine($"Kimeneti fájl:");
            Console.WriteLine(KIMENET_CSV);
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;

            Console.WriteLine();
            Console.WriteLine("HIBA:");
            Console.WriteLine(ex.Message);

            Console.ResetColor();

            Environment.ExitCode = 1;
        }
    }

    // ============================================================
    // FÁJLOK ELLENŐRZÉSE
    // ============================================================

    private static void EllenorizFajlokat()
    {
        if (!File.Exists(MARKA_XLSX))
        {
            throw new FileNotFoundException(
                $"Nem található a márkákat tartalmazó CSV:\n{MARKA_XLSX}");
        }

        if (!File.Exists(TULAJDONOS_CSV))
        {
            throw new FileNotFoundException(
                $"Nem található a tulajdonosokat tartalmazó CSV:\n{TULAJDONOS_CSV}");
        }

        string? outputDirectory =
            Path.GetDirectoryName(KIMENET_CSV);

        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }
    }

    // ============================================================
    // MÁRKÁK BEOLVASÁSA
    // ============================================================

    private static List<MarkaAdat> BeolvasMarkakatXlsx(string fajl)
{
    List<MarkaAdat> markak = new();

    using ZipArchive archive = ZipFile.OpenRead(fajl);

    // ============================================================
    // Shared Strings beolvasása
    // ============================================================

    List<string> sharedStrings = new();

    ZipArchiveEntry? sharedStringsEntry =
        archive.GetEntry("xl/sharedStrings.xml");

    if (sharedStringsEntry != null)
    {
        using Stream stream = sharedStringsEntry.Open();

        XDocument sharedStringsDocument =
            XDocument.Load(stream);

        XNamespace ns =
            "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        foreach (XElement si in
                 sharedStringsDocument.Descendants(ns + "si"))
        {
            // Egy Excel szöveg több <t> elemre is szét lehet bontva.
            string szoveg = string.Concat(
                si.Descendants(ns + "t")
                  .Select(x => x.Value)
            );

            sharedStrings.Add(szoveg);
        }
    }

    // ============================================================
    // Első munkalap megnyitása
    //
    // A te fájlod struktúrája alapján az első worksheetet használjuk.
    // ============================================================

    ZipArchiveEntry? worksheetEntry =
        archive.GetEntry("xl/worksheets/sheet1.xml");

    if (worksheetEntry == null)
    {
        throw new InvalidOperationException(
            "Nem található az első munkalap az XLSX fájlban.");
    }

    XDocument worksheet;

    using (Stream stream = worksheetEntry.Open())
    {
        worksheet = XDocument.Load(stream);
    }

    XNamespace worksheetNs =
        "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    // ============================================================
    // Ellenőrizzük a Y2 cellát.
    //
    // Ennek 2025-nek kell lennie.
    // ============================================================

    string ev2025 = ExcelCellaErtek(
        worksheet,
        worksheetNs,
        sharedStrings,
        "Y2");

    if (ev2025.Trim() != "2025")
    {
        throw new InvalidOperationException(
            $"A Y2 cellában nem 2025 található, hanem: '{ev2025}'.");
    }

    // ============================================================
    // Ellenőrizzük az Y3 összesített értéket.
    // ============================================================

    string osszesenSzoveg = ExcelCellaErtek(
        worksheet,
        worksheetNs,
        sharedStrings,
        "Y3");

    long deklaraltOsszesen =
        ParseDarabszam(osszesenSzoveg);

    Console.WriteLine(
        $"   XLSX szerinti 2025-ös összesen: " +
        $"{deklaraltOsszesen:N0}");

    if (deklaraltOsszesen != ELOIRT_AUTO_DB)
    {
        throw new InvalidOperationException(
            $"Az XLSX Y3 cellájában {deklaraltOsszesen:N0} szerepel " +
            $"{ELOIRT_AUTO_DB:N0} helyett.");
    }

    // ============================================================
    // Márkák:
    //
    // A5:A44 = márka
    // Y5:Y44 = 2025-ös darabszám
    // ============================================================

    for (int sor = 5; sor <= 44; sor++)
    {
        string marka = ExcelCellaErtek(
            worksheet,
            worksheetNs,
            sharedStrings,
            $"A{sor}");

        string darabszamSzoveg = ExcelCellaErtek(
            worksheet,
            worksheetNs,
            sharedStrings,
            $"Y{sor}");

        marka = marka.Trim();

        if (string.IsNullOrWhiteSpace(marka))
        {
            continue;
        }

        long darabszam =
            ParseDarabszam(darabszamSzoveg);

        if (darabszam < 0)
        {
            throw new InvalidOperationException(
                $"Negatív darabszám található: " +
                $"{marka} = {darabszam}");
        }

        markak.Add(
            new MarkaAdat(
                marka,
                darabszam));
    }

    if (markak.Count == 0)
    {
        throw new InvalidOperationException(
            "Egyetlen márkát sem sikerült beolvasni az XLSX fájlból.");
    }

    return markak;
}
    // ============================================================
    // TULAJDONOSOK BEOLVASÁSA
    // ============================================================

    private static List<Tulajdonos> BeolvasTulajdonosokat(
        string fajl)
    {
        List<Tulajdonos> tulajdonosok = new();

        using StreamReader reader =
            new StreamReader(fajl, Encoding.UTF8, true);

        string? fejlecSor = reader.ReadLine();

        if (fejlecSor == null)
        {
            throw new InvalidOperationException(
                "A tulajdonos CSV üres.");
        }

        char separator =
            SeparatorMeghatarozasa(fejlecSor);

        string[] fejlec =
            fejlecSor.Split(separator);

        int idIndex = -1;
        int jarmuvekSzamaIndex = -1;

        for (int i = 0; i < fejlec.Length; i++)
        {
            string oszlop =
                Tisztit(fejlec[i]).ToLowerInvariant();

            if (oszlop == "id")
            {
                idIndex = i;
            }

            if (oszlop == "jarmuvek_szama")
            {
                jarmuvekSzamaIndex = i;
            }
        }

        if (idIndex == -1)
        {
            throw new InvalidOperationException(
                "Nem található az 'id' oszlop " +
                "a tulajdonos CSV-ben.");
        }

        if (jarmuvekSzamaIndex == -1)
        {
            throw new InvalidOperationException(
                "Nem található a 'jarmuvek_szama' oszlop " +
                "a tulajdonos CSV-ben.");
        }

        string? sor;
        long sorSzam = 1;

        while ((sor = reader.ReadLine()) != null)
        {
            sorSzam++;

            if (string.IsNullOrWhiteSpace(sor))
            {
                continue;
            }

            string[] mezok =
                sor.Split(separator);

            int maxIndex =
                Math.Max(idIndex, jarmuvekSzamaIndex);

            if (mezok.Length <= maxIndex)
            {
                throw new InvalidOperationException(
                    $"Hibás tulajdonos rekord a(z) {sorSzam}. sorban.");
            }

            string id =
                Tisztit(mezok[idIndex]);

            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidOperationException(
                    $"Üres tulajdonos ID a(z) {sorSzam}. sorban.");
            }

            string jarmuvekSzamaSzoveg =
                Tisztit(mezok[jarmuvekSzamaIndex]);

            if (!int.TryParse(
                    jarmuvekSzamaSzoveg,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int jarmuvekSzama))
            {
                throw new InvalidOperationException(
                    $"Hibás jarmuvek_szama érték a(z) {sorSzam}. sorban: " +
                    $"'{jarmuvekSzamaSzoveg}'");
            }

            if (jarmuvekSzama < 1)
            {
                throw new InvalidOperationException(
                    $"A(z) {id} tulajdonoshoz nem tartozik jármű.");
            }

            tulajdonosok.Add(
                new Tulajdonos(id, jarmuvekSzama));
        }

        if (tulajdonosok.Count == 0)
        {
            throw new InvalidOperationException(
                "Egyetlen tulajdonost sem sikerült beolvasni.");
        }

        return tulajdonosok;
    }

    // ============================================================
    // AUTÓK GENERÁLÁSA
    // ============================================================

    private static void GeneralAutokat(
        List<MarkaAdat> markak,
        List<Tulajdonos> tulajdonosok)
    {
        // --------------------------------------------------------
        // Márkák véletlenszerű sorrendje
        // --------------------------------------------------------
        //
        // Nem akarjuk azt, hogy az első 24 972 rekord mind
        // Alfa Romeo legyen, utána az összes Audi stb.
        //
        // Ezért egy tömbben eltároljuk minden autó márkaindexét,
        // majd megkeverjük.
        //
        // 4,37 millió int kb. 17,5 MB memória, ami teljesen
        // kezelhető.
        // --------------------------------------------------------

        Console.WriteLine("   Márkák kiosztása...");

        int[] markaIndexek =
            new int[checked((int)ELOIRT_AUTO_DB)];

        int pozicio = 0;

        for (int markaIndex = 0;
             markaIndex < markak.Count;
             markaIndex++)
        {
            long darabszam =
                markak[markaIndex].Darabszam;

            for (long i = 0; i < darabszam; i++)
            {
                markaIndexek[pozicio++] = markaIndex;
            }
        }

        if (pozicio != ELOIRT_AUTO_DB)
        {
            throw new InvalidOperationException(
                "Belső hiba történt a márkák kiosztásakor.");
        }

        Console.WriteLine("   Márkák megkeverése...");

        Random random = new Random();

        FisherYatesKeveres(markaIndexek, random);

        // --------------------------------------------------------
        // Tulajdonosok megkeverése
        // --------------------------------------------------------
        //
        // Ugyanez tulajdonosoknál.
        //
        // Így egy 5 autóval rendelkező ember 5 különböző
        // autórekordhoz kerül, de nem feltétlenül egymás mellé.
        // --------------------------------------------------------

        Console.WriteLine("   Tulajdonosok kiosztása...");

        int[] tulajdonosIndexek =
            new int[checked((int)ELOIRT_AUTO_DB)];

        pozicio = 0;

        for (int tulajIndex = 0;
             tulajIndex < tulajdonosok.Count;
             tulajIndex++)
        {
            int jarmuvekSzama =
                tulajdonosok[tulajIndex].JarmuvekSzama;

            for (int i = 0; i < jarmuvekSzama; i++)
            {
                tulajdonosIndexek[pozicio++] =
                    tulajIndex;
            }
        }

        if (pozicio != ELOIRT_AUTO_DB)
        {
            throw new InvalidOperationException(
                "Belső hiba történt a tulajdonosok kiosztásakor.");
        }

        Console.WriteLine("   Tulajdonosok megkeverése...");

        FisherYatesKeveres(
            tulajdonosIndexek,
            random);

        // --------------------------------------------------------
        // CSV írás
        // --------------------------------------------------------

        Console.WriteLine("   CSV generálása...");

        using StreamWriter writer =
            new StreamWriter(
                KIMENET_CSV,
                false,
                new UTF8Encoding(true),
                bufferSize: 1024 * 1024);

        writer.WriteLine(
            "auto_id;marka;tulajdonos_id");

        for (int i = 0; i < ELOIRT_AUTO_DB; i++)
        {
            string rendszam =
                GeneralRendszam(i);

            string marka =
                markak[markaIndexek[i]].Nev;

            string tulajdonosId =
                tulajdonosok[
                    tulajdonosIndexek[i]
                ].Id;

            writer.Write(rendszam);
            writer.Write(';');

            writer.Write(CsvErtek(marka));
            writer.Write(';');

            writer.WriteLine(
                CsvErtek(tulajdonosId));

            // Progress kijelzés
            if ((i + 1) % 100_000 == 0)
            {
                double szazalek =
                    (i + 1) /
                    (double)ELOIRT_AUTO_DB *
                    100.0;

                Console.Write(
                    $"\r   Elkészült: {i + 1:N0} / " +
                    $"{ELOIRT_AUTO_DB:N0} " +
                    $"({szazalek:F1}%)");
            }
        }

        Console.WriteLine(
            $"\r   Elkészült: {ELOIRT_AUTO_DB:N0} / " +
            $"{ELOIRT_AUTO_DB:N0} (100,0%)");

        writer.Flush();
    }

    // ============================================================
    // RENDSZÁM GENERÁLÁS
    // ============================================================

    private static string GeneralRendszam(long index)
    {
        /*
         * Nem sima random generálást használunk.
         *
         * A következő függvény:
         *
         *     y = (a*x + b) mod N
         *
         * ahol gcd(a, N) = 1.
         *
         * Emiatt ez az egész 0..N-1 tartomány permutációja.
         *
         * Következmény:
         *
         * - nincs két egyforma érték
         * - nem kell HashSet
         * - nincs ütközés
         * - nincs újragenerálás
         * - minden rendszám garantáltan egyedi
         */

        long kod =
            (
                index * RENDSZAM_SZORZO +
                RENDSZAM_ELTOLAS
            )
            % RENDSZAM_TER_MERETE;

        // Az utolsó három számjegy lesz a 000-999 rész.

        int szam =
            (int)(kod % 1000);

        // A maradékból készül a három betű.

        int betuKod =
            (int)(kod / 1000);

        char harmadikBetu =
            (char)('A' + (betuKod % 26));

        betuKod /= 26;

        char masodikBetu =
            (char)('A' + (betuKod % 26));

        betuKod /= 26;

        char elsoBetu =
            (char)('A' + (betuKod % 26));

        return
            $"{elsoBetu}{masodikBetu}{harmadikBetu}-{szam:D3}";
    }

    // ============================================================
    // FISHER-YATES KEVERÉS
    // ============================================================

    private static void FisherYatesKeveres(
        int[] tomb,
        Random random)
    {
        for (int i = tomb.Length - 1; i > 0; i--)
        {
            int j =
                random.Next(i + 1);

            (tomb[i], tomb[j]) =
                (tomb[j], tomb[i]);
        }
    }

    // ============================================================
    // SEGÉDFÜGGVÉNYEK
    // ============================================================

    private static long ParseDarabszam(
        string ertek)
    {
        string tisztitott =
            Tisztit(ertek)
                .Replace(" ", "")
                .Replace("\u00A0", "");

        if (!long.TryParse(
                tisztitott,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long eredmeny))
        {
            throw new InvalidOperationException(
                $"Nem értelmezhető darabszám: '{ertek}'");
        }

        return eredmeny;
    }

    private static string Tisztit(
        string ertek)
    {
        return ertek
            .Trim()
            .Trim('"')
            .Trim()
            .Replace("\uFEFF", "");
    }

    private static char SeparatorMeghatarozasa(
        string sor)
    {
        int pontosvesszok =
            sor.Count(c => c == ';');

        int vesszok =
            sor.Count(c => c == ',');

        int tabok =
            sor.Count(c => c == '\t');

        if (pontosvesszok >= vesszok &&
            pontosvesszok >= tabok)
        {
            return ';';
        }

        if (tabok >= vesszok)
        {
            return '\t';
        }

        return ',';
    }

    private static int LegnagyobbKozosOszto(
        int a,
        int b)
    {
        while (b != 0)
        {
            int temp = b;
            b = a % b;
            a = temp;
        }

        return Math.Abs(a);
    }

    private static string CsvErtek(
        string ertek)
    {
        // Ha nincs speciális karakter,
        // nem kell idézőjelezni.

        if (!ertek.Contains(';') &&
            !ertek.Contains('"') &&
            !ertek.Contains('\n') &&
            !ertek.Contains('\r'))
        {
            return ertek;
        }

        // CSV escaping:
        // " -> ""

        return "\"" +
               ertek.Replace("\"", "\"\"") +
               "\"";
    }

    // ============================================================
    // ADATOSZTÁLYOK
    // ============================================================

    private sealed class MarkaAdat
    {
        public string Nev { get; }
        public long Darabszam { get; }

        public MarkaAdat(
            string nev,
            long darabszam)
        {
            Nev = nev;
            Darabszam = darabszam;
        }
    }

    private sealed class Tulajdonos
    {
        public string Id { get; }
        public int JarmuvekSzama { get; }

        public Tulajdonos(
            string id,
            int jarmuvekSzama)
        {
            Id = id;
            JarmuvekSzama = jarmuvekSzama;
        }
    }

private static string ExcelCellaErtek(
    XDocument worksheet,
    XNamespace ns,
    List<string> sharedStrings,
    string cellaCim)
{
    XElement? cella =
        worksheet
            .Descendants(ns + "c")
            .FirstOrDefault(
                c => (string?)c.Attribute("r") == cellaCim);

    if (cella == null)
    {
        return "";
    }

    string tipus =
        (string?)cella.Attribute("t") ?? "";

    // ------------------------------------------------------------
    // Inline string
    // ------------------------------------------------------------

    if (tipus == "inlineStr")
    {
        return string.Concat(
            cella
                .Descendants(ns + "t")
                .Select(x => x.Value)
        );
    }

    XElement? valueElement =
        cella.Element(ns + "v");

    if (valueElement == null)
    {
        return "";
    }

    string value =
        valueElement.Value;

    // ------------------------------------------------------------
    // Shared String
    //
    // t="s" esetén a <v> nem maga a szöveg,
    // hanem a sharedStrings.xml indexe.
    // ------------------------------------------------------------

    if (tipus == "s")
    {
        if (!int.TryParse(
                value,
                out int sharedStringIndex))
        {
            throw new InvalidOperationException(
                $"Hibás Shared String index a {cellaCim} cellában.");
        }

        if (sharedStringIndex < 0 ||
            sharedStringIndex >= sharedStrings.Count)
        {
            throw new InvalidOperationException(
                $"Érvénytelen Shared String index " +
                $"a {cellaCim} cellában.");
        }

        return sharedStrings[sharedStringIndex];
    }

    // ------------------------------------------------------------
    // Normál szám
    // ------------------------------------------------------------

    return value;
}

}
