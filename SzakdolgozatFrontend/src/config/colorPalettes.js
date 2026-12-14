const blue = {
  id: "blue", label: "Kék árnyalatok",
  colors: ["#3684C5", "#2B6BA7", "#20518A", "#16366B", "#0C1C4C", "#03022E"],
};

const inferno = {
  id: "inferno", label: "Inferno",
  colors: ["#000004", "#420A68", "#932667", "#DD513A", "#FCA50A", "#FCFFA4"],
};

export const barPalettes = [
  blue,
  { id: "vivid", label: "Élénk", colors: ["#0088FF", "#FF8800", "#22BB66", "#EE4488", "#8855DD", "#FFCC00"] },
  { id: "classic", label: "Klasszikus", colors: ["#4E79A7", "#F28E2B", "#E15759", "#76B7B2", "#59A14F", "#EDC948"] },
  { id: "balaton", label: "Balaton", colors: ["#168F9C", "#3478BD", "#184B6A", "#D4AB5B", "#65B8A6", "#677CA5"] },
  { id: "autumn", label: "Őszi erdő", colors: ["#B54A30", "#C79524", "#71833D", "#79553D", "#883B52", "#D8793E"] },
  { id: "pastel", label: "Pasztell", colors: ["#91CDB6", "#F0BAA0", "#B7A4D6", "#95BFE0", "#E4A6BE", "#DED08D"] },
  inferno,
];

export const mapPalettes = [

  { ...blue, colors: ["#AED2F5", "#72ABDD", ...blue.colors] },
  { id: "viridis", label: "Viridis", colors: ["#440154", "#414487", "#2A788E", "#22A884", "#7AD151", "#FDE725"] },
  inferno,
].flatMap((palette) => [
  palette,
  { id: `${palette.id}-reversed`, label: `${palette.label} (fordított)`, colors: [...palette.colors].reverse() },
]);

export function getPalette(chartType, id) {
  const palettes = chartType === "map" ? mapPalettes : barPalettes;
  return palettes.find((palette) => palette.id === id) ?? palettes[0];
}
