module StatusTests

open Xunit
open Flap.Console
open Haya.Core

[<Fact>]
let ``labels and lines`` () =
    Assert.Equal("Opening X.sln", Status.openingLabel "X.sln")
    Assert.Equal("Analysing X.sln", Status.analysingLabel "X.sln")
    Assert.Equal("Building cache for A.sln, B.csproj ...", Status.buildingLine [ "A.sln"; "B.csproj" ])
    Assert.Equal("Building cache for A.sln ...", Status.buildingLine [ "A.sln" ])
    Assert.Equal("Cached 12 entities in 1.1 s", Status.cachedLine 12 "1.1")

[<Theory>]
[<InlineData(0.0, "0")>]
[<InlineData(1040.0, "1")>]
[<InlineData(1050.0, "1.1")>]
[<InlineData(2000.0, "2")>]
[<InlineData(12340.0, "12.3")>]
[<InlineData(60.0, "0.1")>]
let ``seconds formatting`` (ms: float, expected: string) =
    Assert.Equal(expected, Status.seconds ms)

[<Fact>]
let ``seconds matches the invariant 0.# format`` () =
    for ms in [ 0.0; 49.0; 150.0; 1040.0; 1260.0; 2000.0; 9990.0; 61234.0 ] do
        let expected = (ms / 1000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
        Assert.Equal(expected, Status.seconds ms)

[<Fact>]
let ``animates only on a non-dumb tty`` () =
    Assert.True(Status.animates true (Some "xterm"))
    Assert.True(Status.animates true None)
    Assert.False(Status.animates true (Some "dumb"))
    Assert.False(Status.animates false (Some "xterm"))

[<Fact>]
let ``exact byte strings`` () =
    Assert.Equal("\u001b[?25l", Status.hideCursor)
    Assert.Equal("\u001b[?25h", Status.showCursor)
    Assert.Equal("\r\u001b[2K", Status.clearLine)
    Assert.Equal("\r\u001b[2KOK done\n\u001b[?25h", Status.finalLine "OK" "done")

[<Fact>]
let ``frames equal Flap's spinners`` () =
    Assert.Equal<string list>(Spinner.dots.Frames, Status.frames true)
    Assert.Equal<string list>(Spinner.line.Frames, Status.frames false)
    Assert.Equal<string list>((Spinner.forGlyphs GlyphSet.Ascii Spinner.dots).Frames, Status.frames false)

[<Fact>]
let ``frameLine truncates to the width`` () =
    Assert.Equal("\r\u001b[2K| hello", Status.frameLine 20 "|" "hello")
    Assert.Equal("\r\u001b[2K| abcd…", Status.frameLine 8 "|" "abcdefghij")
    Assert.Equal("\r\u001b[2K| ", Status.frameLine 3 "|" "hello")

[<Fact>]
let ``animates equals Capability.supportsAnimation`` () =
    for tty in [ true; false ] do
        for term in [ None; Some "xterm"; Some "dumb"; Some "" ] do
            Assert.Equal(Capability.supportsAnimation tty term, Status.animates tty term)

[<Fact>]
let ``frameLine equals Driver.frameLine for ASCII and BMP messages`` () =
    for width in [ 1; 2; 3; 4; 8; 20; 80 ] do
        for frame in [ "|"; "⠋" ] do
            for message in [ ""; "a"; "hello"; "Building cache for Example.sln ..."; "caf\u00e9 ünï ★ ok" ] do
                Assert.Equal(Driver.frameLine width frame message, Status.frameLine width frame message)
