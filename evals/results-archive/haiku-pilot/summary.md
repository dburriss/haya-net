# Eval summary

Model `claude-haiku-5-5`, 360 runs, 3 repeat(s). Generated 2026-11-30T19:23:38.466Z.

Rescored from `/Users/devon.burriss/Documents/ws/dburriss/haya-net/evals/results/pilot-haiku`: 360 strict (ANSWER: line), 0 heuristic (blast, no ANSWER: line), 0 legacy (containment verdict kept, preview strict reading added; 0 flip(s), see flips.tsv).

## Accuracy per tier (strict)

| arm | medium | hard | all |
| --- | ---: | ---: | ---: |
| bare | 63% (30/48) | 63% (45/72) | 63% (75/120) |
| baseline | 92% (44/48) | 82% (59/72) | 86% (103/120) |
| cli | 98% (47/48) | 83% (60/72) | 89% (107/120) |

## Per arm and task kind

| arm | kind | runs | accuracy (strict) | containment | format failures | mean cost (USD) | mean tokens (all) | mean output tokens | mean turns | mean tool calls | mean tool errors | mean haya calls | mean codegraph calls | mean secs |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bare | system | 60 | 45% | 81% | 9 | 0.0277 | 490255 | 13502 | 23.0 | 21.8 | 0.3 | 0.0 | 0.0 | 67.6 |
| bare | code | 60 | 80% | 100% | 0 | 0.0039 | 70789 | 2321 | 9.4 | 8.3 | 0.0 | 0.0 | 0.0 | 13.7 |
| bare | all | 120 | 63% | 88% | 9 | 0.0157 | 280522 | 7912 | 16.1 | 15.1 | 0.1 | 0.0 | 0.0 | 40.4 |
| baseline | system | 60 | 85% | 94% | 1 | 0.0170 | 283881 | 8665 | 15.8 | 14.7 | 0.3 | 0.0 | 0.0 | 43.3 |
| baseline | code | 60 | 87% | 100% | 0 | 0.0034 | 53321 | 1818 | 7.5 | 6.5 | 0.0 | 0.0 | 0.0 | 9.4 |
| baseline | all | 120 | 86% | 96% | 1 | 0.0101 | 168601 | 5242 | 11.6 | 10.6 | 0.2 | 0.0 | 0.0 | 26.2 |
| cli | system | 60 | 88% | 97% | 0 | 0.0055 | 79443 | 5168 | 27.7 | 26.7 | 2.2 | 26.1 | 0.0 | 23.5 |
| cli | code | 60 | 90% | 100% | 0 | 0.0035 | 77299 | 1883 | 8.8 | 7.8 | 0.5 | 2.9 | 0.0 | 11.2 |
| cli | all | 120 | 89% | 98% | 0 | 0.0045 | 78371 | 3526 | 18.2 | 17.2 | 1.3 | 14.5 | 0.0 | 17.4 |

## Per arm and tier

| arm | tier | runs | accuracy (strict) | partial | mean cost (USD) | mean turns | mean tool calls | mean haya calls |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| bare | medium | 48 | 63% | 0.72 | 0.0081 | 14.9 | 13.9 | 0.0 |
| bare | hard | 72 | 63% | 0.73 | 0.0208 | 16.9 | 15.9 | 0.0 |
| bare | all | 120 | 63% | 0.72 | 0.0157 | 16.1 | 15.1 | 0.0 |
| baseline | medium | 48 | 92% | 0.95 | 0.0059 | 9.7 | 8.7 | 0.0 |
| baseline | hard | 72 | 82% | 0.86 | 0.0130 | 12.9 | 11.9 | 0.0 |
| baseline | all | 120 | 86% | 0.90 | 0.0101 | 11.6 | 10.6 | 0.0 |
| cli | medium | 48 | 98% | 0.98 | 0.0027 | 10.1 | 9.1 | 7.3 |
| cli | hard | 72 | 83% | 0.90 | 0.0057 | 23.6 | 22.6 | 19.3 |
| cli | all | 120 | 89% | 0.93 | 0.0045 | 18.2 | 17.2 | 14.5 |

## Accuracy per system-task subtype

| arm | ownership |
| --- | ---: |
| bare | 0% (0/3) |
| baseline | 100% (3/3) |
| cli | 100% (3/3) |

Ownership facts (team, tier, lifecycle) exist only in the annotations, so the `bare` arm is not expected to answer them.

