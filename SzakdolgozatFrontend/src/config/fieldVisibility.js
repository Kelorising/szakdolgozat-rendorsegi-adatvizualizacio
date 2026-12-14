const hiddenColumns = {
  jarmu: new Set(["rendszam"]),
  jaror: new Set(["azonosito"]),
  ido: new Set(["perc"]),
};

const technicalColumns = new Set([
  "sebessegmeresid", "dronmeresid", "datumid", "idoid", "helyszinid",
  "jarmuid", "eszkozid", "rendorsegid", "jarorid", "operatorjarorid", "dronid",
  "forrassorszam", "forrassorazonosito", "forrasrendorid",
]);

export function isFieldVisible(dimensionId, columnId) {
  const id = columnId.toLowerCase();
  return !technicalColumns.has(id) && !hiddenColumns[dimensionId.toLowerCase()]?.has(id);
}
