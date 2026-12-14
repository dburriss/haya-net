// `analyseAll` in a Worker (worker.ts): the same Analysis, or the same AnalysisError, but the calling thread is not blocked.
// `bun build --compile haya.ts analyser/worker.ts` embeds the worker in the binary (see package.json `build`).
import { AnalysisError } from "./analyser.ts";
import type { Analysis } from "./analyser.ts";
import type { WorkerMessage, WorkerRequest } from "./worker.ts";

/**
 * Where the worker script is. From source it sits beside this file. In a `bun build --compile` binary the entry points
 * are embedded under the virtual `/$bunfs/root` at their path relative to the project root, and `import.meta.url` of the
 * bundled code is the binary itself, so the path is spelled out.
 */
const workerUrl = (): URL | string =>
  import.meta.url.includes("$bunfs") ? "/$bunfs/root/analyser/worker.ts" : new URL("./worker.ts", import.meta.url);

/**
 * Analyses `inputPath` off the main thread. `onPhase` receives the label of each phase (as it starts). Rejects with the
 * AnalysisError the synchronous `analyseAll` would throw (problems intact), or an Error for anything else.
 */
export const analyseAllAsync = (inputPath: string, cwd: string, withMembers: boolean, onPhase: (label: string) => void = () => {}, withMetrics = false): Promise<Analysis> =>
  new Promise((resolve, reject) => {
    const worker = new Worker(workerUrl());
    let settled = false;
    const finish = (settle: () => void) => {
      if (settled) return;
      settled = true;
      void worker.terminate();
      settle();
    };
    worker.onmessage = (e: MessageEvent<WorkerMessage>) => {
      const m = e.data;
      if ("phase" in m) onPhase(m.phase);
      else if ("result" in m) finish(() => resolve(m.result));
      else if ("problems" in m.error) {
        const problems = m.error.problems;
        finish(() => reject(new AnalysisError(problems)));
      } else {
        const message = m.error.message;
        finish(() => reject(new Error(message)));
      }
    };
    worker.onerror = (e: ErrorEvent) => finish(() => reject(new Error(e.message || "the analysis worker failed")));
    worker.postMessage({ inputPath, cwd, withMembers, withMetrics } satisfies WorkerRequest);
  });
