public static class StarSchemaRegistry
{
    public static IReadOnlyDictionary<string, FactDefinition> Facts { get; } =
        new Dictionary<string, FactDefinition>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["sebessegmeres"] = CreateSebessegmeres(),
            ["dronmeres"] = CreateDronmeres()
        };

    private static FactDefinition CreateSebessegmeres()
    {
        return new FactDefinition(
            Id: "sebessegmeres",
            DisplayName: "Kamera",
            TableName: "dbo.FactSebessegmeres", PrimaryKeyExpression: "f.SebessegmeresID", Measures: CreateMeasures(false),
            Geography: CreateGeography(),

            Dimensions: new Dictionary<string, DimensionDefinition>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["datum"] = new(
                    Id: "datum",
                    DisplayName: "Dátum",

                    JoinSql: """
                        INNER JOIN dbo.DimDatum AS d
                            ON f.DatumID = d.DatumID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["datum"] = new(
                            "datum",
                            "Dátum",
                            "date",
                            "d.Datum"
                        ),

                        ["ev"] = new(
                            "ev",
                            "Év",
                            "number",
                            "d.Ev"
                        ),

                        ["negyedev"] = new(
                            "negyedev",
                            "Negyedév",
                            "number",
                            "d.Negyedev"
                        ),

                        ["honap"] = new(
                            "honap",
                            "Hónap",
                            "number",
                            "d.Honap"
                        ),

                        ["nap"] = new(
                            "nap",
                            "Nap",
                            "number",
                            "d.Nap"
                        ),

                        ["hetnapja"] = new(
                            "hetnapja",
                            "Hét napja",
                            "number",
                            "d.HetNapjaISO"
                        ),

                        ["hetvege"] = new(
                            "hetvege",
                            "Hétvége",
                            "boolean",
                            "d.Hetvege"
                        )
                    }
                ),

                ["ido"] = new(
                    Id: "ido",
                    DisplayName: "Idő",

                    JoinSql: """
                        INNER JOIN dbo.DimIdo AS i
                            ON f.IdoID = i.IdoID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["ora"] = new(
                            "ora",
                            "Óra",
                            "number",
                            "i.Ora"
                        ),

                        ["perc"] = new(
                            "perc",
                            "Perc",
                            "number",
                            "i.Perc"
                        ),

                        ["napszak"] = new(
                            "napszak",
                            "Napszak",
                            "string",
                            "i.Napszak"
                        )
                    }
                ),

                ["helyszin"] = CreateHelyszinDimension(),

                ["jarmu"] = new(
                    Id: "jarmu",
                    DisplayName: "Jármű",

                    JoinSql: """
                        INNER JOIN dbo.DimJarmu AS j
                            ON f.JarmuID = j.JarmuID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["rendszam"] = new(
                            "rendszam",
                            "Rendszám",
                            "string",
                            "j.Rendszam"
                        ),

                        ["marka"] = new(
                            "marka",
                            "Márka",
                            "string",
                            "j.Marka"
                        )
                    }
                ),

                ["meresieszkoz"] = new(
                    Id: "meresieszkoz",
                    DisplayName: "Mérési eszköz",

                    JoinSql: """
                        INNER JOIN dbo.DimMeresiEszkoz AS e
                            ON f.EszkozID = e.EszkozID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["tipus"] = new(
                            "tipus",
                            "Eszköztípus",
                            "string",
                            "e.EszkozTipus"
                        ),

                        ["azonosito"] = new(
                            "azonosito",
                            "Eszköz azonosítója",
                            "string",
                            "e.ForrasEszkozAzonosito"
                        )
                    }
                ),

                ["rendorseg"] = CreateRendorsegDimension(),

                ["jaror"] = new(
                    Id: "jaror",
                    DisplayName: "Járőr",

                    JoinSql: """
                        INNER JOIN dbo.DimJaror AS p
                            ON f.JarorID = p.JarorID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["azonosito"] = new(
                            "azonosito",
                            "Járőr azonosítója",
                            "number",
                            "p.ForrasRendorID"
                        )
                    }
                )
            }
        );
    }

    private static FactDefinition CreateDronmeres()
    {
        return new FactDefinition(
            Id: "dronmeres",
            DisplayName: "Drón",
            TableName: "dbo.FactDronMeres", PrimaryKeyExpression: "f.DronMeresID", Measures: CreateMeasures(true),
            Geography: CreateGeography(),

            Dimensions: new Dictionary<string, DimensionDefinition>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["datum"] = new(
                    Id: "datum",
                    DisplayName: "Dátum",

                    JoinSql: """
                        INNER JOIN dbo.DimDatum AS d
                            ON f.DatumID = d.DatumID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["datum"] = new("datum", "Dátum", "date", "d.Datum"),
                        ["ev"] = new("ev", "Év", "number", "d.Ev"),
                        ["negyedev"] = new("negyedev", "Negyedév", "number", "d.Negyedev"),
                        ["honap"] = new("honap", "Hónap", "number", "d.Honap"),
                        ["nap"] = new("nap", "Nap", "number", "d.Nap"),
                        ["hetnapja"] = new("hetnapja", "Hét napja", "number", "d.HetNapjaISO"),
                        ["hetvege"] = new("hetvege", "Hétvége", "boolean", "d.Hetvege")
                    }
                ),

                ["ido"] = new(
                    Id: "ido",
                    DisplayName: "Idő",

                    JoinSql: """
                        INNER JOIN dbo.DimIdo AS i
                            ON f.IdoID = i.IdoID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["ora"] = new("ora", "Óra", "number", "i.Ora"),
                        ["perc"] = new("perc", "Perc", "number", "i.Perc"),
                        ["napszak"] = new("napszak", "Napszak", "string", "i.Napszak")
                    }
                ),

                ["helyszin"] = CreateHelyszinDimension(),

                ["dron"] = new(
                    Id: "dron",
                    DisplayName: "Drón",

                    JoinSql: """
                        INNER JOIN dbo.DimDron AS dr
                            ON f.DronID = dr.DronID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["azonosito"] = new(
                            "azonosito",
                            "Drón azonosítója",
                            "number",
                            "dr.ForrasDronID"
                        ),

                        ["szervezet"] = new(
                            "szervezet",
                            "Rendőri szervezet",
                            "string",
                            "dr.RendoriSzervezet"
                        )
                    }
                ),

                ["rendorseg"] = CreateRendorsegDimension(),

                ["jaror"] = new(
                    Id: "jaror",
                    DisplayName: "Járőr",

                    JoinSql: """
                        INNER JOIN dbo.DimJaror AS p
                            ON f.OperatorJarorID = p.JarorID
                        """,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["azonosito"] = new(
                            "azonosito",
                            "Járőr azonosítója",
                            "number",
                            "p.ForrasRendorID"
                        )
                    }
                ),

                ["jarmu"] = new(
                    Id: "jarmu",
                    DisplayName: "Jármű",

                    JoinSql: """
                        INNER JOIN dbo.BridgeDronMeresJarmu AS b
                            ON f.DronMeresID = b.DronMeresID

                        INNER JOIN dbo.DimJarmu AS j
                            ON b.JarmuID = j.JarmuID
                        """,

                    IsMultiValued: true,

                    Columns: new Dictionary<string, ColumnDefinition>(
                        StringComparer.OrdinalIgnoreCase)
                    {
                        ["rendszam"] = new(
                            "rendszam",
                            "Rendszám",
                            "string",
                            "j.Rendszam"
                        ),

                        ["marka"] = new(
                            "marka",
                            "Márka",
                            "string",
                            "j.Marka"
                        )
                    }
                )
            }
        );
    }

    private static DimensionDefinition CreateHelyszinDimension()
    {
        return new DimensionDefinition(
            Id: "helyszin",
            DisplayName: "Helyszín",

            JoinSql: """
                INNER JOIN dbo.DimHelyszin AS h
                    ON f.HelyszinID = h.HelyszinID
                """,

            Columns: new Dictionary<string, ColumnDefinition>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["varmegye"] = new(
                    "varmegye",
                    "Vármegye",
                    "string",
                    "h.Varmegye"
                ),

                ["telepules"] = new(
                    "telepules",
                    "Település",
                    "string",
                    "h.Telepules"
                ),

                ["uttipus"] = new(
                    "uttipus",
                    "Úttípus",
                    "string",
                    "h.Uttipus"
                ),

                ["telepitesihely"] = new(
                    "telepitesihely",
                    "Telepítési hely jellege",
                    "string",
                    "h.TelepitesiHelyJellege"
                ),

                ["utszam"] = new(
                    "utszam",
                    "Útszám",
                    "string",
                    "h.Utszam"
                ),

                ["kilometerszelveny"] = new(
                    "kilometerszelveny",
                    "Kilométerszelvény",
                    "number",
                    "h.KilometerSzelvenyKm"
                )
            }
        );
    }

    private static DimensionDefinition CreateRendorsegDimension()
    {
        return new DimensionDefinition(
            Id: "rendorseg",
            DisplayName: "Rendőrség",

            JoinSql: """
                INNER JOIN dbo.DimRendorseg AS r
                    ON f.RendorsegID = r.RendorsegID
                """,

            Columns: new Dictionary<string, ColumnDefinition>(
                StringComparer.OrdinalIgnoreCase)
            {
                ["megnevezes"] = new(
                    "megnevezes",
                    "Megnevezés",
                    "string",
                    "r.Megnevezes"
                ),

                ["szervezettipus"] = new(
                    "szervezettipus",
                    "Szervezet típusa",
                    "string",
                    "r.SzervezetTipus"
                ),

                ["szekhely"] = new(
                    "szekhely",
                    "Székhely",
                    "string",
                    "r.Szekhely"
                ),

                ["fokapitanysag"] = new(
                    "fokapitanysag",
                    "Irányító főkapitányság",
                    "string",
                    "r.IranyitoFokapitanysag"
                ),

                ["varmegye"] = new(
                    "varmegye",
                    "Vármegye",
                    "string",
                    "r.Varmegye"
                )
            }
        );
    }
    private static GeographyDefinition CreateGeography() => new(
        "f.Latitude", "f.Longitude",
        "LEFT JOIN dbo.DimHelyszin AS h ON f.HelyszinID = h.HelyszinID",
        "h.Varmegye", "h.Telepules");

    private static Dictionary<string, MeasureDefinition> CreateMeasures(bool drone)
    {
        var measures = new Dictionary<string, MeasureDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["meresekSzama"] = new("meresekSzama", "Mérések száma", "number", "1", ["count"], "count")
        };
        void Numeric(string id, string label, string expression, bool sum = false)
            => measures.Add(id, new(id, label, "number", expression,
                sum ? ["avg", "min", "max", "sum"] : ["avg", "min", "max"], "avg"));

        void Violation(string id, string label, string column)
            => measures.Add(id, new(id, label, "number", $"CAST(f.{column} AS bigint)", ["sum"], "sum"));
        if (drone)
        {
            Numeric("erintettJarmuvekSzama", "Érintett járművek száma (mérésenként rögzített)", "f.ErintettJarmuvekSzama", true);
            Numeric("helyszinMerete", "Helyszín mérete (m²)", "f.HelyszinMereteM2");
        }
        else
        {
            Numeric("mertSebesseg", "Mért sebesség (km/h)", "f.MertSebesseg");
            Numeric("sebesseghatar", "Sebességhatár (km/h)", "f.Sebesseghatar");
            Numeric("sebessegtullepes", "Sebességtúllépés (km/h)", "f.Sebessegtullepes", true);
            Violation("gyorshajtas", "Gyorshajtások száma", "Gyorshajtas");
            Violation("ovSzabalytalansag", "Övszabálytalanságok száma", "OvSzabalytalansag");
            Violation("pirosLampaSzabalytalansag", "Piroslámpa-szabálytalanságok száma", "PirosLampaSzabalytalansag");
            Violation("buszsavSzabalytalansag", "Buszsáv-szabálytalanságok száma", "BuszsavSzabalytalansag");
            Violation("forgalommalSzemben", "Forgalommal szemben haladások száma", "ForgalommalSzemben");
        }
        return measures;
    }
}
