namespace Haya.Core

/// Pure text for the spinner shown on stderr while a cache is built: labels, lines and the exact terminal byte
/// strings. No I/O and no clock, so the .NET tool and the Bun CLI (this file is compiled by Fable) print the same text.
///
/// Self-contained on purpose: Haya.Core does not reference Flap.Console. `hideCursor`, `showCursor`, `clearLine`,
/// `frames`, `animates`, `frameLine` and `finalLine` mirror `Flap.Console.Driver`, `Spinner` and `Capability`; `Driver`
/// is .NET only and keeps its helpers private, so the Bun side cannot call it. Tests check they equal Flap's output.
/// Width here is a simple UTF-16 unit count, so wide (CJK, emoji) text is only approximated; the .NET shell uses Flap's
/// real `Driver`, which measures display width.
module Status =

    /// "Opening NAME": the phase label while a project or solution is opened.
    let openingLabel (name: string) : string = "Opening " + name

    /// "Analysing NAME": the phase label while a project or solution is analysed.
    let analysingLabel (name: string) : string = "Analysing " + name

    /// "Building cache for A, B ...": the labels are the input file names.
    let buildingLine (labels: string list) : string =
        "Building cache for " + String.concat ", " labels + " ..."

    /// "Cached N entities in S s"; `seconds` comes from `seconds`.
    let cachedLine (entities: int) (seconds: string) : string =
        "Cached " + string entities + " entities in " + seconds + " s"

    /// Elapsed milliseconds as seconds with at most one decimal, halves rounded up, no trailing ".0":
    /// 0 -> "0", 1040 -> "1", 1050 -> "1.1", 2000 -> "2". Integer arithmetic, so no culture or float formatting differences.
    let seconds (elapsedMs: float) : string =
        let tenths = int (floor (elapsedMs / 100.0 + 0.5))
        if tenths % 10 = 0 then string (tenths / 10)
        else string (tenths / 10) + "." + string (tenths % 10)

    /// Whether to animate: only on a terminal that is not `TERM=dumb`. `NO_COLOR` and `--no-color` affect colour, not this.
    let animates (isTty: bool) (term: string option) : bool = isTty && term <> Some "dumb"

    /// Hide the cursor.
    let hideCursor = "\u001b[?25l"

    /// Show the cursor.
    let showCursor = "\u001b[?25h"

    /// Return to column 0 and erase the line.
    let clearLine = "\r\u001b[2K"

    /// The spinner frames: Braille dots when the terminal draws Unicode, `| / - \` otherwise.
    let frames (unicode: bool) : string list =
        if unicode then [ "⠋"; "⠙"; "⠹"; "⠸"; "⠼"; "⠴"; "⠦"; "⠧"; "⠇"; "⠏" ]
        else [ "|"; "/"; "-"; "\\" ]

    // `message` shortened to `room` units, ending in an ellipsis when it was cut.
    let private truncate (room: int) (message: string) : string =
        if message.Length <= room then message
        elif room <= 1 then "…"
        else message.Substring(0, room - 1) + "…"

    /// One spinner frame: clear the line, then the frame and the message, shortened so the line never wraps.
    let frameLine (width: int) (frame: string) (message: string) : string =
        let room = width - 1 - frame.Length - 1
        clearLine + frame + " " + (if room > 0 then truncate room message else "")

    /// The line that replaces the spinner when it finishes: clear, symbol, message, newline, cursor back.
    let finalLine (symbol: string) (message: string) : string =
        clearLine + symbol + " " + message + "\n" + showCursor
