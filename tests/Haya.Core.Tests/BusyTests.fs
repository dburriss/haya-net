module BusyTests

open System
open System.Threading.Tasks
open Flap.Console
open Haya.Core
open Haya.Tool
open Xunit

// The spinner shell (`Busy`) on a fake terminal with an injected ticker and guard: no timers, no sleeping, no real console.

let private clear = Status.clearLine
let private hide = Status.hideCursor
let private show = Status.showCursor
let private nl = Environment.NewLine

let private fake (isTty: bool) =
    let log = ResizeArray<string>()
    let term: Terminal =
        { Write = log.Add
          Width = fun () -> 60
          Height = fun () -> 24
          OnResize = Terminal.noResize
          IsTty = isTty
          SupportsColour = false
          ColourLevel = NoColour
          Links = false
          Glyphs = GlyphSet.Unicode
          Theme = Theme.defaultTheme }
    term, log

/// A ticker and a guard the test fires by hand.
type private Manual() =
    member val Tick: unit -> unit = ignore with get, set
    member val Restore: unit -> unit = ignore with get, set
    member val TickerDisposed = false with get, set
    member val GuardDisposed = false with get, set
    member m.Ticker: Driver.Ticker =
        fun cb ->
            m.Tick <- cb
            { new IDisposable with member _.Dispose() = m.TickerDisposed <- true }
    member m.Guard: Driver.Guard =
        fun restore ->
            m.Restore <- restore
            { new IDisposable with member _.Dispose() = m.GuardDisposed <- true }

let private success = Symbols.paint NoColour Theme.defaultTheme GlyphSet.Unicode Symbol.Success
let private failure = Symbols.paint NoColour Theme.defaultTheme GlyphSet.Unicode Symbol.Failure

let private frame (text: string) (n: int) = Driver.frameLine 60 (Spinner.dots.Frames.[n]) text

[<Fact>]
let ``a terminal gets hide, frames, a phase change and a final line that restores the cursor`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard (Some "xterm") (Some "ignored") "Building cache for Example.sln ..."
    Assert.Equal<string list>([ hide; frame "Building cache for Example.sln ..." 0 ], List.ofSeq log)
    m.Tick ()
    sink.Phase(Status.openingLabel "Example.sln")
    m.Tick ()
    sink.Phase(Status.analysingLabel "Example")
    m.Tick ()
    sink.Succeed "Cached 28 entities in 1.4 s" (Some "ignored")
    let expected =
        [ hide
          frame "Building cache for Example.sln ..." 0
          frame "Building cache for Example.sln ..." 1
          frame "Opening Example.sln" 2
          frame "Analysing Example" 3
          clear + success + " Cached 28 entities in 1.4 s" + "\n" + show ]
    Assert.Equal<string list>(expected, List.ofSeq log)
    Assert.True m.TickerDisposed
    Assert.True m.GuardDisposed

// The same bytes src/Haya.Bun/status.test.ts pins for the Bun shell, so both stacks print identical output.
[<Fact>]
let ``the exact bytes of a terminal run are the golden string the Bun shell also asserts`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Building cache for Example.sln ..."
    m.Tick ()
    sink.Phase "Opening Example.sln"
    m.Tick ()
    sink.Phase "Analysing Example"
    m.Tick ()
    sink.Succeed "Cached 28 entities in 1.4 s" None
    let golden =
        "\u001b[?25l"
        + "\r\u001b[2K⠋ Building cache for Example.sln ..."
        + "\r\u001b[2K⠙ Building cache for Example.sln ..."
        + "\r\u001b[2K⠹ Opening Example.sln"
        + "\r\u001b[2K⠸ Analysing Example"
        + "\r\u001b[2K✔ Cached 28 entities in 1.4 s\n"
        + "\u001b[?25h"
    Assert.Equal(golden, String.concat "" log)

