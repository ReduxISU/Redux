# Getting started: see your first picture

This page gets you from a fresh clone to a problem drawing its picture and playing its solver step
by step, on your own computer. It covers setup and the edit → check loop only. *What* to write is in
[ADDING-A-VISUALIZATION.md](ADDING-A-VISUALIZATION.md); this page points you to the right section of it.

You need two repositories running side by side: **Redux** (this one, the backend, which describes the
pictures) and **Redux_Frontend** (which draws them). Redux_GUI does not draw the new pictures.

## 1. Install (once)

| Tool | Version | Check with |
|---|---|---|
| .NET SDK | 10 | `dotnet --version` |
| Node.js | 24 or newer | `node --version` |
| Git | any recent | `git --version` |

An editor with C# support (VS Code with the C# Dev Kit, Visual Studio, or Rider) helps but is not required.

## 2. Get both repositories

```sh
git clone https://github.com/ReduxISU/Redux.git
git clone https://github.com/ReduxISU/Redux_Frontend.git
```

The new pictures are on Redux's `review/newVizSystem` branch, not yet on its main branch, `CSharpAPI`. Start your own
branch from it:

```sh
cd Redux
git switch -c my-picture origin/review/newVizSystem
cd ..
```

Working from a fork? Clone your fork instead, add this repository as `upstream` (the
[setup guide](../guides/setup.md) shows how), run `git fetch upstream`, and start from `upstream/review/newVizSystem`.

Redux_Frontend already draws the new pictures on its `main` branch, which is what you get when you clone it.

**Open your pull request against `review/newVizSystem`.** GitHub suggests `CSharpAPI`, so change the base branch when you
create the PR. The other guides say to branch from `CSharpAPI`; that is right for everything except the new pictures and
the steps that play on them.

## 3. Start the backend (terminal 1)

```sh
cd Redux
dotnet run --project API.csproj --launch-profile API
```

Wait for `Now listening on: http://0.0.0.0:27000`. Leave it running. Check it in a browser:
<http://localhost:27000/Navigation/Batch/allProblems> should return a list of problem names.

## 4. Start the frontend (terminal 2)

```sh
cd Redux_Frontend
cp .env.example .env.local
```

Open `.env.local`, put a `#` in front of the `REDUX_BASE_URL=https://redux.isu.edu/...` line, and
remove the `#` from the `REDUX_BASE_URL=http://localhost:27000/` line. Then:

```sh
npm ci
npm run dev
```

Open <http://localhost:3000>. Pick any problem that already has a picture (Clique, for example), press
**Solve**, and play the steps. If that works, your setup is done.

## 5. The loop: edit, restart, look, test

1. **Edit** the problem's visualization or solver (what to write: guide §4 for a picture, §5 for steps).
2. **Restart the backend**: in terminal 1 press `Ctrl+C`, then run the `dotnet run` line again.
   The frontend does not need restarting; just reload the page.
3. **Look**: open your problem. The **Picture** dropdown lists every picture the problem has, each with
   its picture type as a chip. Choose yours, press **Solve**, and step through the run.
   - The picture appears but **Solve** shows only the final answer? Your solver isn't recording yet, or
     its answer shape doesn't match the picture's (guide §5.1).
   - The picture is missing from the dropdown? Check that your class implements the picture's interface
     and that the backend restarted without errors (terminal 1).
4. **Test** (from the Redux folder, with the backend stopped or in another terminal):

   ```sh
   REDUX_DOCTOR=CliqueDefaultVisualization dotnet test redux-tests --filter "FullyQualifiedName~PictureDoctor"   # your picture
   dotnet test redux-tests --filter "FullyQualifiedName~PackingFrames"   # your picture type's tests
   dotnet test redux-tests --filter "FullyQualifiedName~SolverReplay"    # every recording solver
   ```

   Put your own visualization class after `REDUX_DOCTOR=` (in PowerShell, set `$env:REDUX_DOCTOR = "..."` on its own line
   first). The picture doctor says in plain words what is wrong with that picture and where to look.

   Your picture type's tests pass even if your picture is broken, until you add your problem to them (guide §4.4).

   Keep `redux-tests` in every command: the folder has more than one project, so `dotnet test` alone stops with `MSB1011`.
   Replace `PackingFrames` with your picture type (`GraphFrames`, `BoardFrames`, …; the files are in
   `redux-tests/Endpoints/`). Guide §4.4 says how to add your problem to them.

## 6. When something goes wrong

| What you see | Likely cause |
|---|---|
| Frontend shows real problems but not your change | `.env.local` still points at `redux.isu.edu`, not `localhost:27000` |
| `dotnet run` says the port is in use | The backend is already running in another terminal |
| `MSB1011: Specify which project or solution file to use` | Add `redux-tests` after `dotnet test` |
| Your new picture is not the problem's default, or the tests say it still defaults to an `Unimplemented` one | Mark the class `[DefaultFor(typeof(YOURPROBLEM))]` (guide §4.2) |
| `GuiSnapshot` tests fail with "is a visualization CSharpAPI did not list" | A new class needs `IOptInVisualization` (guide §4.2) |
| `EveryTypedGraphSolver_IsClassified` fails | Add your solver to `IncrementalSolvers_Tests.Classification` (guide §5.6) |
| Every test passes, but a label in the picture makes no sense for your problem | The picture type may not fit it yet (guide §4.1) |
| Build error naming `StepShape` | Your picture's interface needs its answer shape (guide §4.2) |
| The run stops with "(n not shown)" | Normal: long runs are capped at 150 steps (guide §5.4) |
| The picture shows a wrong answer, but tests pass | Tell us: that is a bug worth reporting |

## 7. Where to go next

- [ADDING-A-VISUALIZATION.md](ADDING-A-VISUALIZATION.md): the full guide, with a worked DFA example (§7)
  and a pull-request checklist (§9).
- [PICTURE-TYPES.md](PICTURE-TYPES.md): every picture type, what it draws, and which problems use it.
