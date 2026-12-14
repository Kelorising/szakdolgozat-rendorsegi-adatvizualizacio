
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

class Program
{
    static void Main()
    {
        const int kamerakSzama = 160;
        const int minimumKamera = 5;

        string[] megyek =
        {
            "Bács-Kiskun",
            "Baranya",
            "Békés",
            "Borsod-Abaúj-Zemplén",
            "Csongrád-Csanád",
            "Fejér",
            "Győr-Moson-Sopron",
            "Hajdú-Bihar",
            "Heves",
            "Jász-Nagykun-Szolnok",
            "Komárom-Esztergom",
            "Nógrád",
            "Pest",
            "Somogy",
            "Szabolcs-Szatmár-Bereg",
            "Tolna",
            "Vas",
            "Veszprém",
            "Zala",
            "Budapest"
        };

        Random random = new Random();
        List<string> kiosztottMegyek = new List<string>();

        // Minden megyének legalább 5 kamera
        foreach (string megye in megyek)
        {
            int minimum = megye == "Budapest" ? 10 : 5;
            
            for (int i = 0; i < minimum; i++)
            {
                kiosztottMegyek.Add(megye);
            }
        }

        // A fennmaradó kamerák véletlenszerű kiosztása
        while (kiosztottMegyek.Count < kamerakSzama)
        {
            int index = random.Next(megyek.Length);
            kiosztottMegyek.Add(megyek[index]);
        }

        // Kamerák véletlenszerű sorrendbe keverése
        kiosztottMegyek = kiosztottMegyek
            .OrderBy(x => random.Next())
            .ToList();

        string fajlNev = "kamerak.csv";

        using (StreamWriter writer = new StreamWriter(
            fajlNev, false, new UTF8Encoding(true)))
        {
            writer.WriteLine("KameraAzonosito;Megye");

            for (int i = 0; i < kamerakSzama; i++)
            {
                string azonosito = $"VH{i + 1:D4}";
                string megye = kiosztottMegyek[i];

                writer.WriteLine($"{azonosito};{megye}");
            }
        }

        Console.WriteLine($"CSV fájl létrehozva: {fajlNev}");
        Console.WriteLine($"Kamerák száma: {kamerakSzama}");

        // Megyénkénti darabszámok
        Console.WriteLine("\nKamerák eloszlása:");

        foreach (string megye in megyek)
        {
            int darab = kiosztottMegyek.Count(x => x == megye);
            Console.WriteLine($"{megye}: {darab} db");
        }
    }
}
