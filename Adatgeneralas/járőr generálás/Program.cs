
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

const int count = 15000;

string inputFile = "magyar_rendorsegi_szervek_2026.csv";
string outputFile = "police_officer_data.csv";

// CSV-fájl beolvasása
if (!File.Exists(inputFile))
{
    Console.WriteLine($"Nem található a fájl: {inputFile}");
    return;
}

var kapitanysagok = new List<(int Id, string Megye, string Nev)>();

foreach (string line in File.ReadLines(inputFile, Encoding.UTF8).Skip(1))
{
    if (string.IsNullOrWhiteSpace(line))
        continue;

    string[] columns = line.Split(';');

    if (columns.Length < 6)
        continue;

    int id = int.Parse(columns[0].Trim('\uFEFF'));
    string nev = columns[1].Trim();
    string tipus = columns[2].Trim();
    string megye = columns[5].Trim();

    // Csak a rendőrkapitányságokat használjuk
    if (tipus == "Rendőrkapitányság")
    {
        kapitanysagok.Add((id, megye, nev));
    }
}

if (kapitanysagok.Count == 0)
{
    Console.WriteLine("Nem található rendőrkapitányság!");
    return;
}

Random random = new Random();
HashSet<int> usedNumbers = new HashSet<int>();

// UTF-8 BOM: Excelben is megfelelő ékezetes karakterek
using (StreamWriter writer = new StreamWriter(
    outputFile, false, new UTF8Encoding(true)))
{
    writer.WriteLine(
        "Rendor_ID;Kapitanysag_ID;Megye;Kapitanysag");

    for (int i = 0; i < count; i++)
    {
        int rendorId;

        // Egyedi, ötjegyű rendőrazonosító
        do
        {
            rendorId = random.Next(10000, 100000);
        }
        while (!usedNumbers.Add(rendorId));

        // Véletlenszerű rendőrkapitányság kiválasztása
        int index = random.Next(kapitanysagok.Count);
        var kapitanysag = kapitanysagok[index];

        // Rekord kiírása
        writer.WriteLine(
            $"{rendorId};{kapitanysag.Id};" +
            $"{kapitanysag.Megye};{kapitanysag.Nev}");
    }
}

Console.WriteLine(
    $"Kész! {count} rendőr rekord generálva.");

Console.WriteLine(
    $"Felhasznált kapitányságok: {kapitanysagok.Count}");

Console.WriteLine(
    $"CSV fájl: {Path.GetFullPath(outputFile)}");