Accuracy is the strict ANSWER-line score. Containment is the old substring check on the whole answer (not available for blast tasks), kept for comparison with older runs; format failures are runs whose final ANSWER: line was missing or malformed.

Tokens (all) = input + output + cache creation + cache read. Cost is `total_cost_usd` from the claude result.

## Per task

| task | tier | kind | bare correct | baseline correct | cli correct |
| --- | --- | --- | ---: | ---: | ---: |
| M01 | medium | system | 3/3 | 3/3 | 3/3 |
| M02 | medium | system | 0/3 | 3/3 | 3/3 |
| M03 | medium | system | 0/3 | 3/3 | 3/3 |
| M04 | medium | system | 0/3 | 0/3 | 3/3 |
| M05 | medium | system | 3/3 | 3/3 | 3/3 |
| M06 | medium | system | 0/3 | 3/3 | 3/3 |
| M07 | medium | system | 3/3 | 3/3 | 3/3 |
| M08 | medium | system | 0/3 | 3/3 | 3/3 |
| H01 | hard | system | 1/3 | 1/3 | 2/3 |
| H02 | hard | system | 0/3 | 1/3 | 0/3 |
| H03 | hard | system | 0/3 | 3/3 | 3/3 |
| H04 | hard | system | 2/3 | 3/3 | 2/3 |
| H05 | hard | system | 3/3 | 3/3 | 3/3 |
| H06 | hard | system | 0/3 | 2/3 | 3/3 |
| H07 | hard | system | 0/3 | 2/3 | 3/3 |
| H08 | hard | system | 3/3 | 3/3 | 3/3 |
| H09 | hard | system | 3/3 | 3/3 | 3/3 |
| H10 | hard | system | 3/3 | 3/3 | 1/3 |
| H11 | hard | system | 0/3 | 3/3 | 3/3 |
| H12 | hard | system | 3/3 | 3/3 | 3/3 |
| MC01 | medium | code | 3/3 | 3/3 | 3/3 |
| MC02 | medium | code | 3/3 | 3/3 | 3/3 |
| MC03 | medium | code | 3/3 | 3/3 | 2/3 |
| MC04 | medium | code | 0/3 | 2/3 | 3/3 |
| MC05 | medium | code | 3/3 | 3/3 | 3/3 |
| MC06 | medium | code | 3/3 | 3/3 | 3/3 |
| MC07 | medium | code | 3/3 | 3/3 | 3/3 |
| MC08 | medium | code | 3/3 | 3/3 | 3/3 |
| HC01 | hard | code | 3/3 | 3/3 | 3/3 |
| HC02 | hard | code | 3/3 | 3/3 | 3/3 |
| HC03 | hard | code | 3/3 | 3/3 | 3/3 |
| HC04 | hard | code | 3/3 | 3/3 | 3/3 |
| HC05 | hard | code | 0/3 | 1/3 | 1/3 |
| HC06 | hard | code | 3/3 | 3/3 | 3/3 |
| HC07 | hard | code | 3/3 | 3/3 | 3/3 |
| HC08 | hard | code | 3/3 | 3/3 | 3/3 |
| HC09 | hard | code | 3/3 | 3/3 | 3/3 |
| HC10 | hard | code | 0/3 | 0/3 | 0/3 |
| HC11 | hard | code | 3/3 | 3/3 | 3/3 |
| HC12 | hard | code | 0/3 | 1/3 | 3/3 |

## Partial credit

Mean partial score of the strict ANSWER-line scorer (location: file, class and member of three; app-team and app-external: fields right of two; apps and blast: Jaccard of the app set; chain: longest common subsequence over the longer chain; count and value: 1 or 0).

| arm | runs | mean partial | blast runs | blast exact |
| --- | ---: | ---: | ---: | ---: |
| bare | 120 | 0.72 | 0 | - |
| baseline | 120 | 0.90 | 0 | - |
| cli | 120 | 0.93 | 0 | - |

## Go / no-go

Rule (from `research/agent-code-context.md`): continue if the Haya arm matches baseline correctness with clearly fewer
tokens or turns, or answers system questions the baseline gets wrong. Here the Haya arm is `cli`; `static` separates
the content from the delivery.

- cli vs baseline accuracy: 89% vs 86% (matches or beats)
- mean tokens: 78371 vs 168601 (clearly fewer, at least 20% less)
- mean turns: 18.2 vs 11.6 (not clearly fewer)
- system questions: 88% vs 85% (cli answers more)

**Indicative verdict: GO.** 
