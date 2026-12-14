using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualBasic.FileIO;

Console.OutputEncoding = Encoding.UTF8;

// A három bemeneti CSV legyen a program futtatási mappájában.
string mappa = AppContext.BaseDirectory;
string dronFajl = Path.Combine(mappa, "dronok_javitott_UTF8.csv");
string szervezetFajl = Path.Combine(mappa, "magyar_rendorsegi_szervek_2026.csv");
string rendorFajl = Path.Combine(mappa, "police_officer_data.csv");
string kimenetFajl = Path.Combine(mappa, "drone operator officers.csv");

try
{
    var dronok = CsvBeolvasas(dronFajl);
    var szervezetek = CsvBeolvasas(szervezetFajl);
    var rendorok = CsvBeolvasas(rendorFajl);

    // Ennyi különböző rendőrt kell véletlenszerűen választani főkapitányságonként.
    var kvotak = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["Budapesti Rendőr-főkapitányság"] = 50,
        ["Zala Vármegyei Rendőr-főkapitányság"] = 28,
        ["Borsod-Abaúj-Zemplén Vármegyei Rendőr-főkapitányság"] = 37,
        ["Szabolcs-Szatmár-Bereg Vármegyei Rendőr-főkapitányság"] = 31
    };

    string[] kimenetiOszlopok =
        { "Rendor_ID", "Megye", "Kapitanysag", "Kapitanysag_ID", "Fokapitanysag" };
    var kiválasztottak = new List<Dictionary<string, string>>();
    var felhasznaltRendorIdk = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    Console.WriteLine(new string('=', 80));
    Console.WriteLine("    DRÓNOPERÁTOR-JELÖLTEK VÉLETLENSZERŰ KIVÁLASZTÁSA");
    Console.WriteLine(new string('=', 80));
    Console.WriteLine($"{ "Főkapitányság",-62} {"Kiválasztva",11}");
    Console.WriteLine(new string('-', 80));

    foreach (var dron in dronok)
    {
        string nev = EgeszitseKiNevet(dron["Rendőri szervezet"]);
        if (!kvotak.TryGetValue(nev, out int darab))
            throw new InvalidDataException($"Ismeretlen drónos főkapitányság: {nev}");

        var szervezetIdk = szervezetek
            .Where(s => s["Megnevezés"].Trim() == nev ||
                        s["Irányító főkapitányság"].Trim() == nev)
            .Select(s => s["ID"].Trim())
            .ToHashSet();

        if (szervezetIdk.Count == 0)
            throw new InvalidDataException($"Nem található szervezet: {nev}");

        // Csoportosítás azonosító szerint: egy rendőr csak egyszer kerülhet a kalapba.
        var jeloltek = rendorok
            .Where(r => szervezetIdk.Contains(r["Kapitanysag_ID"].Trim()))
            .Where(r => !string.IsNullOrWhiteSpace(r["Rendor_ID"]))
            .Where(r => !felhasznaltRendorIdk.Contains(r["Rendor_ID"].Trim()))
            .GroupBy(r => r["Rendor_ID"].Trim())
            .Select(g => g.First())
            .ToList();

        if (jeloltek.Count < darab)
            throw new InvalidDataException(
                $"{nev}: csak {jeloltek.Count} különböző rendőr érhető el, de {darab} szükséges.");

        // Fisher–Yates: minden jelölt azonos eséllyel kerülhet be a mintába.
        for (int i = 0; i < darab; i++)
        {
            int j = RandomNumberGenerator.GetInt32(i, jeloltek.Count);
            (jeloltek[i], jeloltek[j]) = (jeloltek[j], jeloltek[i]);

            var r = jeloltek[i];
            felhasznaltRendorIdk.Add(r["Rendor_ID"].Trim());
            kiválasztottak.Add(new Dictionary<string, string>
            {
                ["Rendor_ID"] = r["Rendor_ID"].Trim(),
                ["Megye"] = r["Megye"],
                ["Kapitanysag"] = r["Kapitanysag"],
                ["Kapitanysag_ID"] = r["Kapitanysag_ID"].Trim(),
                ["Fokapitanysag"] = nev
            });
        }

        Console.WriteLine($"{nev,-62} {darab,11} fő");
    }

    if (kiválasztottak.Count != kvotak.Values.Sum())
        throw new InvalidDataException("Nem sikerült minden kvótát teljesíteni.");

    using (var iro = new StreamWriter(kimenetFajl, false, new UTF8Encoding(true)))
    {
        iro.WriteLine(string.Join(";", kimenetiOszlopok));
        foreach (var rendor in kiválasztottak)
            iro.WriteLine(string.Join(";", kimenetiOszlopok.Select(oszlop => CsvMezo(rendor[oszlop]))));
    }

    Console.WriteLine(new string('-', 80));
    Console.WriteLine($"{"ÖSSZESEN",-62} {kiválasztottak.Count,11} fő");
    Console.WriteLine(new string('=', 80));
    Console.WriteLine($"Mentve ide: {kimenetFajl}");
    Console.WriteLine("Megjegyzés: a forrásban Rendor_ID szerepel, nem külön jelvényszám.");
}
catch (Exception ex)
{
    Console.Error.WriteLine("Hiba: " + ex.Message);
    Environment.ExitCode = 1;
}

static string EgeszitseKiNevet(string nev) =>
    nev.Trim() == "Szabolcs-Szatmár Vármegyei Rendőr-főkapitányság"
        ? "Szabolcs-Szatmár-Bereg Vármegyei Rendőr-főkapitányság"
        : nev.Trim();

static string CsvMezo(string ertek)
{
    // RFC-szerű idézőjelezés a pontosvesszők, idézőjelek és sortörések miatt.
    if (ertek.Contains(';') || ertek.Contains('"') || ertek.Contains('\r') || ertek.Contains('\n'))
        return "\"" + ertek.Replace("\"", "\"\"") + "\"";
    return ertek;
}

static List<Dictionary<string, string>> CsvBeolvasas(string fajl)
{
    using var parser = new TextFieldParser(fajl, Encoding.UTF8);
    parser.TextFieldType = FieldType.Delimited;
    parser.SetDelimiters(";");
    parser.HasFieldsEnclosedInQuotes = true;

    string[] fejlec = parser.ReadFields()
        ?? throw new InvalidDataException("Üres CSV: " + fajl);
    var eredmeny = new List<Dictionary<string, string>>();

    while (!parser.EndOfData)
    {
        string[]? mezok = parser.ReadFields();
        if (mezok is null) continue;
        if (mezok.Length != fejlec.Length)
            throw new InvalidDataException("Eltérő oszlopszám: " + fajl);

        var sor = new Dictionary<string, string>();
        for (int i = 0; i < fejlec.Length; i++)
            sor[fejlec[i].Trim().TrimStart('\uFEFF')] = mezok[i];
        eredmeny.Add(sor);
    }
    return eredmeny;
}
