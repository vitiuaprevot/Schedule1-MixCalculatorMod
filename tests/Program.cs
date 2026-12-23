using MixCalculator.Core;

int failed = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
MixSearch Run(IMixRules r, int[] start, int max, int states = 100000, int step = 7)
{ var s = new MixSearch(r, start, max, states); while (!s.Step(step)) { } return s; }

var fake = new Fake(4, 1);
var empty = MixCore.Preview(fake, new[] { 2 }, Array.Empty<int>());
Check("empty mix equals base product", empty.Effects.SequenceEqual(new[] { 2 }) && empty.Cost == 0 && empty.Value == fake.Value(new[] { 2 }));
var ab = MixCore.Preview(fake, new[] { 2 }, new[] { 0, 1 });
Check("ingredients apply in order", ab.Effects.SequenceEqual(fake.Mix(fake.Mix(new[] { 2 }, 0), 1)));
var aa = MixCore.Preview(fake, new[] { 2 }, new[] { 1, 1, 1 });
Check("repeats allowed and cost adds up", Math.Abs(aa.Cost - 3 * fake.Cost(1)) < 0.001f);

bool brute = true, replay = true, limit = true;
for (int seed = 0; seed < 200; seed++)
    for (int max = 1; max <= 4; max++)
    {
        var r = new Fake(4, seed);
        var s = Run(r, new[] { seed % 6 }, max);
        float best = Brute(r, new[] { seed % 6 }, max, 0);
        if (Math.Abs(best - s.Best.Difference) > 0.001f || !s.Complete) brute = false;
        var again = MixCore.Preview(r, new[] { seed % 6 }, s.Best.Ingredients);
        if (!again.Effects.SequenceEqual(s.Best.Effects) || Math.Abs(again.Difference - s.Best.Difference) > 0.001f) replay = false;
        if (s.Best.Ingredients.Length > max) limit = false;
    }
Check("search matches brute force (800 cases)", brute);
Check("best recipe gives the promised result", replay);
Check("search respects the ingredient limit", limit);

var two = Run(new TwoRoutes(), new[] { 0 }, 1);
Check("cheaper of two routes wins", two.Best.Ingredients.SequenceEqual(new[] { 1 }) && two.Best.Cost == 2);
var cut = Run(new Fake(6, 3), new[] { 1 }, 5, states: 2);
Check("reports when mixes were skipped", !cut.Complete);
var none = Run(new Fake(0, 0), new[] { 1 }, 4);
Check("no ingredients does not crash", none.Done && none.Best.Ingredients.Length == 0);
var bad = Run(new Losing(), new[] { 0 }, 3);
Check("keeps the plain product when mixing loses money", bad.Best.Ingredients.Length == 0);

// a higher limit must never do worse than a lower one
var wide = new Wide();
Check("raising the limit never finds less", new MixSearch(wide, new[] { 0 }, 6, 50, 5) is var six && Finish(six).Difference >= Finish(new MixSearch(wide, new[] { 0 }, 4, 50)).Difference);

