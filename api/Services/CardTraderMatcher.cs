using System.Text.RegularExpressions;

namespace OpTracker.Api.Services;

/// <summary>una versione del catalogo (id immagine, nome del set e prezzo stimato dell'API)</summary>
public record CatalogVersion(string Id, string? SetName, double? Price);

/// <summary>un blueprint di CardTrader (id, nome dell'espansione e miglior prezzo inglese)</summary>
public record Blueprint(int Id, string Expansion, double? Price);

/// <summary>abbinamento versione → blueprint; How dice come è stato trovato (set, price, order, near)</summary>
public record Assignment(string ImageId, int BlueprintId, double? Price, string How);

/// <summary>abbinamenti trovati e anomalie da segnalare (mai prezzi indovinati)</summary>
public record MatchResult(List<Assignment> Assigned, List<string> Issues);

/// <summary>
/// abbina le versioni alternative di UN codice carta ai blueprint di CardTrader.
/// Prima per espansione (stesso set e stesso numero di versioni), poi per fascia di prezzo, infine per vicinanza di prezzo;
/// quello che resta non si abbina e viene segnalato: meglio nessun prezzo di uno sbagliato.
/// </summary>
public static class CardTraderMatcher
{
    /// <summary>rapporto massimo tra prezzo CardTrader e prezzo stimato perché un abbinamento non sia sospetto</summary>
    public const double SuspectRatio = 6;
    const double NearRatio = 3;
    const double SimilarSet = 0.75;

    static readonly Regex Prefix = new(@"^\s*[a-z]{1,4}-?\d{1,2}\s*[:\-–]\s*", RegexOptions.IgnoreCase);
    static readonly HashSet<string> Stop = new() { "the", "of", "a", "and", "pack", "booster", "set", "one", "piece", "card", "cards", "game", "tcg", "vol" };

    /// <summary>parole che contano del nome di un set o di un'espansione ("OP-04: Kingdoms of Intrigue" → kingdom, intrigue)</summary>
    public static HashSet<string> Tokens(string? name) =>
        Regex.Split(Prefix.Replace(name ?? "", "").ToLowerInvariant(), @"[^a-z0-9]+")
            .Where(t => t.Length > 0 && !Stop.Contains(t))
            .Select(t => t.Length > 3 && t.EndsWith('s') ? t[..^1] : t)
            .ToHashSet();

    /// <summary>quanto due nomi di set si somigliano (0–1)</summary>
    public static double Similarity(string? a, string? b)
    {
        var x = Tokens(a);
        var y = Tokens(b);
        return x.Count == 0 || y.Count == 0 ? 0 : (double)x.Intersect(y).Count() / Math.Min(x.Count, y.Count);
    }

    static int Num(string id) => int.TryParse(Regex.Match(id, @"(\d+)$").Value, out var n) ? n : 0;

    public static MatchResult Match(IReadOnlyList<CatalogVersion> catalog, IReadOnlyList<Blueprint> blueprints, bool bySet)
    {
        var assigned = new List<Assignment>();
        var issues = new List<string>();
        var cLeft = catalog.ToList();
        var bLeft = blueprints.ToList();

        // 1) stesso set: le versioni di un'espansione si abbinano ai blueprint della stessa espansione
        if (bySet)
            foreach (var g in blueprints.GroupBy(b => b.Expansion).ToList())
            {
                var cands = cLeft.GroupBy(c => c.SetName ?? "").Select(cg => (cg, sim: Similarity(cg.Key, g.Key))).Where(x => x.sim >= SimilarSet).OrderByDescending(x => x.sim).ToList();
                if (cands.Count == 0 || (cands.Count > 1 && cands[0].sim == cands[1].sim)) continue;
                var cs = cands[0].cg.ToList();
                var bs = g.ToList();
                if (cs.Count != bs.Count) continue;
                Pair(cs, bs, "set", assigned, issues);
                cLeft.RemoveAll(cs.Contains);
                bLeft.RemoveAll(bs.Contains);
            }

        if (cLeft.Count == 0 || bLeft.Count == 0)
        {
            if (cLeft.Count + bLeft.Count > 0) issues.Add($"{cLeft.Count} versioni del catalogo e {bLeft.Count} blueprint senza abbinamento");
            return new(assigned, issues);
        }

        // 2) stesso numero: per fascia di prezzo
        if (cLeft.Count == bLeft.Count)
        {
            Pair(cLeft, bLeft, "price", assigned, issues);
            return new(assigned, issues);
        }

        // 3) numeri diversi: solo coppie dal prezzo vicino (uno a uno); il resto si segnala
        var cand = (from c in cLeft where c.Price > 0 from b in bLeft where b.Price > 0
                    select (c, b, d: Math.Abs(Math.Log(b.Price!.Value / (c.Price!.Value * 0.9))))).Where(x => x.d <= Math.Log(NearRatio)).OrderBy(x => x.d).ToList();
        foreach (var (c, b, _) in cand)
        {
            if (!cLeft.Contains(c) || !bLeft.Contains(b)) continue;
            assigned.Add(new(c.Id, b.Id, b.Price, "near"));
            cLeft.Remove(c);
            bLeft.Remove(b);
        }
        if (cLeft.Count + bLeft.Count > 0) issues.Add($"{cLeft.Count} versioni del catalogo e {bLeft.Count} blueprint senza abbinamento");
        return new(assigned, issues);
    }

    static void Pair(List<CatalogVersion> cs, List<Blueprint> bs, string how, List<Assignment> assigned, List<string> issues)
    {
        var known = cs.All(c => c.Price > 0) && bs.All(b => b.Price != null);
        var co = known ? cs.OrderBy(c => c.Price).ThenBy(c => Num(c.Id)).ToList() : cs.OrderBy(c => Num(c.Id)).ToList();
        var bo = known ? bs.OrderBy(b => b.Price).ThenBy(b => b.Id).ToList() : bs.OrderBy(b => b.Id).ToList();
        for (var i = 0; i < co.Count; i++)
        {
            assigned.Add(new(co[i].Id, bo[i].Id, bo[i].Price, how));
            if (bo[i].Price > 0 && co[i].Price > 0)
            {
                var ratio = bo[i].Price!.Value / co[i].Price!.Value;
                if (ratio > SuspectRatio || ratio < 1 / SuspectRatio) issues.Add($"{co[i].Id}: prezzo sospetto ({bo[i].Price:0.##} contro {co[i].Price:0.##} stimato)");
            }
        }
    }
}
