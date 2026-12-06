// Loads the example classes so the example can be run and type-checked.
import * as ecomm from "./ecomm.ts";
import * as worker from "./worker/worker.ts";

console.log(`Exported classes: ${[...Object.keys(ecomm), ...Object.keys(worker)].join(", ")}`);
