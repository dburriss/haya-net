namespace Haya.Core

open Haya.Core.Analysis

module Crc =

    /// A component as a markdown link to its source file. A type from a compiled reference has no file
    /// (its source reads `Assembly::Type`), so it is plain text.
    let internal componentCell (name: string) (source: string) =
        if name = "" then ""   // a user declared on the class that carries `[App]` attaches to the app, not to a class (ADR027)
        elif source.Contains "::" then $"{name} ({source})" else $"[{name}]({source})"

    let internal responsibilityRow (r: ResponsibilityDescriptor) =
        [r.Description; componentCell r.ComponentName r.ComponentSource]

    let internal collaboratorRow (c: CollaboratorDescriptor) =
        // the declaration of a user on one class may leave the description to another (ADR027), so the table shows the merged one
        // an agent or a mobile app says what it is before its description (a person is the default, and says nothing)
        let kind = if not c.User then "" else (match c.Kind with AppKind.Agent -> "[AI agent]" | AppKind.MobileApp -> "[Mobile app]" | _ -> "")
        let description = if kind = "" then c.Description elif c.Description = "" then kind else kind + " " + c.Description
        [c.Name; componentCell c.ComponentName c.ComponentSource; description]

    let internal buildResponsibilitiesForMd (level: int) (app: App) doc =
        doc
        |> Markdown.addHeading level "Responsibilities"
        |> Markdown.addTable ["Responsibility"; "Component"] (app.Responsibilities |> List.map responsibilityRow)

    /// A user's row carries the description, kind and relationship of the user as merged from all its declarations.
    let private userMerged (app: App) (c: CollaboratorDescriptor) =
        if not c.User || c.Name = "" then c
        else
            let declared = Users.declarations app.Collaborators |> List.tryFind (fun (_, ds) -> ds |> List.exists (fun d -> d.Name.ToLowerInvariant() = c.Name.ToLowerInvariant()))
            match declared with
            | Some (_, ds) -> let m = Users.merge ds in { c with Description = m.Description; Kind = m.Kind }
            | None -> c

    /// One row per collaborator name (case-insensitive, in the order first seen): a name declared several times lists each
    /// distinct component and each distinct description in its one row, so a name is never repeated in the table.
    let internal collaboratorRows (app: App) =
        let joinWith (sep: string) (xs: string list) = xs |> List.filter (fun x -> x <> "") |> List.distinct |> String.concat sep
        app.Collaborators
        |> List.map (userMerged app)
        |> List.groupBy (fun c -> c.Name.ToLowerInvariant())
        |> List.map (fun (_, cs) ->
            let rows = cs |> List.map collaboratorRow
            [ (List.head cs).Name
              rows |> List.map (fun r -> r.[1]) |> joinWith ", "
              rows |> List.map (fun r -> r.[2]) |> joinWith "<br>" ])

    let internal buildCollaboratorsForMd (level: int) (app: App) doc =
        doc
        |> Markdown.addHeading level "Collaborators"
        |> Markdown.addTable ["Collaborator"; "Component"; "Description" ] (collaboratorRows app)

    /// The "Noteworthy components" table (ADR028). Nothing when the app has no `[Important]` class, so documents without
    /// one are unchanged.
    let internal buildImportantsForMd (level: int) (app: App) doc =
        if app.Importants.IsEmpty then doc
        else
            doc
            |> Markdown.addBlankLine
            |> Markdown.addHeading level "Noteworthy components"
            |> Markdown.addTable ["Component"; "Description"] (app.Importants |> List.map (fun i -> [componentCell i.ComponentName i.ComponentSource; i.Description]))

    let internal mermaidC4Level1 (apps: App list) doc =
        let diagram = Diagram.sprintMermaidC4L1 apps
        doc |> Markdown.addCode (Some "mermaid") diagram

    let internal mermaidC4Level2 (apps: App list) doc =
        let diagram = Diagram.sprintMermaidC4L2 apps
        doc |> Markdown.addBlankLine |> Markdown.addCode (Some "mermaid") diagram

    /// One app keeps the original layout; with several apps each gets its own section.
    let private appSections (apps: App list) doc =
        match apps with
        | [ app ] ->
            doc
            |> buildResponsibilitiesForMd 2 app
            |> Markdown.addBlankLine
            |> buildCollaboratorsForMd 2 app
            |> buildImportantsForMd 2 app
            |> Markdown.addBlankLine
        | _ ->
            apps
            |> List.fold (fun d app ->
                let title = (App.info app).Name
                d
                |> Markdown.addH2 (if title = "" then "(unnamed app)" else title)
                |> buildResponsibilitiesForMd 3 app
                |> Markdown.addBlankLine
                |> buildCollaboratorsForMd 3 app
                |> buildImportantsForMd 3 app
                |> Markdown.addBlankLine) doc

    let sprintMarkdown cmd (apps: App list) =
        let doc =
            Markdown.empty
            |> Markdown.addH1 "CRC"
            |> Markdown.addParagraph "This document describes the components, responsibilities, and collaborators for a codebase."
            |> appSections apps
            |> fun d -> if cmd.IncludeL1Diagram then mermaidC4Level1 apps d else d
            |> fun d -> if cmd.IncludeL2Diagram then mermaidC4Level2 apps d else d
        Markdown.render doc
