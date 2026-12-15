namespace Haya.Core

open System.Text

type DataFormat = | Json | Yaml 

/// How much of the graph a command shows: systems, the apps inside them, the classes inside the apps, or also the
/// constructors and public members of those classes. Each level includes the ones before it (ADR016, ADR017).
type Detail = | Systems | Apps | Components | Members

module Detail =
    let private rank (d: Detail) =
        match d with
        | Systems -> 0
        | Apps -> 1
        | Components -> 2
        | Members -> 3

    /// True when `detail` includes `level`.
    let atLeast (level: Detail) (detail: Detail) = rank detail >= rank level

    /// The name used on the command line and in the describe document.
    let name (d: Detail) =
        match d with
        | Systems -> "systems"
        | Apps -> "apps"
        | Components -> "components"
        | Members -> "members"

/// Settings of the html explorer from the configuration (ADR020). Every field is optional: the page keeps its own default
/// for what is not set. `Systems` and `Links` are the four thresholds of the complexity colours.
type ViewerSettings = { Detail: Detail option; Systems: int list option; Links: int list option }

module ViewerSettings =
    let none : ViewerSettings = { Detail = None; Systems = None; Links = None }

/// Where repositories live and the repository of an app that names none (ADR037, `repository.baseUrl` and `repository.default`).
/// An empty `BaseUrl` means slugs are left as written.
type RepositorySettings = { BaseUrl: string; Default: string }

module RepositorySettings =
    let defaultBaseUrl = "https://github.com"

    /// Nothing is resolved: a repository stays as written.
    let none : RepositorySettings = { BaseUrl = ""; Default = "" }

    /// The built-in settings: slugs are on github.com and there is no default repository.
    let builtIn : RepositorySettings = { BaseUrl = defaultBaseUrl; Default = "" }

    let isUrl (repository: string) = repository.StartsWith "https://" || repository.StartsWith "http://"

    /// An `owner/name` slug: two non-empty parts, no spaces, no scheme.
    let isSlug (repository: string) =
        not (isUrl repository)
        && repository.Split('/').Length = 2
        && not (repository.Contains " ")
        && not (repository.Contains ":")
        && not (repository.StartsWith "/")
        && not (repository.EndsWith "/")

    /// A slug as `<baseUrl>/owner/name`; a URL or anything else is kept as written. The second part is a warning when the owner of
    /// the slug is also the last segment of the base, which means the base probably holds the owner (it must not).
    let expand (settings: RepositorySettings) (repository: string) : string * string list =
        let repo = repository.Trim()
        if settings.BaseUrl.Trim() = "" || not (isSlug repo) then repository, []
        else
            let baseUrl = settings.BaseUrl.Trim().TrimEnd('/')
            let url = baseUrl + "/" + repo
            let owner = repo.Split('/').[0]
            let last = baseUrl.Substring(baseUrl.LastIndexOf '/' + 1)
            let warnings =
                if owner.ToLowerInvariant() = last.ToLowerInvariant() then
                    [ $"The repository '{repo}' resolved against '{baseUrl}' gives '{url}'; repository.baseUrl should not include the owner" ]
                else []
            url, warnings

    /// The repository of an app: its own, else that of its system (`system`, "" when there is none, ADR041), else the default,
    /// with a slug expanded.
    let forApp (settings: RepositorySettings) (system: string) (repository: string) : string * string list =
        let chosen =
            if repository.Trim() <> "" then repository
            elif system.Trim() <> "" then system
            else settings.Default
        expand settings chosen

    /// The identity of a repository for grouping and lookup: a slug expanded against the settings, trimmed, without a
    /// trailing `/` and without a `.git` suffix. Empty stays empty. Two spellings of one repository normalise to the same
    /// text (compare ignoring case).
    let normalise (settings: RepositorySettings) (repository: string) : string =
        let url = (expand settings (repository.Trim()) |> fst).Trim().TrimEnd('/')
        if url.EndsWith ".git" then url.Substring(0, url.Length - 4).TrimEnd('/') else url

    /// A short name for a normalised repository: the path of a URL (`org/repo`, or the host when there is no path),
    /// otherwise the text as written.
    let shortName (repository: string) : string =
        if not (isUrl repository) then repository
        else
            let rest = repository.Substring(repository.IndexOf("://") + 3)
            let i = rest.IndexOf '/'
            if i < 0 then rest
            elif i + 1 < rest.Length then rest.Substring(i + 1)
            else rest.Substring(0, i)

type DescribeCommand = {
    InputPaths: string list
    OutputPath: string
    Format: DataFormat
    /// `Members` adds each annotated class's constructors and public members; lower levels add nothing.
    Detail: Detail
    CurrentDirectory: string
}

type CrcCommand = {
    InputPaths: string list
    OutputPath: string
    IncludeL1Diagram: bool
    IncludeL2Diagram: bool
    CurrentDirectory: string
}

type BackstageCommand = {
    InputPaths: string list
    OutputPath: string
    Format: DataFormat
    CurrentDirectory: string
}

type DatadogCommand = {
    InputPaths: string list
    OutputPath: string
    Format: DataFormat
    CurrentDirectory: string
}

/// How the LikeC4 export is laid out (ADR040): one `.c4` file, or `specification.c4`, `model.c4` and `views.c4` in a directory.
type LikeC4Layout = | SingleFile | SplitFiles

type LikeC4Command = {
    InputPaths: string list
    /// A file for `SingleFile`, a directory for `SplitFiles`.
    OutputPath: string
    Layout: LikeC4Layout
    /// Keep only this system, its apps and what they are directly connected to.
    System: string option
    CurrentDirectory: string
}

type DiagramFormat = | Mermaid | Html
type DiagramCommand = {
    InputPaths: string list
    OutputPath: string
    Detail: Detail
    DiagramFormat: DiagramFormat
    /// Only read for `DiagramFormat.Html`.
    Viewer: ViewerSettings
    CurrentDirectory: string
}

type SB = StringBuilder
module SB =
    let empty = StringBuilder()
    let create (s: string) = StringBuilder(s)
    let append (s: string) (sb: StringBuilder) = sb.Append(s)
    let line (s: string) (sb: StringBuilder) = sb.AppendLine(s)
    let lines (ss: string list) (sb: StringBuilder) = ss |> List.fold (fun sb ss -> line ss sb) sb
    let emptyLine (sb: StringBuilder) = sb.AppendLine()
    let toString (sb: StringBuilder) = sb.ToString()
