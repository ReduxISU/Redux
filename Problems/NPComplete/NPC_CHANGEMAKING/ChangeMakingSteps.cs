using API.Interfaces.Packing;
using API.Interfaces.Steps;

namespace API.Problems.NPComplete.NPC_CHANGEMAKING;

/// <summary>
/// The steps both Change-Making solvers record, since they fill the same table (in a different order) and follow it back the same
/// way:
/// <list type="bullet">
/// <item>an Update for amount 0, then one per amount worked out, naming the smaller amounts it read and the one it kept;</item>
/// <item>an Update saying whether X is within K coins, and an Accept per coin the trace-back puts in the change;</item>
/// <item>the Done.</item>
/// </list>
/// When X is too large for its table to be drawn (<see cref="ChangeFrames.LongestTable"/>), one Update stands for the whole
/// table, and coins of one value put in one after another are one Accept. With recording off nothing is kept or formatted.
/// </summary>
sealed class ChangeMakingSteps {
    // A caption lists the smaller amounts read only when there are at most this many, and the coins of an answer likewise.
    private const int MostListed = 6;

    private readonly StepRecorder<Change> _rec;
    private readonly RunSteps<ChangeMakingSteps, Change> _steps;
    private readonly List<int> _coins;
    private readonly int _x, _k;
    private readonly bool _table;
    private readonly int[] _counts;
    private readonly int?[] _best;
    private readonly List<int> _path = new();
    private int? _current, _pick;
    private int[] _reads = [];
    // The coin the step is about, by position, or -1.
    private int _coin = -1;
    // Coins of one value put in one after another and not recorded yet (only without a table).
    private int _run;

    public ChangeMakingSteps(StepRecorder<Change> rec, List<int> coins, int x, int k) {
        (_rec, _coins, _x, _k) = (rec, coins, x, k);
        _table = ChangeFrames.DrawsTable(x);
        _counts = rec.Enabled ? new int[coins.Count] : [];
        _best = rec.Enabled && _table ? new int?[x + 1] : [];
        _steps = new(rec,
            partial: s => new Change(s._counts) { Best = [.. s._best], Current = s._current, Reads = s._reads, Pick = s._pick, Path = [.. s._path] },
            focus: s => s._coin < 0 ? [] : [PackingFrames.ItemId(s._coin)]);
    }

    /// <summary>Amount 0, which takes no coins.</summary>
    public void Start(Func<string> why) {
        if (!_table) return;
        if (_rec.Enabled) (_best[0], _current) = (0, 0);
        _steps.Update(this, $"{why()}");
    }

    /// <summary>An amount worked out: the fewest coins that make it (int.MaxValue for none) and the coin it ends with.</summary>
    public void WorkedOut(int amount, int fewest, int last) {
        if (!_table) return;
        if (_rec.Enabled) {
            _best[amount] = fewest == int.MaxValue ? Change.CannotBeMade : fewest;
            _current = amount;
            _reads = _coins.Where(c => c <= amount).Select(c => amount - c).ToArray();
            _pick = fewest == int.MaxValue ? null : amount - last;
            _coin = fewest == int.MaxValue ? -1 : _coins.IndexOf(last);
        }
        _steps.Update(this, $"{Choice(amount, fewest, last)}");
    }

    private string Choice(int amount, int fewest, int last) {
        if (_reads.Length == 0) return $"Amount {amount}: every coin is bigger, so {amount} can't be made.";
        string read = _reads.Length > MostListed
            ? $"it reads the {_reads.Length} amounts one coin below it"
            : string.Join(", ", _reads.Select(r => $"{r} + {amount - r} → {(_best[r] == Change.CannotBeMade ? "can't" : Coins(_best[r]!.Value + 1))}"));
        return fewest == int.MaxValue ? $"Amount {amount}: {read}. None works, so {amount} can't be made."
            : $"Amount {amount}: {read}. Fewest: {Coins(fewest)}, ending with a {last}.";
    }

    /// <summary>The table is finished, having worked out this many amounts: whether X can be made with at most K coins.</summary>
    public void TableDone(int amounts, int fewest) {
        if (_rec.Enabled) (_current, _pick, _reads, _coin) = (_table ? _x : null, null, [], -1);
        if (!_table) _steps.Update(this, $"Work out the fewest coins for {Words.Number(amounts)} amounts up to {Words.Number(_x)}. The table is too long to draw.");
        if (fewest <= _k) {
            _steps.Update(this, $"{Words.Number(_x)} takes {Coins(fewest)}, within K = {Words.Number(_k)}. Follow the table back from {Words.Number(_x)} to find them.");
            return;
        }
        if (_rec.Enabled) _current = null;
        if (fewest == int.MaxValue) _steps.Done(Now(), false, $"{Words.Number(_x)} can't be made from these coins.");
        else _steps.Done(Now(), false, $"Making {Words.Number(_x)} takes at least {Coins(fewest)}, more than K = {Words.Number(_k)}.");
    }

    private Change Now() => new(_counts) { Best = [.. _best], Path = [.. _path] };

    /// <summary>The trace-back is at <paramref name="amount"/>, whose last coin is <paramref name="coin"/>: put it in the change.</summary>
    public void PutIn(int amount, int coin) {
        if (!_rec.CountsSteps) return;
        int left = amount - coin;
        if (_table) {
            if (_rec.Enabled) {
                (_current, _coin) = (amount, _coins.IndexOf(coin));
                _counts[_coin]++;
            }
            _steps.Accept(this, $"At {amount} the table's last coin is a {coin}: put it in. {(left == 0 ? "Nothing is left" : $"{left} left, which takes {Coins(_best[left]!.Value)}")}.");
            if (_rec.Enabled) _path.Add(amount);
            return;
        }
        if (!_rec.Enabled) return;
        int position = _coins.IndexOf(coin);
        if (_run > 0 && position != _coin) FlushRun(amount);
        _coin = position;
        _counts[position]++;
        _run++;
        if (left == 0) FlushRun(0);
    }

    // Records the coins of one value put in one after another, leaving the amount given.
    private void FlushRun(int left) {
        _steps.Accept(this, $"Put in {(_run == 1 ? $"a {Words.Number(_coins[_coin])}" : $"{Words.Number(_run)} coins of {Words.Number(_coins[_coin])}")}. {(left == 0 ? "Nothing is left" : $"{Words.Number(left)} left")}.");
        _run = 0;
    }

    /// <summary>The trace-back has reached 0: the change is the answer.</summary>
    public void Answer() {
        if (!_rec.Enabled) return;
        if (_table) _path.Add(0);
        int used = _counts.Sum();
        _steps.Done(Now(), true, $"{Words.Number(_x)} = {Sum(used)}: {Coins(used)}, within K = {Words.Number(_k)}.");
    }

    // "25 + 7 + 7", largest first; "3 × 25 + 9 × 1" when there are many coins.
    private string Sum(int used) {
        var most = Enumerable.Range(0, _coins.Count).Where(i => _counts[i] > 0).OrderByDescending(i => _coins[i]);
        return string.Join(" + ", used <= MostListed
            ? most.SelectMany(i => Enumerable.Repeat(Words.Number(_coins[i]), _counts[i]))
            : most.Select(i => $"{Words.Number(_counts[i])} × {Words.Number(_coins[i])}"));
    }

    private static string Coins(int n) => $"{Words.Number(n)} {(n == 1 ? "coin" : "coins")}";
}
