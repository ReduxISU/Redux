# Picture types

What each Redux picture type looks like, which problems use it, what the backend sends, and how it animates. The screenshots come from the design mockup ([`mockups/design.html`](mockups/design.html)); open it in a browser to click through every example, solver and step. To see the real backend frames drawn the same way, run the frames viewer ([`viewer/README.md`](viewer/README.md)).

- To add a visualization or record solver steps, read [ADDING-A-VISUALIZATION.md](ADDING-A-VISUALIZATION.md).
- To draw a problem with none of the types below, read [ADDING-A-VISUALIZATION.md §8](ADDING-A-VISUALIZATION.md#8-a-custom-visualization-outside-the-picture-types): such a visualization is tagged "Unclassified" and still drawn wherever a frontend can draw it.
- To implement a picture type in a frontend, or to see what is merged and what is planned, read [README.md](README.md).

All the types below are **Approved** as designs, except [Formula](#formula) and [Nested Set](#nested-set), which are **Proposed**: mockups built, waiting for review. They are additional visualizations, selectable next to the Grouped Graph, Factor Graph and Bipartite Graph, not replacements. Each type's open review questions are listed at the bottom of its tab in the mockup (and, for the two proposed types, in their sections here).

## How to read this page

Every picture type has three views, picked with the **Instance / Solved / Steps** switch:

| View | Shows | Comes from |
| --- | --- | --- |
| Instance | The problem as given, nothing highlighted | The payload alone (the base picture before Run; `frames[0]` is already the solver's first step) |
| Solved | The answer, plus checks that show why it's right | The last frame (a Done) |
| Steps | The solver's run, one decision per frame, with a caption | The frames, from the selected solver's steps |

The **side panel** holds the stepper (◀, Play, ▶, a slider and the caption), the answer, the checks, and the key. The key only lists the states that type uses, described in that type's own words.

**On phones and tablets** (up to 1,199 px wide) the side panel moves under the diagram, stepper first, and the key folds closed. On phones (up to 700 px) the diagram keeps a minimum width of 560 px and scrolls sideways on its own, with a "Swipe the diagram sideways" hint; the Reduction view needs about 960 px. "Hover" becomes "Tap" on touch screens.

Every picture and screenshot meets the contrast rules in [README.md](README.md) §4.2 in both light and dark mode: text at 4.5:1 or better, lines and marks at 3:1 or better, including dimmed and faded ones. Fading is done by color, never by opacity.

### What the backend sends

`POST /ProblemProvider/visualize?visualization=<name>&format=frames[&solver=<name>]` returns:

```
{ "type": "<picture type>", "payload": { "kind": …, … }, "frames": [ frame, … ] }
frame = { "event": "Try" | "Accept" | "Reject" | "Backtrack" | "Done", "caption", "focus": [ids],
          "step": int | null,   // the solver step it was drawn from (#895)
          "ok"?: bool,          // Done only
          …state maps and annotations for that type }
```

- **State maps** look like `"nodes": { "<id>": { "state": "Solution" } }`. Elements not listed are `Background`.
- **Frames:** one per kept solver step, then a solved Done frame if the steps didn't end in one. A run stopped by the time limit ends on a blank Done frame with `ok: false` and a caption that starts "Stopped after". The payload alone is the base picture shown before Run; there is no base frame, so `frames[0]` is the solver's first step.
- **`step`** (#895) is on every frame, always written: the 0-based index of the solver step the frame was drawn from, counted in the run's full step list. It is null for a frame drawn from no step: the solved frame added from the answer, and the blank stopped frame added when the run's own stopped Done step can't be drawn. Pictures of one run line up by `step`, not by position. A picture that can't draw the solver's steps (another answer shape, or untyped steps) gets only the solved frame, with `step: null`.
- **One run, every picture.** `POST /ProblemProvider/visualizeRun?solver=<name>[&visualizations=A,B]` runs the solver once and returns `{ solver, solverName, answer, ok, timedOut, pictures: [{ visualization, type, payload, frames }], unavailable: [{ visualization, reason, detail }] }` for every visualization of the problem, the default first. `reason` is `no_frames` (no frames picture), `shape_mismatch` (it can't draw these steps, nor the answer alone: the Search Tree) or `solver_mismatch`. See [README.md](README.md) §3.1.
- **Ids are text** and the payload names both ends of every edge, so a renderer never splits an id. Names with separator characters are escaped with a backslash.

**States** are the shared names from [ADDING-A-VISUALIZATION.md](ADDING-A-VISUALIZATION.md#the-shared-states): `Background`, `ElementHighlight` (amber ring), `Solution` (green, the confirmed answer only), `Committed` (lighter green with a dashed outline: kept so far, not confirmed), `Rejected` (red), `Untraveled` (faded), `Covered` (light green), `Blocked` (dashed grey outline), `False` (assigned false). Annotations such as order badges, ×2 badges, missing-edge lines and group colors are not states.

**When things turn green.** A brute force judges whole candidates: its Try and Reject candidates are `ElementHighlight`, and an accepted best so far is `Committed`. An incremental solver (`IIncrementalSolver`: greedy, backtracking, branch and bound, dynamic programming) draws its committed pieces `Committed` and highlights only the piece under test. Every picture keeps `Solution` for the confirmed answer: the correct Done, or an Accept that ends the run (#886). A Done with `ok: false` draws its picks `Rejected`, so green never shows on a run that found nothing; a run stopped by the time limit stays blank. Below, "green" means `Solution` and "kept" means `Committed`.

### Index

| Picture type (`type`) | Problems | Backend interface |
| --- | --- | --- |
| [Graph](#graph) (`Graph`) | Clique, Weighted Max Clique, Vertex Cover, Minimum Vertex Cover, Independent Set, Dominating Set, Minimum Spanning Tree, Steiner Tree, Cut, Weighted Cut, Max Cut, Minimum Cut, Graph Coloring, Clique Cover, Hamiltonian Cycle, Directed Hamiltonian Cycle, Traveling Salesperson, Minimum Traveling Salesperson | `IGraphSubsetVisualization`, `IGraphEdgesVisualization`, `IGraphCutVisualization`, `IGraphGroupsVisualization`, `IGraphTourVisualization` |
| [Grouped Graph](#grouped-graph-clause-graph) (`GroupedGraph`) | SAT, 3SAT | `IGroupedGraphVisualization` |
| [Bipartite Graph](#bipartite-graph) (`BipartiteGraph`) | Set Cover, Exact Cover, Hitting Set; SAT and 3SAT as the Factor Graph | `IBipartiteVisualization`, `IFactorGraphVisualization` |
| [Formula](#formula) (`Formula`) | SAT, 3SAT (a second view, next to the Grouped Graph and Factor Graph); the [generalization](#formula-generalized) adds Prime Factorization, 0-1 Integer Linear Programming and Subset Sum (opt-in second views) | `IFormulaVisualization`, `IFormulaExprVisualization` |
| [Nested Set](#nested-set) (`NestedSet`) | Set Cover, Exact Cover, Hitting Set (a second view, next to the Bipartite Graph) | *Proposed:* `INestedSetVisualization` |
| [Automaton](#automaton) (`Automaton`) | DFA, NFA | `IAutomatonVisualization` |
| [Layered Graph](#layered-graph) (`LayeredGraph`) | Topological Sort, Feedback Arc Set, Feedback Node Set, Strongly Connected Components, Single-Source and Single-Pair Shortest Path, Kernel | `ILayeredVisualization` |
| [Flow Network](#flow-network) (`FlowNetwork`) | Minimum S-T Cut | `IFlowVisualization` |
| [Packing](#packing) (`Packing`) | Partition, Subset Sum, Knapsack, Bin Packing, Change-Making, Maximum-Value 0-1 Knapsack | `IPackingVisualization`, `IChangeVisualization`, `IMaxKnapsackVisualization` |
| [Schedule](#schedule) (`Schedule`) | Job Sequencing, both Pump Scheduling problems | `IJobScheduleVisualization`, `IPumpScheduleVisualization` |
| [Quantum Circuit](#quantum-circuit) (`QuantumCircuit`) | Deutsch, Deutsch-Jozsa, Bernstein-Vazirani, Simon's Problem, Unstructured Search, Prime Factorization | `IQuantumCircuitVisualization` |
| [Board](#board) (`Board`) | Sudoku, N-Queens | `IBoardVisualization` |
| [Table and Trace Table](#table-and-trace-table) (`Table`) | Edit Distance, 0-1 Integer Programming; trace tables for DFA, NFA, SSSP, SPSP | `ITableVisualization` |
| [Tripartite Matching, Geometry, Code Tree](#tripartite-matching-geometry-and-code-tree) (`TripartiteMatching`, `Geometry`, `CodeTree`) | 3-Dimensional Matching, Convex Hull, Lossless Data Compression | `ITripartiteVisualization`, `IGeometryVisualization`, `ICodeTreeVisualization` |
| [Search Tree](#search-tree-and-game-tree) (`SearchTree`) | Second view for 3SAT, Graph Coloring, Traveling Salesperson, N-Queens, 3-Dimensional Matching | `ISearchTreeVisualization` |
| [Reduction](#reduction) (`Reduction`) | 20 reductions (listed in that section) | `ReductionView`, endpoint `reductionView` |
| [Game Tree](#search-tree-and-game-tree) | QBF, Generalized Geography | *Planned* (#662) |
| [Boolean Circuit](#boolean-circuit-and-grammar) (`BooleanCircuit`) | CircuitSAT | `ICircuitVisualization` |
| [Grammar](#boolean-circuit-and-grammar), and Circuit Value on the Boolean Circuit | CFG Membership, Circuit Value | *Planned* (#662) |
| [Tape and Stack Machines](#tape-and-stack-machines) | Turing machine, LBA, PDA | *Planned* (#662) |
| [Dominoes and Two-Graph Mapping](#dominoes-and-two-graph-mapping) | Post Correspondence, Graph Isomorphism, Subgraph Isomorphism | *Planned* (#662) |

The planned types are designed so their problems can be added to Redux later (backend PR 7, #662). They have mockups but no backend code.

---

## Graph

One renderer for every plain graph problem. A visualization hands over its graph and says what kind of answer it has. The builder works out every state from the steps, so no problem writes its own highlight loop.

<table><tr>
<td><img src="images/graph--clique-solved.png" alt="Clique, solved" width="420"></td>
<td><img src="images/graph--clique-steps.png" alt="Clique, mid-run" width="420"></td>
</tr><tr><td>Clique, Solved</td><td>Clique, Steps (brute force: the candidate is highlighted, not green)</td></tr></table>

**Shapes**

| Shape | Interface, spec, step shape | Problems (`rule`) | Layout | How the answer reads |
| --- | --- | --- | --- | --- |
| `subset` | `IGraphSubsetVisualization`, `GraphSubsetSpec(Nodes, Edges, K, SubsetRule) { NodeWeights }`, `NodeSet` | Clique (`clique`), Weighted Max Clique (`clique`, with node weights and no K), Vertex Cover (`vertexCover`), Minimum Vertex Cover (`minVertexCover`), Independent Set (`independentSet`), Dominating Set (`dominatingSet`) | force | Chosen nodes green. Vertex Cover: edges with a chosen end `Covered`, others `Rejected` once judged. Clique: a missing edge between chosen nodes is a `Rejected` phantom. Independent Set: an edge inside the set is `Rejected`, unchosen neighbors `Blocked`. Dominating Set: dominated nodes `Covered`. |
| `edges` | `IGraphEdgesVisualization`, `GraphEdgeSpec(Nodes, Edges, EdgeRule) { Terminals, K }`, `EdgeSet` | Minimum Spanning Tree (`spanningTree`), Steiner Tree (`steinerTree`) | force | Chosen edges kept, green on the confirmed answer; their ends `Covered`. Steiner terminals carry `terminal: true` (a double outline). |
| `cut` | `IGraphCutVisualization`, `GraphEdgeSpec` with a cut rule, `Groups` (0 = S side, 1 = T side) | Cut (`cut`), Weighted Cut (`weightedCut`), Max Cut (`maxCut`), Minimum Cut (`minCut`) | force | The two sides come as `groups` (colors). Edges that cross are kept, green on the confirmed answer. |
| `groups` | `IGraphGroupsVisualization`, `GraphGroupSpec(Nodes, Edges, K, GroupRule)`, `Groups` | Graph Coloring (`coloring`), Clique Cover (`cliqueCover`) | force | Nodes take their group's color, never green. Coloring: an edge inside a group is `Rejected`. Clique Cover: edges inside a group kept (green on the confirmed answer), a missing one a `Rejected` phantom. A group index past K is `Rejected`. |
| `tour` | `IGraphTourVisualization`, `GraphTourSpec(Nodes, Edges, Directed, K, TourRule)`, `Tour` | Hamiltonian Cycle and Directed Hamiltonian Cycle (`hamiltonianCycle`), Traveling Salesperson (`tsp`), Minimum Traveling Salesperson (`minTsp`) | circle | `order` gives the tour so far (order badges). Tour edges kept, green on the confirmed answer; a hop with no edge is a `Rejected` phantom. Tour nodes are `Covered` while running and `Solution` only on a correct Done. |

Cut and groups are separate shapes. Directed Hamiltonian Cycle is a directed tour (`subtype: "directed"`, edge ids `a>b`), not a Layered Graph. Traveling Salesperson is the decision version (a tour within K, sent as `k`); Minimum Traveling Salesperson is the separate NP-Hard problem with no K.

**Payload**

```
{ "kind": "graph", "subtype": "undirected" | "directed", "layout": "force" | "circle",
  "shape": "subset" | "edges" | "cut" | "groups" | "tour", "rule": …, "k"?: int,
  "nodes": [{ "id", "label", "terminal"?: true, "weight"?: "4" }],
  "edges": [{ "id", "a", "b", "weight"?: number, "label"?: "2,5" }] }
```

**Frame:** `event, caption, focus, ok?`, `nodes` and `edges` state maps, `phantoms: [{ a, b, state }]`, `groups: { nodeId: index }` (cut and groups shapes), `order: [ids]` (tour shape), `selectedWeight?: "12"` (subset shape with node weights; both weights are whole numbers written as strings so a browser never rounds one above 2^53, #1034).

**Node weights.** A vertex-weighted problem sets `NodeWeights` on its `GraphSubsetSpec` (Weighted Max Clique, #1058). Every node then carries `weight`, drawn as a tag beside the node that moves with it, and every frame carries `selectedWeight`, the total weight of the nodes its set picks (the clique shown, the best one on the Done). Both are left out when the spec has no node weights, so every other Graph payload and frame is byte for byte as before; a stopped run's blank Done has no `selectedWeight` either. Weighted Max Clique's Graph picture is its own opt-in visualization (`WeightedMaxCliqueGraphVisualization`, listed only with `includePictures=true`); its old list picture stays the default.

**Edges.** Ids are `a-b` (undirected, ends in ordinal order) or `a>b` (directed). A `-` or `>` inside a name is escaped with `\`. Parallel edges become one edge: `weight` is their sum for Weighted Cut, Max Cut and Minimum Cut, and the lightest for every other weighted problem; `label` lists every weight. Exact duplicates are dropped, and so is a reversed identical copy in an undirected graph. Undirected graph problems refuse a loop with a 400 at parse time (#836, #882), and the builder leaves out any loop it is given.

**Steps.** Each frame is the selected solver's answer so far plus its focus. The builder re-derives every state from that, so a greedy and a brute force solver animate on the same picture with no extra code. In a brute force the candidate is `ElementHighlight`; in an incremental solver the committed part is `Committed` and the focus is highlighted, or `Rejected` on a Reject.

**Layout.** Deterministic: the same instance always lands in the same place. A Force / Circle switch lets you override the default.

<details><summary>Every Graph problem, solved</summary>

<table>
<tr><td><img src="images/graph--vertex-cover-solved.png" alt="Vertex Cover" width="420"><br>Vertex Cover</td><td><img src="images/graph--minimum-vertex-cover-solved.png" alt="Minimum Vertex Cover" width="420"><br>Minimum Vertex Cover</td></tr>
<tr><td><img src="images/graph--independent-set-solved.png" alt="Independent Set" width="420"><br>Independent Set</td><td><img src="images/graph--dominating-set-solved.png" alt="Dominating Set" width="420"><br>Dominating Set</td></tr>
<tr><td><img src="images/graph--graph-coloring-solved.png" alt="Graph Coloring" width="420"><br>Graph Coloring</td><td><img src="images/graph--clique-cover-solved.png" alt="Clique Cover" width="420"><br>Clique Cover</td></tr>
<tr><td><img src="images/graph--max-cut-solved.png" alt="Max Cut" width="420"><br>Max Cut</td><td><img src="images/graph--minimum-cut-solved.png" alt="Minimum Cut" width="420"><br>Minimum Cut</td></tr>
<tr><td><img src="images/graph--cut-solved.png" alt="Cut" width="420"><br>Cut</td><td><img src="images/graph--weighted-cut-solved.png" alt="Weighted Cut" width="420"><br>Weighted Cut</td></tr>
<tr><td><img src="images/graph--minimum-spanning-tree-solved.png" alt="Minimum Spanning Tree" width="420"><br>Minimum Spanning Tree</td><td><img src="images/graph--steiner-tree-solved.png" alt="Steiner Tree" width="420"><br>Steiner Tree</td></tr>
<tr><td><img src="images/graph--hamiltonian-cycle-solved.png" alt="Hamiltonian Cycle" width="420"><br>Hamiltonian Cycle</td><td><img src="images/graph--traveling-salesperson-solved.png" alt="Traveling Salesperson" width="420"><br>Traveling Salesperson</td></tr>
</table>

Directed Hamiltonian Cycle and Minimum Traveling Salesperson have no Graph screenshot yet. The mockup draws Directed Hamiltonian Cycle as a Layered Graph (below); the backend draws it as a directed tour here.
</details>

---

## Grouped Graph (clause graph)

One node per literal, grouped into one cluster per clause, with the clusters on a ring. Edges join a literal to its complement in another clause, so a satisfying assignment shows up as one green literal in every cluster. Hovering a literal traces that variable everywhere it appears.

<table><tr>
<td><img src="images/clause--clause-graph-solved.png" alt="Clause graph, solved" width="420"></td>
<td><img src="images/clause--clause-graph-steps.png" alt="Clause graph, backtracking" width="420"></td>
</tr><tr><td>Solved: one true literal per clause</td><td>Steps: C2 has no true literal left, so the solver backs out</td></tr></table>

**Backend:** `IGroupedGraphVisualization`, spec `GroupedGraphSpec(Clauses, Variables)` (usually `GroupedGraphSpec.FromLiterals(problem.clauses)`), step shape `Assignment`. SAT and 3SAT get identical pictures from the same code.

**Payload**

```
{ "kind": "groupedGraph", "layout": "ring", "shape": "assignment", "rule": "satisfiability",
  "groups":    [{ "id": "c0", "label": "C1", "members": [literal ids] }],
  "nodes":     [{ "id": "c0-1", "label": "¬x2", "variable": "v:x2", "positive": false, "group": "c0" }],
  "variables": [{ "id": "v:x2", "label": "x2" }],
  "edges":       [{ "id", "a", "b" }],   // complement pairs across clauses
  "clauseEdges": [{ "id", "a", "b" }] }  // every pair inside a clause
```

**Frame:** `event, caption, focus, ok?`, `nodes` (literal states), `groups` (clause states; a state map here, not group indices), `assignment: { variableId: bool }`.

**States.** Literals of an unassigned variable `Background`; the variable being tried `ElementHighlight` on its occurrences; true literals kept (green on the confirmed answer), and their clause `Covered`; false literals `False`; a clause whose literals are all false `Rejected`, with its literals.

**Edges.** An Edges switch shows complement pairs (default) or adds the within-clause edges, which makes this exactly the 3SAT → Independent Set graph.

**Ties to reductions.** Clause and literal ids (`c{i}`, `c{i}-{j}`, `v:{name}`) are the ids gadgets use, so the 3SAT reductions link straight to this picture.

**Formula view (#925).** SAT, 3SAT and Weighted Max-SAT also draw the same spec and steps as a `Formula` picture (`IFormulaVisualization`, `kind: "formula"`, `layout: "cnf"`): this payload's `groups`, `nodes` and `variables` without the edges, and this frame plus `variables` (each variable chip's state). See "The Formula picture (#925)" in [adding-a-visualization](../guides/adding-a-visualization.md).

**Clause weights (#1057, optional).** A weighted problem (Weighted Max-SAT) gives each Formula group a `weight` and each frame a `satisfiedWeight`; both are absent for SAT and 3SAT, whose payloads are unchanged:

```
"groups": [{ "id": "c0", "label": "C1", "members": ["c0-0", "c0-1"], "weight": "1" },
           { "id": "c1", "label": "C2", "members": ["c1-0", "c1-1"], "weight": "2" }]
frame:    { ..., "satisfiedWeight": "3" }   // weight of the clauses with a true literal in this assignment
```

Both are whole numbers written as strings, so a browser never rounds one above 2^53 (#1034). A frontend writes the weight beside the clause label (`C1 · w 1`) and shows the satisfied total with the frame.

---

## Bipartite Graph

Elements on one side, sets on the other, and an edge for every membership. The certificate picks from one side, marked **● PICKED**, and constrains the other.

<table><tr>
<td><img src="images/bip--set-cover-solved.png" alt="Set Cover, solved" width="420"></td>
<td><img src="images/bip--set-cover-steps.png" alt="Set Cover, greedy steps" width="420"></td>
</tr><tr><td>Set Cover, Solved</td><td>Set Cover, Steps</td></tr>
<tr>
<td><img src="images/bip--exact-cover-solved.png" alt="Exact Cover" width="420"></td>
<td><img src="images/bip--exact-hitting-set-solved.png" alt="Exact Hitting Set" width="420"></td>
</tr><tr><td>Exact Cover (picks sets, each element exactly once)</td><td>Hitting Set, as implemented: Exact Hitting Set (picks elements, each set hit exactly once)</td></tr></table>

**Backend:** `IBipartiteVisualization`, spec `BipartiteSpec(Universe, Sets, K, BipartitePick, BipartiteRule)`.

| Problem | `pickSide` | `rule` | Step shape |
| --- | --- | --- | --- |
| Set Cover | `sets` | `atLeastOnce` | `ChosenSets` (`S1`, `S2`, …) |
| Exact Cover | `sets` | `exactlyOnce` | `ChosenSets` |
| Hitting Set (#698: exactly once) | `elements` | `exactlyOnce` | `NodeSet` |

**Payload**

```
{ "kind": "bipartiteGraph", "layout": "columns", "pickSide", "rule", "k"?,
  "elements": [{ "id": "e:1", "label": "1" }],
  "sets":     [{ "id": "S1", "label", "members": [element ids] }],
  "edges":    [{ "id": "e:1~S1", "a", "b" }] }
```

**Frame:** `event, caption, focus, ok?`, `nodes`, `edges`, `hits: { id: count }` (drawn as ×N badges).

**States.** Picked nodes and their edges kept, green on the confirmed answer (highlighted while a brute force tries them); constraints hit the required number of times `Covered`; hit twice under exactly-once `Rejected`; unhit `Rejected` once a whole answer is judged; under exactly-once, an unpicked choice that would double up `Blocked`.

**Layout.** The set column is sorted by the average position of its elements to cut crossings. Names stay in instance order (S1, S2, …) so they match the certificate.

**Factor Graph for SAT.** `IFactorGraphVisualization` (SatFactorGraphVisualization, Sat3FactorGraphVisualization) uses the same type with `pickSide: "assignment"`: variables (`v:x1`) on the left, clauses (`c0`) on the right, one edge per literal (id `c{i}-{j}`, `positive` false for ¬x, drawn dashed). Step shape `Assignment`. True variables and true-literal edges green, false ones `False`; a clause with a true literal `Covered`, with none `Rejected`.

<img src="images/clause--factor-graph-solved.png" alt="SAT factor graph" width="640">

**Wire change.** The set problems still send their nested set list in the old list format. The node-link payload is only under `format=frames`.

---

## Formula

*Proposed (mockup built, for review).* The formula itself, the way it is written: one box per clause, the literals inside a clause joined by ∨, the boxes joined by ∧, negation written ¬x. A long formula wraps onto more lines between clauses. A strip underneath shows each variable's value so far (–, T or F). It is an additional visualization for SAT and 3SAT, selectable next to the Grouped Graph (the default) and the Factor Graph; it replaces nothing. It brings back what the old list-format SAT view (`kind: "sat"`) showed, which the frames revamp dropped when `SatDefaultVisualization` moved to the Grouped Graph.

<table><tr>
<td><img src="images/formula--3sat-steps.png" alt="Formula, 3SAT, mid-run" width="420"></td>
<td><img src="images/formula--3sat-rejected.png" alt="Formula, 3SAT, a clause fails" width="420"></td>
</tr><tr><td>Steps: x₁ and x₂ kept (Committed), the forced x₄ highlighted</td><td>Steps: C4 has no true literal left, so it and its literals are Rejected</td></tr>
<tr>
<td><img src="images/formula--3sat-solved.png" alt="Formula, 3SAT, solved" width="420"></td>
<td><img src="images/formula--sat-failed.png" alt="Formula, SAT, a run that found nothing" width="420"></td>
</tr><tr><td>Solved: the confirmed answer is green</td><td>Done with ok = false: the picks are Rejected, never green</td></tr></table>

**Backend (proposed):** `IFormulaVisualization`, the same spec as the Grouped Graph (`GroupedGraphSpec(Clauses, Variables)`, usually `GroupedGraphSpec.FromLiterals(problem.clauses)`), step shape `Assignment`. Classes: `SatFormulaVisualization` and `Sat3FormulaVisualization`. Every SAT and 3SAT solver that draws on the Grouped Graph draws on the Formula with no extra code. New `VisualizationType` value `Formula` (in all three places, [README.md](README.md) §3.3).

**Payload:** the Grouped Graph's groups, nodes and variables, without its edges.

```
{ "kind": "formula", "layout": "cnf", "shape": "assignment", "rule": "satisfiability",
  "groups":    [{ "id": "c0", "label": "C1", "members": ["c0-0", "c0-1"] }],
  "nodes":     [{ "id": "c0-1", "label": "¬x2", "variable": "v:x2", "positive": false, "group": "c0" }],
  "variables": [{ "id": "v:x2", "label": "x2" }] }
```

**Frame:** the Grouped Graph frame (`event, caption, focus, step, ok?`, `nodes` = literal states, `groups` = clause states, `assignment`), plus `variables: { variableId: state }` for the strip. `GroupedGraphFrames.Frame` builds everything except `variables`.

**Ids** are the Grouped Graph's exactly: clause `c{i}`, literal occurrence `c{i}-{j}` (0-based, one per occurrence, so a literal written twice is two pills), variable `v:{name}` (escaped). So the Grouped Graph, the Factor Graph and the Formula color the same literal the same way, and the Reduction View matches gadgets on these ids.

**States** (the Grouped Graph's rules, so the three SAT pictures always agree):

| Element | State | When | Mark besides color |
| --- | --- | --- | --- |
| Literal | `Background` | Its variable is unassigned | plain outline |
| Literal | `ElementHighlight` | Its variable is being tried (in `focus`), or a brute force's whole candidate makes it true | thick amber outline |
| Literal | `Committed` | True, kept so far by an incremental solver (DPLL, backtracking; #886) | dashed outline, lighter green |
| Literal | `Solution` | True in the confirmed answer only (a correct Done, or an Accept that ends the run) | solid green fill |
| Literal | `False` | False under the assignment (approved Oct 10). The tried variable's false literals stay `False` | a strike through the letters only (never the subscript), dotted outline |
| Literal | `Rejected` | In a clause whose literals are all false; or a true literal (a pick) on a Done with `ok: false` | thick red outline |
| Clause | `Covered` | Has a true literal | light green, ✓ by its name |
| Clause | `ElementHighlight` | In the focus of a Try | thick amber outline |
| Clause | `Rejected` | All its literals false, or the focus of a Reject | light red, ✗ by its name |
| Variable chip | `ElementHighlight` / `Committed` / `Solution` / `Rejected` | As its true literals; a false variable is `False`, an unassigned one `Background` | the value letter T, F or – |

Green never appears on a run that found nothing. A run stopped by the time limit ends on a blank Done (every element `Background`, caption "Stopped after …"). Redux's SAT solvers end an unsatisfiable run with no assignment, so that Done is blank apart from its caption; a solver whose Done carries its last candidate gets that candidate drawn `Rejected` (the mockup's brute force does, to show the rule).

**Layout** (pure arithmetic, ports to D3 or React as is): a name of letters then digits (`x10`, `Bar7`) is drawn as its letters with the digits as a real subscript (a `tspan` at 78% of the label size, shifted down), and any other name (`a`, `foo_2`) is drawn plain; a literal's pill is as wide as its label; clauses pack left to right with ∨ (muted) between pills and a bold ∧ between boxes; a clause that doesn't fit the line starts the next one, with the ∧ leading it; a single clause wider than the line wraps at its ∨s inside a taller box. The clause name sits above its box. The strip wraps the same way, with its ASSIGNMENT label.

**Text belongs to a piece.** Every piece of text in the picture is drawn inside the group of the piece it belongs to, so it moves with that piece: a clause's name, ✓/✗ mark, its ∨s and the ∧ that leads it sit in the clause's group; a literal's label in its pill; the ASSIGNMENT label in the strip's group with the chips. There is no free-floating heading: the "FORMULA · CNF" heading over the formula is gone (*proposed, pending approval, Oct 20*), and what it said goes in the legend under the picture, outside the SVG, which is worded from the layout and operators ("Boxes are clauses, joined by ∧; the literals inside are joined by ∨ (CNF). Every clause must hold: a clause holds when one of its literals is true."). In the SAT ↦ 3SAT pair each pane's title sits in its pane's group and the ↦ with the separator. The screenshots on this page still show the old heading (see the note below).

**Fallback.** None needed: the layout only ever adds lines. The mockup caps formulas at 60 clauses and 30 variables, like the other mockups' caps; a frontend can scroll. The layout runs at the picture's box width, clamped to 320–800, so a phone wraps the formula instead of shrinking it.

**Hover** a literal or a chip to trace its variable everywhere, or a clause to trace its literals and their variables; everything else turns grey with a dashed outline.

<details><summary>More Formula frames</summary>

<table>
<tr><td><img src="images/formula--sat-instance.png" alt="Formula, SAT, instance" width="420"><br>Instance: a long SAT formula wraps between clauses</td><td><img src="images/formula--sat-stopped.png" alt="Formula, stopped by the time limit" width="420"><br>Stopped by the time limit: the Done stays blank</td></tr>
</table>
</details>

**Open questions for review**

1. Should Formula become SAT's and 3SAT's default visualization, ahead of the Clause Graph? It is the picture students know from the textbook.
2. Keep the extra `variables` map in the frame, or have frontends work the chips out from `assignment`, `focus` and the literal states?
3. A repeated literal (x1 ∨ x1 ∨ x2) is drawn as written, one pill per occurrence, because the ids are per occurrence. Merge repeats instead?
4. An unsatisfiable run's Done is blank apart from its caption (the solvers send no assignment). Should it mark every clause `Rejected` instead?

> **Stale screenshots.** The six `formula--*.png` images above, and `reduction--sat-3sat-build.png` / `reduction--sat-3sat-map.png` under [Reduction](#reduction), predate the heading removal: they still show "FORMULA · CNF" over the formula (and over each pane of the pair). The mockup no longer draws it. There is no scripted capture on this branch, so they are listed here to retake.

### Formula, generalized

*Approved Oct 21; built in the backend (#929, local branches `feat/929-formula-modular` and `feat/929-formula-problems`, merged into `local/viz-integration`); no frontend draws it yet.* The same picture, driven entirely by its payload so the frontend has no problem-specific knowledge: the payload says how to lay the formula out, what its pieces are and which operators join them, and the frontend draws whatever it is given. Today's SAT/3SAT payload (`layout: "cnf"`, above) stays valid and is written byte for byte as before (pinned by `FormulaCnfCompat_Endpoint_Tests`); everything below is optional, added on top, and left out of the JSON when unset. The mockup's Formula tab draws every example in this section (Problem: DNF, Prime Factorization, 0-1 Integer Linear Programming, Subset Sum).

**Backend.** The JSON shapes are in `Interfaces/graphs/FormulaFrames.cs` (`FormulaPayload`, now with optional `outer`, `inner`, `arrange`, `noun`; `FormulaGroupDto` with `members` or `expr`; `FormulaVariableDto` with optional `type`, `range`) and `Interfaces/graphs/FormulaExpressions.cs` (`FormulaExpr`, `FormulaOps`, `FormulaLayouts`, `FormulaGroupState`, `FormulaExprFrame`, `FormulaFrameDraft`, `FormulaExprFrames.Build`). A problem's view implements `IFormulaExprVisualization<TProblem, TStep>`: `Describe` (the payload), `Draw` (one solver step as a frame, given whether it is an Accept the run ends on) and `Solved` (the Done frame of an answer string, for a solver that records no steps); the frames hook, the stopped-run Done and the `step` indices come for free. The new optional payload fields come after the old ones in the JSON (`…, "variables": […], "outer": "and", "arrange": "stack", "noun": "constraint"`); key order carries no meaning.

**Opt-in listing.** Redux_GUI has no renderer for the Formula (or the Nested Set), so every Formula and Nested Set view implements the marker `IOptInVisualization` (`IFormulaVisualization`, `IFormulaExprVisualization` and `INestedSetVisualization` extend it). The listings Redux_GUI reads (`/Navigation/Problem_VisualizationsRefactor`, `/Navigation/Batch/allVisualizations`, `allVisualizationTypes`, `allInfo`, the contributor profile) leave them out unless the client passes **`includePictures=true`**; a frontend that draws the picture types passes it. A client that names one still gets it (`/info`, `visualize`, `visualizeRun`, the Reduction View).

**Layouts** (`layout`):

| `layout` | Draws | Extra fields |
| --- | --- | --- |
| `rows` | Groups as boxes joined by an outer operator, each group's content joined by an inner operator (a literal list) or given as an expression tree (`expr`). Boxes flow left to right and wrap at group boundaries (`arrange: "flow"`, the default), or take a line each (`"stack"`), the outer operator leading every later box. | `outer`, `inner` (operator names; default `and`, `or`), `arrange`, `noun` (what a group is called in the legend: "constraint") |
| `cnf` | A preset of `rows`: `outer: "and"`, `inner: "or"`, groups called clauses. Today's payload. | none |
| `dnf` | A preset of `rows`: `outer: "or"`, `inner: "and"`, groups called terms. | none |
| `equation` | Each group is one expression on its own line(s), unboxed until it has a state, wrapped at its top-level operators first. | none |
| `tree` | Reserved for nested formulas drawn as a tree. Not designed; drawn as `equation` until it is. | none |

```
// rows, stacked: 0-1 ILP's constraints, one per line, joined by ∧
{ "kind": "formula", "layout": "rows", "outer": "and", "arrange": "stack", "noun": "constraint",
  "shape": "assignment", "rule": "constraints",
  "groups": [{ "id": "r0", "label": "R1", "expr":
    { "id": "r0-rel", "op": "le", "args": [
      { "id": "r0-s0", "op": "plus", "args": [
        { "id": "r0-m0", "op": "mul", "args": [{ "id": "r0-c0", "num": 2, "variable": "v:x1" }, { "id": "r0-x0", "var": "v:x1" }] },
        { "id": "r0-x1", "var": "v:x2" }] },
      { "id": "r0-d", "num": 5 }] } }],
  "variables": [{ "id": "v:x1", "label": "x1", "type": "int", "range": [0, 1] }, { "id": "v:x2", "label": "x2", "type": "int", "range": [0, 1] }] }

// equation: Subset Sum as Σ(chosen) = T
{ "kind": "formula", "layout": "equation", "noun": "equation", "shape": "assignment", "rule": "subsetSum",
  "groups": [{ "id": "e0", "label": "", "expr": { "id": "eq", "op": "eq", "args": [
    { "id": "sum", "op": "sum", "args": [{ "id": "s0", "num": 1, "variable": "v:x1" }, { "id": "s1", "num": 7, "variable": "v:x2" }] },
    { "id": "T", "num": 28 }] } }],
  "variables": [{ "id": "v:x1", "label": "x1", "type": "int", "range": [0, 1] }, { "id": "v:x2", "label": "x2", "type": "int", "range": [0, 1] }] }

// dnf: exactly the cnf payload with "layout": "dnf" (groups D1, D2, …)
```

**Expression pieces.** A group holds either `members` (today's literal list, the inner operator over its literals) or `expr`, a tree of (each piece writes only its own fields; Redux's builders give every piece an id):

| Piece | Drawn as |
| --- | --- |
| `{ "id", "var": "v:x1" }` | A variable occurrence: a pill with the variable's label |
| `{ "id", "num": 7, "variable"?: "v:x2" }` | A number (a 64-bit integer), plain text until it has a state (then a pill in that state's colors). `variable` ties it to a chip, so hover traces it and it can share the chip's state |
| `{ "id", "label": "?", "variable"? }` | A placeholder, drawn like a number. The backend also writes a number too large for a 64-bit integer this way, as its digits (Prime Factorization of a huge n) |
| `{ "id"?, "op": "plus", "args": [ … ] }` | An operator node, by name, n-ary where the operator is. `not` over a variable occurrence folds into one ¬x pill, as CNF draws it |

Every piece that can change state has an id that stays the same from frame to frame (as `c{i}-{j}` does for a literal), so step states, gadget links and the verifier's "show where it fails" can target it. An operator node's id owns its symbols (∨, the parentheses, the commas); its symbols are drawn inside its group.

**One operator table.** The frontend keeps a single table, referenced by name (`OPS` in `formula.js`; the backend's names are `FormulaOps`, and its builders use no others):

| Name | Symbol | Fixity | Precedence |
| --- | --- | --- | --- |
| `eq`, `le`, `ge`, `lt`, `gt` | = ≤ ≥ < > | infix, never chained without parentheses | 0 |
| `or` | ∨ | infix, associative | 1 |
| `and` | ∧ | infix, associative | 2 |
| `plus`, `minus` | + − | infix (`plus` associative) | 3 |
| `times` | × | infix, associative | 4 |
| `mul` | (none: 2x) | juxtaposition | 4 |
| `not`, `neg` | ¬ − | prefix | 6 |
| `sum` | Σ(a, b, …) | call | 9 |
| anything else | `name(a, b, …)` | call | 9 |

A child that binds looser than its parent gets parentheses; a same-precedence child on the right does too unless both are the same associative operator (so a + b + c, but a − (b − c)). An unknown name is drawn generically as `name(a, b)` and named in the legend, never an error. Wrapping: a run that fits stays on the line; one wider than a line is cut at its shallowest operators first (a sum of products breaks at +, never inside a product; Σ(…) = T breaks at =), and the operator at a break leads the new line. A flat CNF clause packs exactly as today.

**Variables.** Each variable has a `type`: `bool` (the default: a chip `x₁ T`, `F` or `–`, as today) or `int` (`x₁ = 1`, `rest = 15`), with an optional `range: [lo, hi]` the layout sizes the chip from. A CNF payload writes no `type` (so `bool`). The frame's `assignment` holds a boolean or a number. The strip is labelled ASSIGNMENT when every variable is boolean, VALUES otherwise, and the label is part of the strip.

**Frame additions** (`FormulaExprFrame`: the CNF frame's fields in the same order, then `exprs` when set). `nodes` keys any piece id; a group's state may carry a `note` (only stacked rows and equations use one) (`"groups": { "r0": { "state": "Rejected", "note": "total 6 > 5" } }`), drawn after its label inside its group; and `exprs: { groupId: expr }` replaces a group's expression for that frame, for a solver that builds the formula as it goes (Prime Factorization). The states and their rules are the shared vocabulary: `Covered` for a group that holds (✓), `Rejected` for one that fails (✗), `False` for a false literal, a number left out or a 0 variable (struck through), `ElementHighlight` for what the step is trying, `Committed` for what an incremental solver has kept, `Solution` only on the confirmed answer. A DNF term with a false literal is `False`; when every term is, all are `Rejected`.

**The legend** is worded from the payload alone and drawn outside the picture: the layout and its operators ("Boxes are terms, joined by ∨; the literals inside are joined by ∧ (DNF). One term that holds is enough: a term holds when all its literals are true."; "Each box is a constraint, joined by ∧, one per line. Every constraint must hold."; "One equation, wrapped at its top-level operators; it holds when both sides are equal."), any operator that needs a word (Σ, unknown names), and what the strip's values are.

**Examples** (names as Redux has them; the mockup's steps follow each solver's recorded steps on `local/viz-integration`, and so do the backend views `PrimeFactorFormulaVisualization`, `IntProgrammingFormulaVisualization` and `SubsetSumFormulaVisualization`):

| Problem | Layout | Solver the frames follow | What it shows |
| --- | --- | --- | --- |
| SAT, 3SAT | `cnf` | Backtracking (DPLL), Brute Force (mockup reference solvers, as before) | Unchanged apart from the heading moving to the legend |
| DNF (not a Redux problem) | `dnf` | A brute force written for the mockup | The layout with its operators swapped. No Redux problem takes a DNF formula; it is labelled as an illustration |
| Prime Factorization | `equation` | Prime Factorization Trial Division (`PrimeFactorSolver`): a Reject when i does not divide what is left, an Accept per division, an Accept for a last prime over 1, Done | `60 = ?` built up to `60 = 2 × 2 × 3 × 5`, one frame per step through `exprs`: the factors found so far (`Committed`, the new one highlighted) times what is left; integer chips `i` and `rest`. The solver's `QuantumProgress` steps now also carry `divisor` and `remaining` (optional; left out for every other quantum solver): a Reject and a division's Accept carry both; the last prime's Accept and the Done carry `remaining: "1"` and no divisor, so the backend's frames leave `i` unset there and show `rest = 1` (the mockup keeps the last i and the last prime). Ids: `e0`, `eq`, `n`, `f{k}`, `rest`, `prod`, chips `v:i`, `v:rest` |
| 0-1 Integer Linear Programming | `rows`, `stack` | 0-1 ILP Brute Force (`IntegerProgrammingBruteForce`): every 0/1 vector from all zeros, x₁ flipping fastest; a Reject naming the rows over their bounds, the Accept of the first that passes, Done (with no answer, the last try, #905) | One constraint per line (`2x₁ + 3x₂ − x₃ ≤ 5`), a broken row `Rejected` with its total as the note, 0/1 chips. A Reject's focus is the rows over their bounds (`r{i}`), not the Table's row ids. Ids: `r{i}`, `r{i}-rel`, `r{i}-x{j}`, `r{i}-c{j}`, `r{i}-m{j}`, `r{i}-n{j}`, `r{i}-s{k}`, `r{i}-zero`, `r{i}-d` |
| Subset Sum | `equation` | Subset Sum Brute Force (`SubsetSumBruteForce`): every non-empty subset in mask order; an Accept for the one that adds up to T, a Reject for every other; with none, a blank Done | `Σ(1, 7, 12, 15) = 28`, the numbers left out struck through, the equation `Covered` or `Rejected` with its sum as the note. Any Subset Sum solver draws on it (Fast Approximation, incremental, keeps its numbers `Committed`). Ids: `e0`, `eq`, `sum`, `s{i}`, `T` |

The defaults stay as they are (Quantum Circuit for Prime Factorization, Table for 0-1 ILP, Packing for Subset Sum); each Formula is a selectable, opt-in second view, like SAT's, whose list format and legacy `visualizationType` are its default's and whose `/info` `pictureType` is `Formula`.

**Decisions (Oct 21)**

1. `rows` (with `cnf` / `dnf` presets) and `equation`, expression trees and the operator table are the Formula contract. `tree` waits.
2. Prime Factorization, 0-1 ILP and Subset Sum all get the Formula as a second view.
3. Prime Factorization's steps record the divisor and what is left (additively, above).
4. Notes are only for stacked rows and equations.
5. No heading in the picture; legend text belongs to the frontends.

---

## Nested Set

*Proposed (mockup built, for review).* The sets drawn as sets. Every element of U is a labelled dot on a circle, and every set is a padded, rounded region around its own elements (an Euler-style hull), with its name on its edge, so overlaps and subsets show directly. It is an additional visualization for Set Cover, Exact Cover and Hitting Set (as implemented, Exact Hitting Set, #698), selectable next to the Bipartite Graph (the default); it replaces nothing. It brings back a set-shaped picture: the old list-format view (`kind: "set"`, Redux_GUI's `StandardSetSvgReact.js`) wrote the sets out as nested boxes, and that look survives as this picture's fallback.

<table><tr>
<td><img src="images/nested--set-cover-steps.png" alt="Set Cover, greedy steps" width="420"></td>
<td><img src="images/nested--exact-cover-steps.png" alt="Exact Cover, Algorithm X conflict" width="420"></td>
</tr><tr><td>Set Cover, Steps: S1 kept (Committed), S4 tried</td><td>Exact Cover, Steps: S1 and S4 kept, the sets that would double up Blocked, element 4 out of options (Rejected)</td></tr>
<tr>
<td><img src="images/nested--exact-cover-solved.png" alt="Exact Cover, solved" width="420"></td>
<td><img src="images/nested--exact-hitting-set-conflict.png" alt="Exact Hitting Set, a set hit twice" width="420"></td>
</tr><tr><td>Exact Cover, Solved</td><td>Exact Hitting Set, brute force: {1,2} hits S1 twice (Rejected, ×2 badge)</td></tr></table>

**Backend (proposed):** `INestedSetVisualization`, the same spec as the Bipartite Graph (`BipartiteSpec(Universe, Sets, K, BipartitePick, BipartiteRule)`) and the same step shapes: `ChosenSets` for Set Cover and Exact Cover, `NodeSet` for Hitting Set. Classes: `SetCoverNestedSetVisualization`, `ExactCoverNestedSetVisualization`, `HittingSetNestedSetVisualization`. New `VisualizationType` value `NestedSet`.

| Problem | `pickSide` | `rule` | Step shape |
| --- | --- | --- | --- |
| Set Cover | `sets` | `atLeastOnce` | `ChosenSets` |
| Exact Cover | `sets` | `exactlyOnce` | `ChosenSets` |
| Hitting Set (exactly once) | `elements` | `exactlyOnce` | `NodeSet` |

**Payload:** the Bipartite Graph's elements and sets, without its edges.

```
{ "kind": "nestedSet", "layout": "regions", "pickSide", "rule", "k"?,
  "elements": [{ "id": "e:1", "label": "1" }],
  "sets":     [{ "id": "S1", "label": "S1", "members": ["e:1", "e:2"] }] }
```

**Frame:** the Bipartite frame without `edges`: `event, caption, focus, step, ok?`, `nodes` (elements and sets), `hits: { id: count }` (×N badges). `BipartiteFrames.Frame` builds it as is.

**Ids** are the Bipartite Graph's exactly: element `e:{x}` (escaped), set `S{i+1}` by position. Both pictures color the same element and set the same way.

**States** (the Bipartite Graph's rules):

| Element | State | When |
| --- | --- | --- |
| Pick (a set, or an element in Hitting Set) | `ElementHighlight` | Being tried; every pick of a brute force's whole candidate |
| Pick | `Committed` | Kept so far by an incremental solver (greedy, Algorithm X). Dashed outline |
| Pick | `Solution` | The confirmed answer only |
| Pick | `Blocked` | Exactly-once only: not picked, and would double up on something already covered. Dashed grey |
| Pick | `Rejected` | A pick on a Done with `ok: false`; the focus of an incremental Reject |
| Constraint (an element, or a set in Hitting Set) | `Covered` | Hit by the picks the required number of times |
| Constraint | `Rejected` | Hit more than once under exactly-once (with a ×N badge, an annotation, not a state); unhit when a whole answer is judged |

A Done with `ok: false` draws its picks and the constraints they leave unhit `Rejected`; green never appears on a run that found nothing. As in the Bipartite Graph, an empty failed answer (Exact Cover and Hitting Set send none) is judged as nothing, so that Done is blank apart from its caption. A run stopped by the time limit ends blank. Set Cover's rule is at least once, so it never has `Blocked`; its conflicts are an element in no set, or greedy going over K (both a Done with `ok: false`).

**Layout** (pure arithmetic, ports to D3 as is):

1. The dots go on a circle, in the order that keeps each set's elements next to each other: every order is tried for up to 9 elements (the first stays put), a barycentre sweep beyond that. Ties keep the first order found, so the same instance always lands the same way.
2. A region is the convex hull of its dots grown by a padding: offset straight edges joined by arcs (one dot is a circle, two a capsule). Because every dot is on the circle, no hull can contain another dot.
3. Padding: small sets first get the smallest; two sets that share an element never share a padding, so their outlines stay apart where they overlap.
4. The set's name sits on its region: candidates go round the hull every 15°, the side facing away from the centre first, each slid a little in or out across the edge; then, for a set nested in others (whose edge runs close to theirs), points inside the region on the line between two of its dots. The first candidate that clears every dot, keeps 6 px from every placed name and crosses no other region's outline wins. If a set has none, the regions don't fit and the set list is drawn ("no room for S2's label").
5. Fills sit under all the outlines, and dots and names on top, so an overlap never hides a membership.

**Fallback: the set list.** The regions are drawn only when all of these hold:

- at most **12 elements** and **8 sets**;
- no element in more than **4** sets that overlap (more nested outlines stop reading);
- every region clears every dot outside it by **4 px** (dot radius plus padding);
- every set's name finds a free spot on its region (no other name, dot or outline under it).

Otherwise the picture is the set list: U on top, then one row per set, its elements written out as chips inside braces (`S1 { 1 2 }`), each chip carrying that element's state. The header says why the regions didn't fit, and a Layout switch forces the list.

<img src="images/nested--set-list.png" alt="Nested Set, set-list fallback" width="640">

**Hover** a dot to trace it and every set it is in, or a set to trace its region and its elements.

<details><summary>More Nested Set frames</summary>

<table>
<tr><td><img src="images/nested--set-cover-instance.png" alt="Set Cover, instance" width="420"><br>Set Cover, Instance</td><td><img src="images/nested--set-cover-solved.png" alt="Set Cover, solved" width="420"><br>Set Cover, Solved</td></tr>
<tr><td><img src="images/nested--set-cover-failed.png" alt="Set Cover, greedy over K" width="420"><br>Set Cover, Done with ok = false: greedy uses 3 sets, K = 2, so its picks are Rejected</td><td><img src="images/nested--exact-cover-failed.png" alt="Exact Cover, no exact cover" width="420"><br>Exact Cover, Done with ok = false and no picks: blank apart from the caption</td></tr>
<tr><td><img src="images/nested--exact-hitting-set-solved.png" alt="Exact Hitting Set, solved" width="420"><br>Exact Hitting Set, Solved</td><td><img src="images/nested--exact-hitting-set-failed.png" alt="Exact Hitting Set, none exists" width="420"><br>Exact Hitting Set, Done with ok = false</td></tr>
</table>
</details>

**Open questions for review**

1. Is the fallback threshold right (12 elements, 8 sets, 4 overlapping sets per element), or should the set list be the default and the regions an option?
2. An element covered twice under exactly-once is `Rejected` with a ×2 badge here, as in the Bipartite Graph's backend. The brief for this picture said `Blocked` with a ×2 badge. Keep `Rejected` so both pictures agree?
3. Should the Packing problems (Bin Packing, Knapsack, Partition, Subset Sum) get a Nested Set picture too? Recommendation: no, the Packing picture already draws their items to scale in their containers.
4. An empty failed answer (Exact Cover, Hitting Set) draws blank. Should it mark every constraint `Rejected` instead?
5. Should Nested Set replace the Bipartite Graph as the default for any of the three problems?

---

## Automaton

States laid out left to right in the order the machine reaches them. The start state gets an incoming arrow and accept states get a double ring. Transitions between the same two states share one arrow with a combined label. The input tape underneath shows what has been read.

<table><tr>
<td><img src="images/auto--dfa-ends-in-ab-input-abaab.png" alt="DFA mid-run" width="420"></td>
<td><img src="images/auto--nfa-contains-ab-with.png" alt="NFA mid-run, all branches" width="420"></td>
</tr><tr><td>DFA, Steps</td><td>NFA, Steps (all branches at once)</td></tr></table>

**Backend:** `IAutomatonVisualization`, spec `AutomatonSpec(AutomatonKind.Dfa | Nfa, States, Alphabet, Transitions, Start, Accepting, Input)` with `AutomatonTransition(From, Symbol, To)`; step shape `ActiveStates(states, position)`.

**Payload**

```
{ "kind": "dfa" | "nfa", "layout": "layered",
  "states": [{ "id": "q:1", "label": "1", "layer": 0 }], "start": "q:1", "accepting": [ids],
  "alphabet": ["a", "b"], "input": ["a", "b", "a"],
  "transitions": [{ "id": "q:1>q:2", "a", "b", "label": "a,b", "symbols": ["a", "b"], "epsilon": false }],
  "garbage"?: { "id": "garbage", "label": "Garbage", "missing": [{ "state", "symbol" }] },   // DFA
  "paths"?:   [{ "id": "p1", "label", "accepted", "outcome", "frames": [...] }], "pathsTruncated"? }  // NFA
```

**Frame:** `event, caption, focus, ok?`, `position` (symbols read), `active: [state ids]`, `nodes`, `edges`.

**States.** Active states `ElementHighlight` while running; the arrow just taken `ElementHighlight`. On Done, an accepted run's final accept states are green, a rejected run's active states `Rejected`, and states the run never reached `Untraveled`.

**Decided behavior**

- **DFA missing transitions** go to a separate, isolated **Garbage** state drawn in red. A run that falls in stays there and is rejected. A symbol of the input outside the alphabet is a missing move too: the run falls into Garbage, and `garbage.missing` lists the `{ state, symbol }` it hit (only that one, since the run stops there), so Garbage appears even when every in-alphabet move exists. The symbol is not added to `alphabet`. An NFA has no Garbage: its branches die there (path outcome `dies`).
- **NFA** shows all branches at once by default. A **One path** switch follows a single run, chosen from a dropdown. The backend computes the runs (`paths`, up to 40, accepting ones first), each with its outcome (`accepts`, `rejects` or `dies`) and its own frames.
- **ε-transitions** (NFA) are dashed (`epsilon: true`).
- **Edge labels stay strings**, never fed to a number scale.

A **Trace Table** view (one row per step) is available as a second visualization; see [Table](#table-and-trace-table).

<details><summary>More automaton examples</summary>

<table><tr>
<td><img src="images/auto--dfa-ends-in-ab-input-abba.png" alt="DFA, rejected input" width="420"><br>DFA, input that ends rejected</td>
<td><img src="images/auto--nfa-redux-default.png" alt="NFA, Redux default" width="420"><br>NFA, Redux's default instance</td>
</tr></table>
</details>

---

## Layered Graph

Directed graphs drawn left to right in ranks, so most edges point forward. Edges that point backward close a cycle; they run as curves under the rows, where they're easy to spot.

<table><tr>
<td><img src="images/layered--topological-sort-solved.png" alt="Topological Sort, solved" width="420"></td>
<td><img src="images/layered--topological-sort-steps.png" alt="Topological Sort, steps" width="420"></td>
</tr><tr><td>Topological Sort, Solved</td><td>Topological Sort, Steps</td></tr></table>

**Backend:** `ILayeredVisualization`, spec `LayeredSpec(Nodes, Edges, LayeredRule) { Directed, K, Source, Target }` with `LayeredEdgeInput(From, To, Weight)`. The step shape depends on the rule (`LayeredFrames.StepShape(rule)`):

| Problem (`rule`) | `shape` | Step shape | How it reads |
| --- | --- | --- | --- |
| Topological Sort (`topologicalSort`) | `order` | `Tour` | Order badges; placed nodes kept, nodes ready to place `Covered`; a placed edge that points backward `Rejected` |
| Feedback Arc Set (`feedbackArcSet`) | `removedSet` | `EdgeSet` | Removed edges are the answer (kept, green on the confirmed answer, or highlighted while a brute force tries them); a cycle that survives `Rejected` |
| Feedback Node Set (`feedbackNodeSet`) | `removedSet` | `NodeSet` | Removed nodes are the answer; their edges `Untraveled`; a surviving cycle `Rejected` |
| Strongly Connected Components (`stronglyConnectedComponents`) | `groups` | `Components` | Components as group colors; visited nodes `Covered`; Kosaraju's finish order in `finish` |
| SSSP (`singleSourceShortestPath`), SPSP (`singlePairShortestPath`) | `distances` | `Distances` | Each node's distance under it, ∞ until reached. Settled nodes and their tree edges kept, reached ones `Covered`, unreachable ones `Untraveled`. SPSP ends with only the path green. |
| Kernel (`kernel`) | `chosenSet` | `NodeSet` | Chosen nodes are the answer; an edge between two of them `Rejected`. A node outside the set with an edge into it is `Covered`, as is that edge; without one it is `Rejected` once a whole candidate is judged |

**Payload**

```
{ "kind": "layeredGraph", "layout": "ranked", "shape", "rule", "directed": true, "weighted",
  "nodes": [{ "id", "label", "layer", "row" }], "layers": [[ids]],
  "edges": [{ "id": "a>b", "a", "b", "back": bool, "weight"?, "label"? }],
  "k"?, "source"?, "target"? }
```

**Frame:** `event, caption, focus, ok?`, `nodes`, `edges`, and per shape `order`, `groups` + `finish`, or `dist` (null = ∞) + `pred`.

**Edges and loops.** Parallel edges merge, keeping the lightest weight and listing all in `label`. The directed feedback problems, SSSP and SPSP accept loops; a loop is drawn as a back edge.

**Layout.** Break cycles by depth-first search (from the source first), rank by longest path, order each rank by the average position of its neighbors, and draw back edges as curves under the rows. The backend sends the layers and rows.

<details><summary>Every Layered Graph problem, solved</summary>

<table>
<tr><td><img src="images/layered--feedback-arc-set-solved.png" alt="Feedback Arc Set" width="420"><br>Feedback Arc Set</td><td><img src="images/layered--feedback-node-set-solved.png" alt="Feedback Node Set" width="420"><br>Feedback Node Set</td></tr>
<tr><td><img src="images/layered--strongly-connected-components-solved.png" alt="Strongly Connected Components" width="420"><br>Strongly Connected Components</td><td><img src="images/layered--single-source-shortest-path-solved.png" alt="Single-Source Shortest Path" width="420"><br>Single-Source Shortest Path</td></tr>
<tr><td><img src="images/layered--single-pair-shortest-path-solved.png" alt="Single-Pair Shortest Path" width="420"><br>Single-Pair Shortest Path</td><td><img src="images/layered--directed-hamiltonian-cycle-solved.png" alt="Directed Hamiltonian Cycle in the mockup" width="420"><br>Directed Hamiltonian Cycle, as the mockup draws it. The backend draws it as a directed tour in the <a href="#graph">Graph</a> picture.</td></tr>
</table>
</details>

---

## Flow Network

The source sits at the far left and the sink at the far right; every other node is placed by its hop distance from the source. Each edge reads flow/capacity and gets thicker as it fills.

<table><tr>
<td><img src="images/flow--flow-solved.png" alt="Flow network, solved" width="420"></td>
<td><img src="images/flow--flow-steps.png" alt="Flow network, augmenting path" width="420"></td>
</tr><tr><td>Solved: the S side, the T side and the cut edges</td><td>Steps: pushing flow along one augmenting path</td></tr></table>

**Backend:** `IFlowVisualization`, spec `FlowSpec(Nodes, Edges, Source, Sink)` with `FlowEdgeInput(From, To, Capacity)`; step shape `NetworkFlow` (`flow`, `path`, `value`, `side`). Used by Minimum S-T Cut.

**Payload**

```
{ "kind": "flowNetwork", "layout": "sourceToSink", "rule": "minimumSTCut", "source", "sink",
  "nodes": [{ "id", "label", "layer", "row" }], "layers": [[ids]],
  "edges": [{ "id": "a>b", "a", "b", "capacity", "label"? }] }
```

**Frame:** `event, caption, focus, ok?`, `nodes`, `edges`, `flow: { edgeId: units }`, `value`, `path: [{ edge, forward, units }]`, and on a correct Done `groups` (0 = S, 1 = T) and `cut`.

**Steps.** One frame per augmenting path: the flow on every edge and the path used, with backward residual arcs marked (`forward: false`). Full edges are `Covered`.

**Ending.** When no path is left, the nodes the source can still reach form side S. The full edges from S to T are green and add up to the maximum flow; edges from T back to S are `Untraveled`.

**Parallel edges** between the same two nodes in the same direction add their capacities; `label` lists each one.

---

## Packing

Every number problem here is the same question in a different container: which items go where so a total hits its mark. Items sit in a pool at the top; containers are drawn to scale below with their line. Anything past a limit turns red.

<table><tr>
<td><img src="images/packing--partition-solved.png" alt="Partition, solved" width="420"></td>
<td><img src="images/packing--partition-steps.png" alt="Partition, steps" width="420"></td>
</tr><tr><td>Partition, Solved</td><td>Partition, Steps</td></tr>
<tr>
<td><img src="images/packing--knapsack-binary-solved.png" alt="Knapsack" width="420"></td>
<td><img src="images/packing--bin-packing-solved.png" alt="Bin Packing" width="420"></td>
</tr><tr><td>Knapsack: a weight limit and a value goal</td><td>Bin Packing: one container per bin</td></tr></table>

**Backend:** `IPackingVisualization`, spec `PackingSpec(Items, PackingRule) { Target, Limit, AtLeast, Bins }` with `PackingItemInput(Size, Value, Label)`; step shape `Placement` (the container of each item, −1 = left out), so one drawing serves every problem.

| Problem (`rule`) | Containers |
| --- | --- |
| Partition (`partition`) | S1 and S2, each with a target of half the total |
| Subset Sum (`subsetSum`) | "Chosen", with target T |
| Knapsack (`knapsack`) | "Knapsack", with weight limit W and value goal V (`atLeast`) |
| Bin Packing (`binPacking`) | "Bin 1" … up to K, each with capacity C; `maxBins` = K |

**Payload:** `{ kind: "packing", rule, items: [{ id: "I1", label, size, value? }], containers: [{ id: "C1", label, target?, limit?, atLeast? }], total, maxBins? }`.

**Frame:** `event, caption, focus, ok?`, `items`, `containers`, `assign: [container index per item]`, `totals: [{ size, value? }]`.

**States.** Placed items kept, green on the confirmed answer (highlighted while a brute force tries a whole placement); a container over its limit `Rejected`; a container whose line is met `Covered`; a missed target `Rejected` once a whole placement is judged; items left out of a correct answer `Untraveled`.

<details><summary>Subset Sum</summary>

<img src="images/packing--subset-sum-solved.png" alt="Subset Sum" width="640">

The mockup also shows Subset Product on a log scale. That problem lives only on a demo branch, not in Redux.
</details>

### Maximum-Value 0-1 Knapsack and Change-Making (#1059, #1014)

*Backend: Change-Making is `IChangeVisualization` ([ChangeFrames.cs](../../Interfaces/Packing/ChangeFrames.cs), step shape `Change`). Maximum-Value 0-1 Knapsack is `IMaxKnapsackVisualization` ([MaxKnapsackFrames.cs](../../Interfaces/Packing/MaxKnapsackFrames.cs), step shape `BestSelection`).* Two more shapes on the Packing picture. The four shapes above are unchanged.

<table><tr>
<td><img src="images/packing--maximum-value-knapsack-solved.png" alt="Maximum-Value 0-1 Knapsack, solved" width="420"></td>
<td><img src="images/packing--maximum-value-knapsack-steps.png" alt="Maximum-Value 0-1 Knapsack, brute force steps" width="420"></td>
</tr><tr><td>Maximum-Value 0-1 Knapsack, Solved: no value line, and optimality is its own check</td><td>Brute Force: the set being tried in amber, the best so far as the dashed bar behind Value</td></tr>
<tr>
<td><img src="images/packing--change-making-solved.png" alt="Change-Making, solved" width="420"></td>
<td><img src="images/packing--change-making-steps.png" alt="Change-Making, DP trace back" width="420"></td>
</tr><tr><td>Change-Making, Solved: each coin once with a count badge, and the path back through the table in green</td><td>Dynamic Programming, trace back: each step drops one coin into the change</td></tr></table>

| Problem (`rule`) | Containers |
| --- | --- |
| Maximum-Value 0-1 Knapsack (`maxValueKnapsack`) | "Knapsack", with weight limit W and no value line: value is maximized, so the row shows the current total and the best total so far |
| Change-Making (`changeMaking`) | "Amount" (`measure: "amount"`), which must equal X (`target`), and "Coins" (`measure: "count"`), at most K (`limit`): two lines on the same change. Items are the coin values, each drawn once |

**Payload, added fields.** Maximum-Value Knapsack: items carry `index` (1-based, the certificate names items by it). Its weights and values can be 64-bit and are sent as plain numbers, which a browser rounds past 2^53: fine for the length of a bar, and the exact numbers are in the labels and captions. Change-Making: `items` are the distinct coin values in input order, `containers` get `measure: "amount" | "count"`, and the payload adds `table: { amounts: X + 1 }`. The table is sent and drawn only when X is at most 100 (`ChangeFrames.LongestTable`); past that both `table` fields are missing, one step stands for the whole table, and coins of one value go in together.

**Frame, added fields.**

```
// Maximum-Value 0-1 Knapsack
assign                     // the set being looked at now (0 = in, -1 = out)
best?:      int[]          // the best set so far, same shape as assign
bestValue?: int            // best and bestValue are missing in the Done frame, whose set is the answer
bound?:     int            // Branch and Bound: the most this branch could still reach (fractional bound, rounded down)

// Change-Making
counts:     int[]          // how many of each coin are in the change
table?: { best: (int | null | "inf")[],   // fewest coins for each amount 0..X; null = not worked out yet
          cur?: int, reads?: [int], pick?: int, path?: [int], bad?: int }
```

**States.**

- *Maximum-Value Knapsack.* The set being tried (brute force) or the current branch (Branch and Bound) is `ElementHighlight`. The best set so far is `Committed`, and a dashed `Committed` bar behind Value shows its total. An item in both keeps the amber ring on the `Committed` fill. Modified Greedy draws the items it has taken `Committed` and the item it is testing `ElementHighlight`. The first item that doesn't fit is `Rejected`, and the closing comparison highlights the single most valuable item against the kept greedy set. Branch and Bound adds an "at most N" marker for its bound. A branch whose bound can't beat the best so far is cut, and its caption is red. The Done frame's set is `Solution`; the rest are `Untraveled`. A weight over W is `Rejected`, as for Knapsack.
- *Checks.* Weight within W, and value equal to the certificate's total: this is what the Solution Verifier checks. Optimality is a separate check, as Redux's Optimality Verifier is. For Modified Greedy the check can fail ("Not optimal: the best is 220"), which is how the default instance shows the 1/2-approximation falling short.
- *Change-Making.* Badges (×2) are annotations, not states. While the table fills, the amount being worked out is `ElementHighlight`, the amounts it reads (one per coin) get a dashed amber ring, and the one it keeps gets a solid ring. The coin it ends with is highlighted in the pool. During the trace back, visited cells and the coins in the change are `Committed`, and the current cell and the coin just added are `ElementHighlight`. On a correct Done the path and the coins are `Solution`. On a "no" (more than K coins needed, or X can't be made) the X cell is `Rejected` and nothing is green. Memoization fills only the amounts reachable from X; the rest stay blank.

**Why the DP table sits in the same picture.** It is drawn as a strip of amounts 0 to X under the change (the mockup has 20 to a line; the frontend draws 10, so a line is a decade and it fits a phone). It is not a second `Table` picture, for three reasons. The table is one-dimensional, so a Table grid would be a single row X + 1 wide. The trace back is the link between the table and the change: each step lights a cell and drops a coin. And Memoization's blank cells only make sense next to the amount being made. The cost is a new step shape for Packing (fewest coins per amount, plus the coin chosen at each), rather than reusing `TableCells`. If the team prefers a separate Table picture, the same frames fit a one-row `grid`, with the Packing picture getting only the trace back.

<details><summary>More steps</summary>

<table><tr>
<td><img src="images/packing--maximum-value-knapsack-steps-bnb.png" alt="Branch and Bound cutting a branch" width="420"></td>
<td><img src="images/packing--maximum-value-knapsack-greedy-solved.png" alt="Modified Greedy, solved, not optimal" width="420"></td>
</tr><tr><td>Branch and Bound: "at most 120" is below the best so far, 220, so the branch stops</td><td>Modified Greedy: 160, the optimality check fails (the best is 220)</td></tr>
<tr><td><img src="images/packing--change-making-steps-table.png" alt="Change-Making, filling the table" width="420"></td><td></td></tr>
<tr><td>Filling amount 39: it reads 38, 32, 29 and 14 and keeps 32 (+ a 7)</td><td></td></tr></table>
</details>

---

## Schedule

Time runs left to right, drawn to scale. Both problems use the `Schedule` type; `payload.rule` tells them apart.

<table><tr>
<td><img src="images/schedule--job-sequencing-solved.png" alt="Job Sequencing" width="420"></td>
<td><img src="images/schedule--pump-scheduling-cost-minimization-solved.png" alt="Pump Scheduling" width="420"></td>
</tr><tr><td>Job Sequencing: one row per job, deadline ticks</td><td>Pump Scheduling: 24 hourly rows, tank level and cost below</td></tr></table>

**Job Sequencing** (`IJobScheduleVisualization`, spec `JobScheduleSpec(Jobs, K)` with `ScheduleJob(Time, Deadline, Penalty)`, step shape `JobOrder`) gives each job a row. Its bar is when it runs on the one machine, the tick is its deadline, and a job that ends past the tick turns `Rejected` and costs its penalty. Jobs are numbered from 0 (`J0`, "Job 0"), as in the instance (#846).

```
payload: { kind: "schedule", rule: "jobSequencing", jobs: [{ id, label, time, deadline, penalty }], k, span }
frame:   order, runs: [{ job, start, end, late }], jobs (states), penalty
```

**Pump Scheduling** (`IPumpScheduleVisualization`, spec `PumpScheduleSpec(...)`, step shape `PumpPlan`) gives each pump a row of 24 hours, with the tank level and the cost of each hour charted underneath on the same axis. Shaded hours are the peak tariff. A startup mark shows when a pump turns on and pays its startup cost.

```
payload: { kind: "schedule", rule: "costMinimization" | "emergencyResilience",
           hours: [{ id: "t0", label: "00:00", demand, peak }], pumps: [{ id, name, flow, power, startupCost }],
           tank: { capacity, level, minimum }, rates: { onPeak, offPeak }, budget? }
frame:   reached: [{ states, low, high, best }], schedule: [{ hour, on, starts, inflow, level, energy, startup }],
         upTo, hours, cells (P1t0 …), budget?
```

**Steps.** Job Sequencing records the orders tried (a brute force). Pump Scheduling records three phases: the dynamic program's forward pass (the band of tank levels still reachable, hour by hour, in `reached`), the trace back, and the chosen schedule replayed hour by hour (`upTo`). Pumps that are on are kept, green on the confirmed answer, and `Rejected` when the final schedule fails the check (the CM solver rounds tank levels, so this can happen); an hour whose tank level leaves its bounds is `Rejected`.

<details><summary>Steps and Emergency Resilience</summary>

<table><tr>
<td><img src="images/schedule--job-sequencing-steps.png" alt="Job Sequencing steps" width="420"><br>Job Sequencing, Steps</td>
<td><img src="images/schedule--pump-scheduling-emergency-resilience-solved.png" alt="Emergency Resilience" width="420"><br>Pump Scheduling, Emergency Resilience</td>
</tr></table>
</details>

---

## Quantum Circuit

One wire per qubit, gates in the order they run, and the oracle drawn as a box. Each step applies one column of gates. Bars underneath show how likely each outcome is if you measured right then; bar color shows the amplitude's sign, so you can watch the oracle flip signs and the last gates turn them into one clear answer.

<table><tr>
<td><img src="images/quantum--bernstein-vazirani-solved.png" alt="Bernstein-Vazirani, solved" width="420"></td>
<td><img src="images/quantum--bernstein-vazirani-steps.png" alt="Bernstein-Vazirani, steps" width="420"></td>
</tr><tr><td>Bernstein-Vazirani, Solved</td><td>Bernstein-Vazirani, Steps</td></tr></table>

**Backend:** `IQuantumCircuitVisualization`. `Describe` returns a `QuantumCircuitSpec` from one of the `QuantumCircuits` factories (`Deutsch`, `DeutschJozsa`, `BernsteinVazirani`, `Simon`, `UnstructuredSearch`, `PrimeFactorization`). There is no `ParseAnswer`. Step shape `QuantumProgress` (`applied`, `queries`, `outcome`, `counts`, `result`).

**Payload**

```
{ "kind": "quantumCircuit", "problem": "bernsteinVazirani" | …,
  "qubits":  [{ "id": "q0", "name": "x0", "role": "query" | "helper" | "output" | "index" | "count" | "work" }],
  "columns": [{ "id": "t0", "gates": [{ "id", "type": "h" | "x" | "z" | "cx" | "measure" | "box",
                                        "qubits": [int], "control"?, "label"?, "oracle"? }] }],
  "stages":  [{ "label", "from", "to" }],
  "measure": [qubit indices], "readout": "bits" | "decimal", "inputBits", "simulated": bool, "note"?, "number"? }
```

**Frame:** `event, caption, focus, ok?`, `applied` (columns applied so far), `queries: [{ input, output }]` (classical oracle calls), `columns`, `gates`, `qubits` (states), `bars?: [{ outcome, probability, sign }]`, `outcome?`, `counts?`, `result?`.

**States.** The column being applied and its gates `ElementHighlight`. Measured qubits turn green only when a measurement is accepted or the Done is correct, and `Rejected` otherwise. For a classical solver that applies no columns, the circuit ends `Untraveled`.

**Decided behavior**

- **Measured qubits are listed high bit first** (`measure`), so a measured outcome reads as the item number (#848).
- **Grover** (Unstructured Search) records one Try per column, then an Accept only if the measured item is marked, and a Reject if not. A missed measurement is never green (#847).
- **Shor** (Prime Factorization) is drawn but not simulated (`simulated: false`); the frontend may simulate it.
- Probabilities come from a statevector simulation in the backend, up to 16 qubits. This replaces today's two formats (a D3 gate list or raw OpenQASM behind a flag); QASM becomes an export.

<details><summary>The other quantum problems</summary>

<table>
<tr><td><img src="images/quantum--deutsch-solved.png" alt="Deutsch" width="420"><br>Deutsch</td><td><img src="images/quantum--deutsch-jozsa-solved.png" alt="Deutsch-Jozsa" width="420"><br>Deutsch-Jozsa</td></tr>
<tr><td><img src="images/quantum--simon-s-problem-solved.png" alt="Simon's Problem" width="420"><br>Simon's Problem</td><td><img src="images/quantum--unstructured-search-solved.png" alt="Unstructured Search" width="420"><br>Unstructured Search (Grover)</td></tr>
<tr><td><img src="images/quantum--prime-factorization-solved.png" alt="Prime Factorization" width="420"><br>Prime Factorization (Shor)</td><td></td></tr>
</table>
</details>

---

## Board

A grid of squares for puzzles that live on a board.

<table><tr>
<td><img src="images/board--sudoku-steps.png" alt="Sudoku, steps" width="420"></td>
<td><img src="images/board--n-queens-solved.png" alt="N-Queens, solved" width="420"></td>
</tr><tr><td>Sudoku, Steps (this screenshot predates #839 and #886: placed digits are now Committed, a lighter dashed green, until the answer is confirmed)</td><td>N-Queens, Solved</td></tr></table>

**Backend:** `IBoardVisualization`, spec `BoardSpec(BoardGame.Sudoku | Queens, Size) { Box, LabelsFrom, Clues, PieceKind }`; step shape `BoardCells` (cell values and conflicts). Cell ids are `r{row}c{column}`, from 0.

```
payload: { kind: "board", game: "sudoku" | "queens", size, box?, labelsFrom, clues: [{ id, r, c, value }] }
frame:   values: { cellId: text }, pieces: [{ id, r, c, kind: "queen" }], cells (states),
         links: [{ from, to, state }]
```

**Sudoku** shows clues in bold and the solver's digits plain, with the square being tried highlighted. A clash is a `Rejected` link between two squares in the same row, column or box that hold the same digit.

**N-Queens** shows each queen as it lands. A square ruled out gets a `Rejected` link back to the queen attacking it. A Hints switch shades every attacked square.

**Green only for the confirmed answer (#839, #886).** Squares the solver filled are kept while it works, `ElementHighlight` while a brute force tries a whole board, green only on a Done with `ok: true`, and `Rejected` on a failed Done. Squares, pieces and links are all a board needs, so later grid puzzles (Latin squares, Kakuro) can use the same shape.

**What it can't draw yet.** Boards are square, and `BoardGame` has only `Sudoku` and `Queens`. A rectangular grid, or a puzzle where a covered square differs from an empty one (Minesweeper), needs a new `BoardGame` value here and in the frontend's renderer first.

---

## Table and Trace Table

Rows and columns instead of dots and lines. Three shapes share one renderer, drawn in HTML rather than SVG.

<table><tr>
<td><img src="images/table--edit-distance-steps.png" alt="Edit Distance, steps" width="420"></td>
<td><img src="images/table--0-1-integer-programming-solved.png" alt="0-1 Integer Programming" width="420"></td>
</tr><tr><td>Grid: Edit Distance, each cell and the neighbors it reads</td><td>Matrix: 0-1 Integer Programming, constraints against variables</td></tr></table>

**Backend:** `ITableVisualization<TProblem, TPartial>`. Unlike the other types, the visualization fills the cells: `Describe` returns a `TableSpec(TableShape, Columns) { RowLabels, Title, RowAxis, ColumnAxis }`, `Draw` returns one `TableDraft` per step, `Blank` the instance with nothing worked out, `Start` (optional) that blank as the run's steps write it, and `Solved` (optional) the answer. The builder adds ids, focus and the closing frame.

**The blank.** The payload carries `blank: { values: [[text | null]] }`: the instance with nothing worked out, which is the picture before Run (draw it instead of the first frame, which is already solver work such as 0-1 ILP's first try). Edit Distance's blank is the grid before any cell is computed, and 0-1 ILP's is the constraint matrix before any assignment is tried. A trace table's blank is its start row, from `ITableVisualization.Start`: DFA and NFA in the start state, before any symbol is read; SSSP and SPSP as Dijkstra starts, with the source at 0 and every other node at ∞. A run stopped by the time limit closes on the blank (a Done, `ok: false`), and so does a run whose answer can't be drawn. A finished run with no answer is not blank: 0-1 ILP with no solution closes on its last try (#905).

| `shape` | Problems | Step shape | How it reads |
| --- | --- | --- | --- |
| `grid` | Edit Distance | `TableCells` | The cell being computed is `ElementHighlight`, with arrows from the neighbors it read. The trace back keeps the cheapest edit path, and the last frame draws it green. |
| `matrix` | 0-1 Integer Programming | `Assignment` | One row per constraint, with its total against the bound. Rows that hold are `Covered`, rows over the bound `Rejected`; the assignment is kept while the solver works and green on the confirmed answer. With no solution the Done (`ok: false`) keeps the last try: x `Rejected`, its rows `Rejected` or `Covered` as in the tries, and a caption with how many were tried (#905). |
| `trace` | DFA, NFA (`AutomatonTraceTable`), SSSP, SPSP (`DistanceTraceTable`) | the problem's own (`ActiveStates`, `Distances`) | One row per step, added as the run reaches it. Cells that changed this step are underlined. |

```
payload: { kind: "table", shape, columns: [{ id: "c0", label, key? }], rows: [{ id: "r0", label? }],
           title?, rowAxis?, columnAxis?, blank: { values: [[text | null]] } }
frame:   values: [[text | null]], rows (states), cells (states, ids "r0c1"), changed: [cell ids],
         arrows?: [{ from, to, best }]    // grid only
```

The trace tables are second visualizations next to the problem's own picture (`DFATableVisualization`, `NFATableVisualization`, `SSSPTableVisualization`, `SPSPTableVisualization`), driven by the same solver steps.

<details><summary>Trace tables</summary>

<table>
<tr><td><img src="images/table--dfa-acceptance-solved.png" alt="DFA trace table" width="420"><br>DFA</td><td><img src="images/table--nfa-acceptance-solved.png" alt="NFA trace table" width="420"><br>NFA</td></tr>
<tr><td><img src="images/table--single-source-shortest-path-problem-solved.png" alt="SSSP trace table" width="420"><br>Single-Source Shortest Path</td><td><img src="images/table--single-pair-shortest-path-problem-solved.png" alt="SPSP trace table" width="420"><br>Single-Pair Shortest Path</td></tr>
</table>
</details>

---

## Tripartite Matching, Geometry and Code Tree

Three problems that aren't graphs, each with its own picture type, following the same rules.

<table><tr>
<td><img src="images/misc--convex-hull-steps.png" alt="Convex Hull, merge step" width="420"></td>
<td><img src="images/misc--3-dimensional-matching-solved.png" alt="3-Dimensional Matching" width="420"></td>
</tr><tr><td>Geometry: Convex Hull, merging two hulls (this screenshot predates #849 and #850: the right hull is now purple, the merge walks a chain, and finished sub-hull corners are Committed until the answer is confirmed)</td><td>Tripartite Matching: 3-Dimensional Matching</td></tr></table>

**Tripartite Matching** (`TripartiteMatching`; `ITripartiteVisualization`, spec `TripartiteSpec(X, Y, Z, Triples)`, step shape `ChosenTriples`). Three columns X, Y and Z; each triple is a line through its three names. Chosen triples kept, green on the confirmed answer; names used once `Covered`, triples that share a name with a chosen one `Blocked`, names used twice `Rejected` with a ×2 badge.

```
payload: { kind: "tripartite", x: [{ id: "x1", name }], y, z, triples: [{ id: "T1", x, y, z }] }
frame:   chosen: [triple ids], repeats: { id: count }, elements (states), triples (states)
```

**Geometry** (`Geometry`; `IGeometryVisualization`, spec `GeometrySpec(Points)`, step shape `HullBuild`). Points drawn to scale on real axes. Steps follow Redux's divide-and-conquer solver: the pieces being merged (left and right hull), the chain the merge walks, and dropped points `Rejected`. **Green only for the confirmed hull (#849):** finished sub-hull corners are kept while the solver works, and on a correct Done the hull's corners are green, numbered in output order, and the points inside `Covered`.

```
payload: { kind: "geometry", points: [{ id: "P1", x, y }] }
frame:   pieces: [{ points, role: "piece" | "left" | "right" }], chain, hull (Done only), points (states)
```

**Code Tree** (`CodeTree`; `ICodeTreeVisualization`, spec `CodeTreeSpec(Text)`, step shape `HuffmanForest`). A Huffman tree that grows bottom-up. Each step merges the two lightest trees under a new parent; merged nodes and their edges are kept as they are committed, and green once the tree is done. Left edges are 0, right edges are 1; finished characters show their code under them, and the encoded bits run underneath.

```
payload: { kind: "codeTree", text, symbols: [{ id: "c1", code, label, count }] }
frame:   merged: [{ id: "n1", weight, left, right }], roots, codes, nodes, edges ("n1.0", "n1.1"), bits?
```

<img src="images/misc--lossless-data-compression-solved.png" alt="Huffman code tree" width="640">

---

## Search Tree and Game Tree

The solver's choices drawn as a tree that grows step by step. It's a second visualization for a backtracking or branch-and-bound solver.

<table><tr>
<td><img src="images/search--3sat-solved.png" alt="3SAT search tree" width="420"></td>
<td><img src="images/search--quantified-boolean-formula-game-tree-solved.png" alt="QBF game tree" width="420"></td>
</tr><tr><td>Search Tree: 3SAT backtracking</td><td>Game Tree: Quantified Boolean Formula (planned)</td></tr></table>

**Backend:** `ISearchTreeVisualization<TProblem, TPartial>`, spec `SearchTreeSpec(Problem)`. The tree comes only from the steps' `tree` patches (`SolverStep.Tree`), which a solver adds through the recorder overloads that take a `tree` lambda:

```
SearchNode = { nodeId: int, parentId: int | null, label: "x2=F" | "(1,3)" | …,
               state: "queued" | "explored" | "pruned" | "failed" | "solution" | "skipped", bound? }
```

A step is about its last patch. Steps without patches still work in every other picture, so solvers add them one at a time. Today five solvers do: `Sat3BacktrackingSolver`, `GraphColoringBacktracking`, `TSPBranchAndBound`, `NQueensBacktracking` and `ThreeDimensionalMatchingBacktracking`. Knapsack has a search-tree mockup but no backend tree yet.

```
payload: { kind: "searchTree", problem, instance, maxLeaves: 12 }
frame:   nodes: [{ id: "n3", parent, label, kind, state, bound?, order?, hidden? }], total, cut
```

**How it reads.** The node being worked on `ElementHighlight`; explored choices `Covered`; queued nodes `Untraveled` (best-first solvers only). Branches the solver cut without exploring, and branches it explored and backed out of, are `Rejected` (drawn dashed and solid). A best-so-far path is kept; the answer's path turns green. Best-first solvers get numbered `order` badges for the order nodes left the queue.

**Folding.** Past 12 leaves, the backend folds cut siblings into one "k cut" node and finished branches into "+k more" (`kind: "cut"` and `"more"`).

**Game Trees** (*planned*, #662) add a band per turn and a badge for who wins from each position; branches never needed once a turn is decided are `skipped` (`Untraveled`). `SearchNodeState.Skipped` exists for them; no solver uses it yet.

<details><summary>Other search trees</summary>

<table>
<tr><td><img src="images/search--knapsack-binary-solved.png" alt="Knapsack branch and bound" width="420"><br>Knapsack, branch and bound (mockup only)</td><td><img src="images/search--traveling-salesperson-solved.png" alt="TSP" width="420"><br>Traveling Salesperson</td></tr>
<tr><td><img src="images/search--graph-coloring-solved.png" alt="Graph Coloring" width="420"><br>Graph Coloring</td><td><img src="images/search--n-queens-solved.png" alt="N-Queens" width="420"><br>N-Queens</td></tr>
<tr><td><img src="images/search--generalized-geography-game-tree-solved.png" alt="Generalized Geography" width="420"><br>Generalized Geography (planned)</td><td><img src="images/search--3sat-steps.png" alt="3SAT mid-run" width="420"><br>3SAT, Steps (best-first order badges)</td></tr>
</table>
</details>

---

## Reduction

The instance you gave on the left, the instance the reduction builds on the right. Both panes reuse the picture types above; a reduction never draws anything itself.

<img src="images/reduction--3sat-clique-build.png" alt="3SAT to Clique, build phase" width="760">

*Build: each clause becomes a cluster of three nodes.*

<img src="images/reduction--3sat-clique-map.png" alt="3SAT to Clique, map back" width="760">

*Map back: the clique on the right sets the assignment on the left, piece by piece.*

**Endpoint:** `POST /ProblemProvider/reductionView?reduction=<name>[&solver=<target solver>]`, body = the SOURCE instance. A reduction needs construction steps (`IRecordedReduction`), a backward map (`IReversibleReduction`) and a frames picture on both problems; otherwise the answer is a 400 naming what is missing.

**Three phases, one frame list**

1. **Build** (`phase: "build"`). One frame per construction step, in both problems' own words. The source ids a step came from and the target pieces it added are highlighted. Pairs a rule deliberately leaves unjoined come as `target.skipped` ("rule says no"). Past 150 steps the rest fold into one step, so the build always ends with the whole target.
2. **Solve** (`phase: "solve"`). The target is solved by the reduction's `ReductionViewSolver()` if it names one, else the target's default solver; `?solver=` overrides both. The source pane stays at rest.
3. **Map back** (`phase: "map"`). The target's answer is mapped to the source's answer, one piece at a time. The part mapped so far is kept.

Only the last frame is a Done with `ok`: the source's verifier on the mapped-back answer (#840). Every frame carries `step` (#895), counted within its own phase: the construction step in `build`, the solver step in `solve`, the backward map's step in `map`; null on a frame the view adds.

**Response**

```
{ "type": "Reduction", "kind": "reduction", "reduction", "reductionName", "solver",
  "source": { "problem", "instance", "picture": { "type", "payload" } },
  "target": { "problem", "instance", "picture": { "type", "payload" },
              "buildOrder": { "nodes": [ids], "edges": [ids] } },
  "gadgets": [{ "gadgetKind", "sourceIds", "targetIds", "note"? }],
  // gadgetKind ∈ element | group | edgeRule | palette | orGadget | bound
  "frames": [{ "phase", "event", "caption", "ok"?, "bound"?, "gadgets"?: [indices],
               "sourceFocus": [ids], "targetFocus": [ids],
               "source": { …that picture's state fields },
               "target": { …that picture's state fields, "builtNodes"?, "builtEdges"?, "skipped"? } }] }
```

During Build, the target shows the first `builtNodes` nodes and `builtEdges` edges of `buildOrder`, so any frame renders on its own when scrubbed to. Each pane's state fields are exactly that picture's own frame fields (`nodes`, `edges`, `groups`, `assignment`, …).

**Hover and color.** Hovering any piece on either side highlights what it became, through the gadget list. "Color gadgets" gives each gadget and its source a shared color.

**SAT → 3SAT with both sides as formulas (proposed).** With the Formula picture, Karp's 3SAT Reduction can show both panes as formulas: each SAT clause becomes its 3SAT clauses (kept, padded by repeating a literal, or split into a chain joined by new variables), and the gadgets (a group per clause, an element per literal and per variable, and the new variables tied to the clause whose split made them) already use the Formula's ids on both sides. The frames follow `ReductionView.Create` and #840: the build ends on a plain "target built" Accept, the solve ends on an Accept (or a Reject when there is no answer), and only the last map frame is a Done with `ok`. The mockup's Reduction tab has it.

<table><tr><td><img src="images/reduction--sat-3sat-build.png" alt="SAT to 3SAT, build" width="420"><br>Build: C1 has five literals, so it becomes C1, C4 and C5, chained by x₆ and x₇</td><td><img src="images/reduction--sat-3sat-map.png" alt="SAT to 3SAT, map back" width="420"><br>The last frame (the map's Done), gadget colors on: the SAT answer agrees with the 3SAT answer on every original variable; x₆ and x₇ stay on the 3SAT side</td></tr></table>

**Reductions with a Reduction View today:** Clique → 3SAT, Clique → Vertex Cover, Directed Hamiltonian → Hamiltonian, Exact Cover → Subset Sum, Graph Coloring → Clique Cover, Graph Coloring → Exact Cover, Graph Coloring → SAT, Hitting Set → Exact Cover, Independent Set → Clique, Partition → Weighted Cut, SAT → 3SAT, 3SAT → Clique, 3SAT → 3-Dimensional Matching, 3SAT → Graph Coloring, 3SAT → 0-1 Integer Programming, Subset Sum → Knapsack, Subset Sum → Partition, Vertex Cover → Feedback Arc Set, Vertex Cover → Feedback Node Set, Vertex Cover → Set Cover.

<details><summary>The other two mockup reductions</summary>

<table>
<tr><td><img src="images/reduction--clique-vertex-cover-build.png" alt="Clique to Vertex Cover, build" width="420"><br>Clique → Vertex Cover, Build</td><td><img src="images/reduction--clique-vertex-cover-map.png" alt="Clique to Vertex Cover, map back" width="420"><br>Clique → Vertex Cover, Map back</td></tr>
<tr><td><img src="images/reduction--3sat-graph-coloring-build.png" alt="3SAT to Graph Coloring, build" width="420"><br>3SAT → Graph Coloring, Build</td><td><img src="images/reduction--3sat-graph-coloring-map.png" alt="3SAT to Graph Coloring, map back" width="420"><br>3SAT → Graph Coloring, Map back</td></tr>
</table>
</details>

---

## Boolean Circuit and Grammar

The Boolean Circuit is built, for CircuitSAT (`BooleanCircuit`; `ICircuitVisualization`, step shape `CircuitValues`; #1056). Circuit Value, which would use the same picture, and the Grammar picture are *planned (#662)*: there is no backend code for them yet, and their formats below are the mockup's proposal. The images are the mockup's.

<table><tr>
<td><img src="images/cgram--circuit-value-steps.png" alt="Circuit Value, steps" width="420"></td>
<td><img src="images/cgram--context-free-grammar-membership-solved.png" alt="CYK table and parse tree" width="420"></td>
</tr><tr><td>Boolean Circuit: evaluating gate by gate</td><td>Grammar: the CYK table, then the parse tree</td></tr></table>

**Boolean Circuit.** Inputs on the left, gates in evaluation order, the output on the right. A wire carrying 1 is thick and solid, a wire carrying 0 thin and dashed, so values read without color; green stays reserved for the answer. The gate being evaluated and the wires it reads are `ElementHighlight`. CircuitSAT steps through input assignments: a step sets the inputs, one step per gate evaluates it, and the output is then `Rejected` (0) or, in the answer, `Solution` (1).

```
payload: { kind: "circuit", inputs: string[], gates: { name, op, in: string[] }[], output }
frame:   { event, caption, focus, values: { name -> 0 | 1 }, nodes: { name -> { state } }, edges: { "g1.1" -> { state } }, step, ok? }
```

- `op` is `AND`, `OR` or `NOT`, the gates of Redux's circuits; the gates are in the instance's order, each after the wires it reads. `output` may be an input.
- A wire has the name of the input or gate it comes from. `values` holds the wires known so far; one that is absent has no value yet.
- `edges` are the connections into a gate, `{gate}.{k}` for its k-th input (from 1), so a gate that reads one wire twice has two.
- In Redux_Frontend a wire that skips a column has a row of its own there, a dot marks where one wire splits, and on a narrow screen the circuit runs from top to bottom.

**Grammar (CYK).** A triangle of cells, shortest substrings first. The cell being filled is `ElementHighlight`, with dashed amber marks on the pairs of cells that produced something. If the top cell holds the start variable, the parse tree is drawn and its cells outlined green. Grammars must be in Chomsky Normal Form.

```
// Circuit Value (planned): the circuit payload above, with assign: { input -> 0 | 1 }
// Grammar:  V, Σ: string[]; rules: { head, body: [a] | [B, C] }[]; start: string; w: string
```

<img src="images/cgram--circuit-sat-solved.png" alt="Circuit-SAT" width="640">

---

## Tape and Stack Machines

*Planned (#662).* The Automaton picture plus a tape with a head (Turing machine, LBA) or one stack per live branch (PDA). There is no backend code yet.

<table><tr>
<td><img src="images/machine--turing-machine-acceptance-steps.png" alt="Turing machine, steps" width="420"></td>
<td><img src="images/machine--pushdown-automaton-acceptance-solved.png" alt="PDA" width="420"></td>
</tr><tr><td>Turing machine: the head and the cell just written</td><td>Pushdown automaton: one stack per branch</td></tr></table>

**Formats** follow Redux's DFA and NFA tuple style in Sipser's order: `((Q, Σ, Γ, δ, q0, q_accept, q_reject), w)` for Turing machines and LBAs, `((Q, Σ, Γ, δ, q0, Z0, F), w)` for PDAs. Labels use standard notation: `a → b, R` on a Turing machine and `a, X → YX` on a PDA.

**How it reads.** The reject state has a dotted ring; a missing rule goes there by convention. The current state, the rule just used, and the head's cell or stack top are `ElementHighlight`. An LBA's input is wrapped in `<` and `>`, which the head can't cross. A PDA shows up to 6 branches side by side and 8 cells per stack, then "+ more".

**Honest endings.** A Turing machine that never halts can only be given up on. The run stops at a step limit and says "no answer yet", never "rejected".

<img src="images/machine--linear-bounded-automaton-acceptance-solved.png" alt="LBA" width="640">

---

## Dominoes and Two-Graph Mapping

*Planned (#662).* Pictures for Post Correspondence and for the isomorphism problems. There is no backend code yet.

<table><tr>
<td><img src="images/dmap--post-correspondence-problem-steps.png" alt="PCP, steps" width="420"></td>
<td><img src="images/dmap--graph-isomorphism-solved.png" alt="Graph Isomorphism" width="420"></td>
</tr><tr><td>Dominoes: Post Correspondence, mid-search</td><td>Two-Graph Mapping: Graph Isomorphism</td></tr></table>

**Dominoes (Post Correspondence).** The top and bottom strings are aligned letter by letter, with colored bars showing which tile wrote which letters. Letters where they agree are `Covered`; the leftover one row is ahead by is `ElementHighlight`; dashed slots are owed by the other row; the first disagreement is `Rejected`. Because PCP is undecidable, a search can end "no match within the limit" rather than "no match".

**Two-Graph Mapping (Graph and Subgraph Isomorphism).** The two graphs side by side. A node and its partner share a color and a tag naming the partner. The node being placed and the partner being tried are `ElementHighlight`; candidates ruled out by degree are `Blocked`; an edge whose partner edge exists is `Solution`, one without is `Rejected` with a missing-edge mark where it would have to be. Subgraph Isomorphism draws the host's extra edges dotted.

```
// PCP:          tiles: { top, bottom }[]; certificate: int[] (tile numbers, repeats allowed)
// Isomorphism:  first, second: { nodes, edges }; rule: "isomorphism" | "subgraph"
//               certificate: { from, to }[]
```

<details><summary>More</summary>

<table><tr>
<td><img src="images/dmap--post-correspondence-problem-solved.png" alt="PCP, solved" width="420"><br>Post Correspondence, Solved</td>
<td><img src="images/dmap--subgraph-isomorphism-solved.png" alt="Subgraph Isomorphism" width="420"><br>Subgraph Isomorphism</td>
</tr></table>
</details>

---

## Also planned

- **Certificate pictures (#853):** draw a certificate the user typed on the problem's picture, and show where an invalid one fails. No endpoint exists yet.
- **Removing the list format (#732)** once both frontends read frames.

## Updating this page

The screenshots are taken from `mockups/design.html` at 1,280 px in the light theme. If a mockup changes, rebuild it (`node build.js` in `mockups/`), run the contrast audits in `mockups/contrast/` (both must report no failures), and retake the affected screenshots. When a picture type is implemented in the frontends, replace its screenshots with ones from the real site, and update the payloads here to match the code. The payloads above follow the frames builders in `Interfaces/`; when they change, the endpoint tests in `redux-tests/Endpoints/` change with them, so update this page in the same PR.
