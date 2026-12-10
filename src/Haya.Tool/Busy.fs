namespace Haya.Tool

open Flap.Console
open Haya.Core
open System
open System.Threading.Tasks

/// The status shown on stderr while a slow command runs: a spinner with a phase label on a terminal,
/// the plain lines the tool has always printed otherwise. Never touches stdout. The pure text lives in `Haya.Core.Status`.
///
/// A `Sink` is the command's view of it: report a phase, print a warning above the spinner, and finish once with success or
/// failure. On a terminal `Sink` drives Flap's `Driver` (hides the cursor, redraws one line every 80 ms, restores the cursor
/// on Ctrl-C or exit and when finished). Off a terminal (a pipe, a redirect, `TERM=dumb`) nothing animates and no control
/// sequence is written: only the optional start line, the warnings and the optional end line, exactly as before the spinner.
module Busy =

    /// Report a phase (`Driver.update` on a terminal, nothing otherwise), print a warning line without breaking the spinner,
    /// and end. `Succeed tty plain`: `tty` is the text after the check mark, `plain` the line printed off a terminal (if any).
    /// `Fail` takes the text after the cross; it prints nothing off a terminal (the caller reports the error). Finishing twice
    /// is harmless: the first one counts.
    type Sink =
        { Phase: string -> unit
          Warn: string -> unit
          Succeed: string -> string option -> unit
          Fail: string -> unit }

    /// How a build reports: given the input labels, returns the `Sink` for it.
    type Start = string list -> Sink

    let private newline = Environment.NewLine

    /// The sink for `term`. `ticker` and `guard` are injected so tests never sleep and can fire Ctrl-C by hand. `termEnv` is the
    /// `TERM` variable. `plainStart` is the line printed off a terminal when work begins. Animates only when
    /// `Status.animates` says so (a terminal, not `TERM=dumb`).
    let create (term: Terminal) (ticker: Driver.Ticker) (guard: Driver.Guard) (termEnv: string option) (plainStart: string option) (label: string) : Sink =
        if Status.animates term.IsTty termEnv then
            let handle = Driver.startWithGuard ticker guard term Spinner.dots label
            { Phase = Driver.update handle
              // clear the spinner line first; the next frame is drawn below the warning
              Warn = fun message -> term.Write(Status.clearLine + message + newline)
              Succeed = fun text _ -> Driver.succeed handle text
              Fail = Driver.fail handle }
        else
            plainStart |> Option.iter (fun line -> term.Write(line + newline))
            { Phase = ignore
              Warn = fun message -> term.Write(message + newline)
              Succeed = fun _ plain -> plain |> Option.iter (fun line -> term.Write(line + newline))
              Fail = ignore }

    /// Set from `--no-color` at startup (Program.main): the spinner then draws without colour. `NO_COLOR` is handled by Flap.
    let mutable noColour = false

    /// The real one: stderr (so stdout stays data), 80 ms frames, cursor restored on Ctrl-C and exit.
    let stderr (plainStart: string option) (label: string) : Sink =
        let term = Terminal.stderr ()
        let term = if noColour then { term with SupportsColour = false; ColourLevel = ColourLevel.NoColour } else term
        create term (Driver.every 80) Driver.interruptGuard (Option.ofObj (Environment.GetEnvironmentVariable "TERM")) plainStart label

    /// The cache build as the explore verbs and `site` show it: on a terminal a spinner labelled "Building cache for X ...",
    /// otherwise the two plain lines (`Building cache for X ...`, `Cached N entities in S s`) on stderr.
    let onStderr : Start =
        fun labels ->
            let line = Status.buildingLine labels
            stderr (Some line) line

    /// No spinner: progress goes to `say` as plain lines (the MCP server and the rebuild-on-request path), warnings to stderr.
    let saying (say: string -> unit) : Start =
        fun labels ->
            say (Status.buildingLine labels)
            { Phase = ignore
              Warn = fun message -> eprintfn "%s" message
              Succeed = fun _ plain -> plain |> Option.iter say
              Fail = ignore }

    /// Runs `work`, then finishes the sink: `finish` turns the success value into the `Succeed` texts, `failText` is shown for
    /// an `Error` result; an exception finishes with `failText: message` and is raised again.
    let track (sink: Sink) (finish: 'a -> string * string option) (failText: string) (work: unit -> Task<Result<'a, string>>) : Task<Result<'a, string>> =
        task {
            try
                let! result = work ()
                match result with
                | Ok value ->
                    let tty, plain = finish value
                    sink.Succeed tty plain
                | Error _ -> sink.Fail failText
                return result
            with ex ->
                sink.Fail(failText + ": " + ex.Message)
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex).Throw()
                return Unchecked.defaultof<_>
        }
