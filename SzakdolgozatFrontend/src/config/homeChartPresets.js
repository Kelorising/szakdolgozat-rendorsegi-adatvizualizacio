const countMeasure = { measureId: "meresekSzama", aggregation: "count" };

function configuration(factId, dimensionId, columnId, measure = countMeasure, chartType = "bar", appearance = {}) {
  return {
    chartType,
    appearance: { barPaletteId: "blue", mapPaletteId: "blue", barColorMode: "single", ...appearance },
    factId,
    ...(chartType === "map" ? { map: { levelId: "county", county: null, settlement: null } } : {}),
    xAxis: { dimensionId, columnId },
    ySource: "measure",

    yAxis: { dimensionId, columnId },
    measure: { ...measure },
    filters: [],
    filterLogic: "and",
    filterGroupLogic: { x: "and", y: "and" },
  };
}

const positiveExcess = {
  id: "positive-excess", side: "y", dimensionId: "fact", columnId: "sebessegtullepes",
  dataType: "number", operator: "gt", value: "0", to: "",
};

export const HOME_CHART_PRESETS = [
  {
    id: "average-speeding-by-county",
    title: "Mennyivel lépték túl a sebességhatárt vármegyénként átlagosan?",
    description: "",
    config: { ...configuration("sebessegmeres", "helyszin", "varmegye", {
      measureId: "sebessegtullepes", aggregation: "avg",
    }, "map", { mapPaletteId: "inferno" }), filters: [{ ...positiveExcess }] },
  },
  {
    id: "speeding-by-hour",
    title: "A nap melyik órájában rögzítették a legtöbb gyorshajtást?",
    description: "Rögzített gyorshajtások száma óránként.",
    config: configuration("sebessegmeres", "ido", "ora", {
      measureId: "gyorshajtas", aggregation: "sum",
    }, "line", { barPaletteId: "vivid" }),
  },
  {
    id: "speeding-count-by-road-type",
    title: "Melyik úttípuson rögzítették a legtöbb sebességtúllépést?",
    description: "A magyarországi utakon rögzített sebességtúllépések aránya úttípusonként.",
    config: { ...configuration("sebessegmeres", "helyszin", "uttipus", countMeasure,
      "pie", { barPaletteId: "autumn" }), filters: [{ ...positiveExcess }] },
  },
  {
    id: "speeding-count-and-average-by-county",
    title: "Egymáshoz képest hogy alakul az átlagos sebességtúllépések mértéke és a mérések száma?",
    description: "Egy pont egy vármegye. X: pozitív túllépések száma (db); Y: átlagos túllépésük (km/h).",
    config: { ...configuration("sebessegmeres", "helyszin", "varmegye", {
      measureId: "sebessegtullepes", aggregation: "avg",
    }, "scatter", { barPaletteId: "balaton" }),
      scatter: {
        xMeasure: { ...countMeasure },
        yMeasure: { measureId: "sebessegtullepes", aggregation: "avg" },
      },
      filters: [{ ...positiveExcess }],
    },
  },
  {
    id: "seat-belt-violations-by-weekday",
    title: "A hét melyik napján rögzítették a legtöbb övszabálytalanságot?",
    description: "Rögzített övszabálytalanságok száma hétfőtől vasárnapig.",
    config: configuration("sebessegmeres", "datum", "hetnapja", {
      measureId: "ovSzabalytalansag", aggregation: "sum",
    }, "bar", { barPaletteId: "classic", barColorMode: "sequence" }),
  },
  {
    id: "drone-vehicles-by-month",
    title: "Hány jármű érintett közúti balesetekben havonta?",
    description: "Adott balesetben több jármű is érintett lehet, ezért a diagram nem a konkrét balesetek számát mutatja.",
    selectYear: true,
    config: configuration("dronmeres", "datum", "honap", {
      measureId: "erintettJarmuvekSzama", aggregation: "sum",
    }, "line", { barPaletteId: "balaton" }),
  },
  {
    id: "veda-fixed-measurement-locations",
    title: "Hol került telepítésre VÉDA kapu Magyarországon?",
    description: "A Magyarországon telepített VÉDA kapuk földrajzilag pontos helyszínei.",
    config: { ...configuration("sebessegmeres", "helyszin", "varmegye", countMeasure,
      "map", { mapPaletteId: "blue", mapPointMode: "location" }),
      map: { levelId: "point", county: null, settlement: null },
      filters: [{ id: "fixed-camera", side: "y", dimensionId: "fact", columnId: "forrasTipus",
        dataType: "string", operator: "eq", value: "FIX_KKEP", to: "" }],
    },
  },
  {
    id: "violation-profile-by-road-type",
    title: "Adott úttípusokon milyen szabályszegések jellemzőek?",
    description: "Öt főbb rögzített szabálytalanságtípus összevetése.",
    config: { ...configuration("sebessegmeres", "helyszin", "uttipus", countMeasure,
      "radar", { barPaletteId: "classic" }),
      radarAxes: ["gyorshajtas", "ovSzabalytalansag", "pirosLampaSzabalytalansag", "buszsavSzabalytalansag", "forgalommalSzemben"]
        .map(measureId => ({ id: `home-${measureId}`, measureId, aggregation: "sum" })),
    },
  },
];
