// The analyser in a Worker, so the main thread stays free to animate the spinner and handle Ctrl-C while the (blocking)
// TypeScript program is built. Protocol: the main thread posts one `WorkerRequest`; the worker posts `{ phase }` messages,
// then exactly one `{ result }` or `{ error }`. See analyseAsync.ts for the caller.
import { analyseAll, AnalysisError } from "./analyser.ts";
import type { Analysis, Problem } from "./analyser.ts";
import { analysingLabel } from "../fable_output/Haya.Core/Status.ts";
import { basename } from "node:path";

export interface WorkerRequest {
  inputPath: string;
  cwd: string;
  withMembers: boolean;
  withMetrics?: boolean;
}

export type WorkerMessage =
  | { phase: string }
  | { result: Analysis }
  | { error: { problems: Problem[] } | { message: string } };

declare const self: { onmessage: ((e: { data: WorkerRequest }) => void) | null; postMessage: (m: WorkerMessage) => void };

self.onmessage = (e) => {
  const { inputPath, cwd, withMembers, withMetrics } = e.data;
  // one phase per input: the analyser is a single blocking program build, so this is the honest granularity
  self.postMessage({ phase: analysingLabel(basename(inputPath)) });
  try {
    self.postMessage({ result: analyseAll(inputPath, cwd, withMembers, withMetrics ?? false) });
  } catch (err) {
    self.postMessage({
      error: err instanceof AnalysisError ? { problems: err.problems } : { message: err instanceof Error ? err.message : String(err) },
    });
  }
};
