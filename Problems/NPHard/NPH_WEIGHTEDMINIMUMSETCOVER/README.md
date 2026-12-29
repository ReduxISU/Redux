# Weighted Minimum Set Cover (#862)

Minimize the total weight of identified subsets covering the universe. Unit
weights recover Minimum Set Cover. The NPC Set Cover implementation is unchanged.

## Contracts

Instance: `(U,S)`, where `U` is a set and `S` is a parenthesized list of
`(identifier,subset,weight)` triples. Identifiers are unique and case-sensitive;
equal subset contents do not merge distinct identified subsets. Elements repeated
inside a set have set semantics. Every subset must be contained in `U`.

```text
({a,b,c,d},((s1,{a,b,c},5),(s2,{a,b},2),(s3,{c,d},3),(s4,{d},2)))
```

An optimal certificate is `({s2,s3},5)`. Selection order is irrelevant to
verification; solver certificates sort identifiers ordinally. Duplicate selected
identifiers are malformed. Unknown identifiers, missing coverage, and incorrect
objective values are invalid certificates. Malformed instances/certificates use
the existing parse exceptions and structured HTTP 400 responses.

Weights are unsigned ASCII decimal tokens representing nonnegative **signed
Int64** values. Their total must also fit Int64, matching the weighted clique and
knapsack conventions. Checking the total at construction bounds every selection
cost and prevents overflow during otherwise valid searches. Arithmetic remains
checked. Ratios use widened `BigInteger` cross-products, not floating point.
Problem-instance Int64 JSON fields use the existing decimal-string serializer.

Valid infeasible instance: `({a},())`; every solver returns `{}`. This marker
is not a feasible certificate: both verifiers return false. Empty universe:
`({},())`; its optimal empty cover is `({},0)`. Singleton collection:
`({a},((s1,{a},2)))`. Whitespace is permitted between tokens. Scalar names cannot
contain whitespace, control/format characters, commas, or round/brace delimiters.

## Algorithms and verification

| Component | Behavior |
| --- | --- |
| Brute force (default) | Independently enumerates every subcollection; limit 20 subsets; first bit-mask optimum wins ties. |
| Branch and bound | Uncapped explicit-stack exact search, starting from all subsets as a feasible upper bound. Prunes impossible coverage, non-improving costs and a cheapest-covering-subset lower bound. |
| Weighted greedy | Repeatedly minimizes cost per newly covered element; ignores zero gain; input-order ratio ties. Records typed `ChosenSets` steps using the existing recorder. |
| Solution verifier (default) | Checks selection, coverage and objective consistency; accepts suboptimal feasible covers. |
| Optimality verifier | Validates the candidate, then compares its value with a completed branch-and-bound proof; accepts tied optima, including beyond the brute-force limit. |

The exact algorithms take `O((1+m(1+n)) 2^m)` worst-case time and `O(m+n)`
auxiliary space, for `m` subsets and `n` universe elements, with expected
constant-time hashing. Greedy takes `O(1+m(1+n)^2+m log(1+m))` time and `O(m+n)`
auxiliary space, excluding optional recorded frames and input storage.

For feasible nonnegative-weight instances, greedy satisfies
`ALG <= H(d) * OPT`, where `d` is the largest subset size. Charging newly covered
elements the chosen ratio bounds the charge to each optimal subset of size `k`
by its cost times `H(k)`. This includes zero-weight covers; the empty-universe
case has cost zero. Greedy is an approximation and never claims optimality.

Branch and bound uses the **maximum**, over uncovered elements, of the cheapest
remaining subset containing each element as its lower bound. Summing those costs
would be unsound because one subset may cover several elements. All-subsets
initialization keeps this exact solver independent of greedy. Internal node,
pruning, and enumeration counters support reproducible comparisons without
changing result objects or public metadata.

All solvers use the existing timer and `SolveRun` result paths; interrupted
searches return no candidate as a completed answer. Direct optimality verification
has no independent timer because `IVerifier` has none. Endpoint deadlines use the
existing worker process (real cancellation) or in-process backstop (stops waiting,
but the verification continues). Exact solving and optimality verification remain
exponential despite the absence of a branch-and-bound size cap.

## Backend visualization and replacement frontend

