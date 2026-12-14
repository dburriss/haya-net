// No decorator and nothing reaches it: no app's classes use it, so it belongs to no app. The project declares three apps, so the
// types that no app reaches are counted apart, as "unplaced" (ADR038).
export class LegacyReport {
  rows(lines: string[]): number {
    let count = 0;
    for (const line of lines) {
      if (line.length > 0) {
        count++;
      }
    }
    return count;
  }
}
