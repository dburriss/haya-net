# How to find out who is affected when something goes down

Use the query commands to answer "what breaks if this goes down?" and "what does this call?" from the terminal, without opening a diagram.
You need a C# solution annotated with Haya attributes ([getting started](../tutorials/getting-started-csharp.md)).

1. Go to the folder with your `.sln` and ask. The first question builds the cache (a few seconds, noted on stderr):

   ```sh
   haya app ls
   ```

2. Find the app by part of its name, or search across everything:

   ```sh
   haya find payment
   ```

   Apps, systems, owners and repos come first, then the top types.

3. Ask what breaks:

   ```sh
   haya app impact PaymentsApi
   ```

   ```
   If PaymentsApi goes down: 1 app, 1 team affected

     WebShop   (unknown)   directly   needs PaymentsApi "Request payment"
   ```

   Add `--through-events` to follow events: an app that consumes from a queue, topic or broker that a down app publishes to is affected too, and so is whatever depends on it. This needs `Interaction = Interaction.Publishes` and `Interaction.Consumes` on the collaborators (see [`Interaction`](../reference/attributes.md#interaction)); the command says when it met queue links without one. For a whole system, `haya system impact Billing`.

4. Ask what an app calls and what calls it:

   ```sh
   haya app uses PaymentsApi
   haya app used-by PaymentsApi
   ```

5. Ask which apps are the most complex:

   ```sh
   haya app ls --sort density
   ```

   Each row gains `cog/100 1.4   worst 3   annotated 94%` after its counts: cognitive complexity per 100 lines of code, the worst single method, and how much of the code is annotated. The most complex apps come first and apps that were not measured come last; `--sort size`, `--sort worst` and `--sort types` rank by other measures, `--asc` turns the order round, and `--limit 5` keeps the top. `system ls --sort density` does the same for systems and ends with the code in shared projects that no app reaches. See [the query reference](../reference/cli-query.md#flags).

6. If a name is ambiguous or wrong, the error says what to type: `Billing/Gateway`, or the closest names. It exits with code 2.

7. After you change the code, rebuild: `haya app impact PaymentsApi --refresh`. A stale cache only prints a note. `haya cache clear` deletes it.

For scripts, use `--json`. Piped output is compact by default, for tools that read it. Details: [query commands reference](../reference/cli-query.md).
