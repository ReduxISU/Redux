using API.Interfaces;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Verifiers;

internal sealed class WeightedMinimumSetCoverOptimalityVerifier : IVerifier<WEIGHTEDMINIMUMSETCOVER> {
    public string verifierName { get; } = "Weighted Minimum Set Cover Optimality Verifier";
    public string verifierDefinition { get; } = "Checks coverage and objective consistency, then compares with a completed exact branch-and-bound search. Accepts all tied optima, rejects suboptimal covers and infeasible-result markers. No subset-count limit. Worst-case O((1+m*(1+n))*2^m + L) time and O(m+n+L) space for m subsets, n universe elements and certificate length L. An incomplete search never proves optimality.";
    public string source { get; } = "Exact weighted set cover optimality verification using branch and bound.";
    public string sourceLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public string certificate { get; } = WeightedMinimumSetCoverSolutionVerifier.CertificateExample;

    public bool verify(WEIGHTEDMINIMUMSETCOVER problem, string certificateText) {
        if (!new WeightedMinimumSetCoverSolutionVerifier().verify(problem, certificateText)) return false;
        long value = WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, certificateText).Value;
        // IVerifier has no cooperative flag. The existing worker/backstop applies
        // request deadlines; direct verification must finish its exact proof.
        string optimum = new WeightedMinimumSetCoverBranchAndBoundSolver().solve(problem);
        if (optimum is SolveRun.TimedOutAnswer or WEIGHTEDMINIMUMSETCOVER.InfeasibleAnswer) return false;
        return WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, optimum).Value == value;
    }
}