// orders
Check("reads an order", OrderCard.Parse("Dez\t12\t1500\tcalming,foggy\tspicy") is { Name: "Dez", Amount: 12, Pay: 1500, Wanted: ["calming", "foggy"], Banned: ["spicy"] });
Check("reads one with nothing banned", OrderCard.Parse("Dez\t12\t1500\tcalming\t") is { Banned.Length: 0 });
Check("ignores what it can't read", OrderCard.Parse("") == null && OrderCard.Parse(null) == null && OrderCard.Parse("Dez\tx\t1\tcalming\t") == null && OrderCard.Parse("Dez\t1\t1\t\t") == null);
bool fits = true, shortest = true, cheapest = true, honest = true;
for (int seed = 0; seed < 150; seed++)
{
    var r = new Fake(4, seed); var other = new Fake(4, seed + 1);
    bool Fits(int[] e) => e.Contains(seed % 12) && !e.Contains((seed + 5) % 12);
    var s = new OrderSearch(new[] { new OrderSearch.Start(r, new[] { seed % 6 }, 4, Fits), new OrderSearch.Start(other, new[] { (seed + 1) % 6 }, 4, Fits) });
    while (!s.Step(7)) { }
    var all = Enumerable.Range(0, 2).SelectMany(p => Every(p == 0 ? r : other, new[] { (seed + p) % 6 }, 4).Where(m => Fits(m.Effects)).Select(m => (p, m))).ToList();
    if (s.Found != all.Count > 0) { honest = false; continue; }
    if (!s.Found) continue;
    int least = all.Min(x => x.m.Ingredients.Length);
    fits &= Fits(s.Best!.Effects) && MixCore.Preview(s.Which == 0 ? r : other, new[] { (seed + s.Which) % 6 }, s.Best.Ingredients).Effects.SequenceEqual(s.Best.Effects);
    shortest &= s.Best.Ingredients.Length == least;
    float Price(int p, MixResult m) => m.Cost + (p == 0 ? r : other).Value(new[] { (seed + p) % 6 });
    cheapest &= Math.Abs(Price(s.Which, s.Best) - all.Where(x => x.m.Ingredients.Length == least).Min(x => Price(x.p, x.m))) < 0.001f;
}
Check("an order's mix has what they want and nothing they hate", fits);
Check("with as few ingredients as possible", shortest);
Check("and the cheapest of those", cheapest);
Check("and it only gives up when there's none", honest);

Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
return failed;

static MixResult Finish(MixSearch s) { while (!s.Step(9)) { } return s.Best; }

static IEnumerable<MixResult> Every(IMixRules r, int[] start, int max)
{
    IEnumerable<int[]> mixes = new[] { Array.Empty<int>() };
    for (int n = 0; n <= max; n++)
    {
        foreach (var m in mixes) yield return MixCore.Preview(r, start, m);
        mixes = mixes.SelectMany(m => Enumerable.Range(0, r.IngredientCount).Select(i => m.Append(i).ToArray())).ToList();
    }
}

static float Brute(IMixRules r, int[] e, int left, float cost)
{
    float best = r.Value(e) - cost;
    if (left == 0) return best;
    for (int i = 0; i < r.IngredientCount; i++) best = Math.Max(best, Brute(r, r.Mix(e, i), left - 1, cost + r.Cost(i)));
    return best;
}

// Made-up rules where order matters, so shortcuts in the search get caught.
sealed class Fake : IMixRules
{
    readonly int _seed;
    public Fake(int n, int seed) { IngredientCount = n; _seed = seed; }
    public int IngredientCount { get; }
    public float Cost(int i) => 1 + (i * 7 + _seed) % 5;
    public float Value(int[] e) => 20 + e.Sum(x => (x * 13 + _seed) % 11);
    public int[] Mix(int[] e, int i)
    {
        var o = e.Select(x => (x * 3 + i + _seed) % 5 == 0 ? (x + i + 1) % 12 : x).Distinct().ToList();
        int add = (i * 5 + _seed) % 12;
        if (o.Count < 8 && !o.Contains(add)) o.Add(add);
        return o.ToArray();
    }
}
// The best mix of four goes through a third step that looks like the worst.
sealed class Wide : IMixRules
{
    public int IngredientCount => 3;
    public float Cost(int i) => 1;
    public float Value(int[] e) => e.Length == 5 && e.Skip(1).All(x => x == 9) ? 1000 : 20 - e.Count(x => x == 9);
    public int[] Mix(int[] e, int i) => e.Length >= 6 ? e : e.Append(i == 0 ? 9 : i).ToArray();
}
sealed class TwoRoutes : IMixRules
{
    public int IngredientCount => 2;
    public float Cost(int i) => i == 0 ? 5 : 2;
    public float Value(int[] e) => e.Length * 10;
    public int[] Mix(int[] e, int i) => new[] { 0, 1 };
}
sealed class Losing : IMixRules
{
    public int IngredientCount => 2;
    public float Cost(int i) => 50;
    public float Value(int[] e) => 10 + e.Length;
    public int[] Mix(int[] e, int i) => e.Append(e.Length).ToArray();
}