No frontend implementation is included. Discovery and NP-hard navigation are
automatic from existing backend metadata; no controller registration is needed.

`WeightedMinimumSetCoverVisualization` reuses `API_SET` (`kind: "set"`,
`SetD3`) and the existing collection-tree DTO. Initial data represents `(U,S)`.
A solved frame appends a third component `(selectedIdentifiers,totalWeight)`:
`(U,S,({s2,s3},5))`. Original `U`/`S` tree IDs remain stable. Weights and totals
are scalar **decimal strings**, preserving values beyond JavaScript's safe-integer
range. Feasible optimal and suboptimal covers both highlight selected subset
triples and their coverage. Invalid/infeasible answers leave the initial tree.
Greedy frames represent partial selections with current cost; a partial frame
does not assert feasibility or optimality. Failed/stopped final steps return the
initial tree. Exact solvers provide initial/final frames without search animation.

The replacement frontend should:

- Render `U` and the identified subset triples, showing each identifier and weight.
- Distinguish partial greedy frames from a completed cover and use existing step
  captions/events and final verdicts where exposed by the API.
- Display the third component's total and selection when present; honor existing
  `Solution`/`Background` colors and stable collection IDs.
- Preserve decimal strings for display and use `BigInt` for any arithmetic.
- Distinguish the `{}` infeasible solver result from `({},0)` and timeout errors;
  highlighting a feasible cover does not certify optimality.
- Provide theme/layout and browser-level visual checks when its renderer exists.

Existing NPC Set Cover payloads, solvers, verifiers, and reductions are preserved.

## Validation

Tests are under `redux-tests/Problems/NPH_WEIGHTEDMINIMUMSETCOVER` and
`redux-tests/Endpoints/WeightedMinimumSetCover_Endpoint_Tests.cs`. They cover
parsing, bounds, ties, infeasibility, empty and zero-weight cases, independent
raw-mask/BigInteger oracle comparisons (fixed seeds 862, 1979 and 603), exact
rational harmonic inequalities, the 20-subset boundary, deep explicit-stack
search, lossless JSON, discovery, endpoints, and visualization. Deadline tests
use the existing `TimingCollection`, including worker cancellation of an
incomplete optimality proof.

The performance-category test reports timings, combinations, nodes, pruned
branches, speedup and greedy/optimal values for fixed-seed instances with varying
universe size, subset count, density and weight range. Timings are observations,
not assertions that pruning always wins; exponential worst cases remain.

Validation on the prepared backend base `5ed6dc4e`:

- Release solution build and its full formatting verification: pass, zero warnings.
- Full non-performance suite: 7,476 backend tests and 13 library tests passed.
- Full performance category: 34 tests passed.
- Five feature deadline tests repeated three additional times: all passed.
- Tracked and new-file whitespace checks: pass; no NPC implementation changes.

One local Release measurement with seed 862 (times include cold/JIT effects):

| Universe / subsets / density / weight range | Brute combinations / ms | B&B nodes / pruned / ms | Speedup | OPT / greedy |
| --- | --- | --- | --- | --- |
| 5 / 12 / 0.25 / 1..3 | 4,096 / 12.251 | 91 / 40 / 2.284 | 5.36x | 2 / 4 |
| 8 / 16 / 0.50 / 1..20 | 65,536 / 235.413 | 82 / 40 / 0.445 | 529.37x | 12 / 13 |
| 10 / 18 / 0.80 / 1..100 | 262,144 / 582.558 | 16 / 8 / 0.144 | 4,042.74x | 3 / 3 |

The initial sandbox run exposed Windows Event Log access errors in existing
worker-fault tests. The complete suite passed outside the sandbox. The existing
precheck family/skip inventories and typed-step replay adapter were extended for
the new problem; no production execution infrastructure was changed.

```powershell
dotnet format Redux.slnx --verify-no-changes
dotnet build Redux.slnx -c Release
dotnet test Redux.slnx -c Release --no-build --no-restore --filter "Category!=Performance"
dotnet test Redux.slnx -c Release --no-build --no-restore --filter "Category=Performance"
dotnet test redux-tests/redux-tests.csproj -c Release --no-build --no-restore --filter "FullyQualifiedName~WeightedMinimumSetCover" --logger "console;verbosity=detailed"
```
