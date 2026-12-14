import { test } from "node:test";
import assert from "node:assert/strict";
import { errorMessage } from "./starSchemaService.js";

test("errors show the API message or a generic fallback, never raw exception details", () => {
  const message = "A kérés feldolgozása nem sikerült. Próbáld újra később.";
  assert.equal(errorMessage({ response: { data: { error: message } } }), message);
  assert.equal(errorMessage(new Error("Internal SQL connection details")), message);
  assert.equal(errorMessage({ response: { data: { detail: "Server stack trace" } } }), message);
  assert.equal(errorMessage({ code: "ERR_NETWORK" }), message);
});
