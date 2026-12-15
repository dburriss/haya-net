namespace Haya.Core

open System.Text.RegularExpressions

/// Identifiers for apps and systems, shared so that the renderers agree on what an app is called.
module Naming =
    let toKebabCase (input: string) =
        let pattern = @"([a-z])([A-Z])"
        let replacement = "$1-$2"
        Regex.Replace(input, pattern, replacement).ToLower().Replace(" ", "-")

    /// `system-app` in kebab case; just the app when there is no system.
    let createName (systemName: string) (appName: string) =
        let systemId = toKebabCase systemName
        let appId = toKebabCase appName
        if systemId = "" then appId else $"{systemId}-{appId}"

    /// An identifier that is safe to use as a Mermaid alias: lower case letters, digits and underscores.
    let mermaidId (name: string) =
        Regex.Replace(toKebabCase name, "[^a-z0-9]+", "_")

    /// Text that is safe inside a quoted Mermaid string: a double quote becomes its entity, line breaks become spaces.
    let mermaidText (text: string) =
        text.Replace("\"", "#quot;").Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ")

    let private oneLine (text: string) = text.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ")

    /// Text that is safe inside a single-quoted LikeC4 string: backslash and quote are escaped, line breaks become spaces.
    let likec4Text (text: string) =
        (oneLine text).Replace("\\", "\\\\").Replace("'", "\\'")

    /// One line of text for a triple-quoted LikeC4 string: line breaks become spaces and the closing quotes cannot appear.
    let likec4Block (text: string) = (oneLine text).Replace("'''", "'")

    /// A LikeC4 tag name: lower case letters, digits, `-` and `_`. Empty when nothing usable is left.
    let likec4Tag (tag: string) =
        Regex.Replace(Regex.Replace(tag.ToLower(), "[^a-z0-9_-]+", "-"), "^-+|-+$", "")

    /// The identifier of a user: just its name, as a Mermaid alias, prefixed so it cannot clash with a system or app.
    let userId (name: string) = mermaidId ("user " + name)