[<Fact>]
let ``a warning clears the spinner line and is printed above the next frame`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Working"
    sink.Warn "Warning: something"
    m.Tick ()
    Assert.Equal<string list>([ hide; frame "Working" 0; clear + "Warning: something" + nl; frame "Working" 1 ], List.ofSeq log)

[<Fact>]
let ``a failure ends with the cross and the cursor back`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Working"
    sink.Fail "Analysing X failed"
    Assert.Equal(clear + failure + " Analysing X failed" + "\n" + show, log.[log.Count - 1])

[<Fact>]
let ``Ctrl-C while the spinner runs writes show cursor, and not again after it finished`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Working"
    m.Restore ()
    Assert.Equal(show, log.[log.Count - 1])
    let before = log.Count
    sink.Succeed "done" None
    m.Restore ()
    // the final line carries one show-cursor; the guard after finishing adds none
    Assert.Equal(before + 1, log.Count)

[<Fact>]
let ``off a terminal only the plain lines are written, with no escape bytes`` () =
    let term, log = fake false
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard (Some "xterm") (Some "Building cache for Example.sln ...") "label"
    sink.Phase "Opening Example.sln"
    sink.Warn "Warning: w"
    sink.Succeed "tty text" (Some "Cached 28 entities in 1.4 s")
    Assert.Equal("Building cache for Example.sln ..." + nl + "Warning: w" + nl + "Cached 28 entities in 1.4 s" + nl, String.concat "" log)
    Assert.DoesNotContain('\u001b', String.concat "" log)

[<Fact>]
let ``off a terminal with no start or end line nothing is written but warnings`` () =
    let term, log = fake false
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "label"
    sink.Phase "x"
    sink.Succeed "tty" None
    Assert.Empty log

[<Fact>]
let ``TERM=dumb on a terminal behaves as off a terminal`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard (Some "dumb") (Some "Building cache for X ...") "label"
    sink.Succeed "tty" (Some "Cached 1 entities in 0 s")
    Assert.Equal("Building cache for X ..." + nl + "Cached 1 entities in 0 s" + nl, String.concat "" log)
    Assert.DoesNotContain('\u001b', String.concat "" log)

[<Fact>]
let ``track finishes with the success text for an Ok result`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Working"
    let result = (Busy.track sink (fun (n: int) -> $"got {n}", None) "failed" (fun () -> Task.FromResult(Ok 3))).Result
    Assert.Equal(Ok 3, result)
    Assert.Equal(clear + success + " got 3" + "\n" + show, log.[log.Count - 1])

[<Fact>]
let ``track finishes with the failure text for an Error result`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Working"
    let result = (Busy.track sink (fun (_: int) -> "ok", None) "it failed" (fun () -> Task.FromResult(Error "boom"))).Result
    Assert.Equal(Error "boom", result)
    Assert.Equal(clear + failure + " it failed" + "\n" + show, log.[log.Count - 1])

[<Fact>]
let ``track restores the cursor when the work throws and raises the exception again`` () =
    let term, log = fake true
    let m = Manual()
    let sink = Busy.create term m.Ticker m.Guard None None "Working"
    let work () : Task<Result<int, string>> = task { return failwith "kaboom" }
    let ex = Assert.Throws<AggregateException>(fun () -> (Busy.track sink (fun _ -> "ok", None) "failed" work).Wait())
    Assert.Equal("kaboom", ex.InnerException.Message)
    Assert.Equal(clear + failure + " failed: kaboom" + "\n" + show, log.[log.Count - 1])
    Assert.True m.TickerDisposed

[<Fact>]
let ``saying passes today's two plain lines to say`` () =
    let said = ResizeArray<string>()
    let sink = Busy.saying said.Add [ "A.sln"; "B.sln" ]
    sink.Phase "ignored"
    sink.Succeed "tty" (Some(Status.cachedLine 28 "1.4"))
    Assert.Equal<string list>([ "Building cache for A.sln, B.sln ..."; "Cached 28 entities in 1.4 s" ], List.ofSeq said)
