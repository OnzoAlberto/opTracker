using System.Text.Json;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Services;

/// <summary>sincronizzazione completa con un CardTrader finto, su carte reali con versioni in espansioni diverse</summary>
public class CardTraderSyncTests
{
    private static string Offer(int cents, string lang = "en") =>
        $"{{\"price\":{{\"currency\":\"EUR\",\"cents\":{cents}}},\"properties_hash\":{{\"condition\":\"Near Mint\",\"onepiece_language\":\"{lang}\"}}}}";

    private static async Task<Db> Run(TempDir dir, CardRow[] catalog, (int id, string name, string code, (int id, string name, string version, int[] cents, string lang)[] bps)[] expansions)
    {
        var db = TestConfig.NewDb(dir);
        db.Merge(catalog);
        var handler = new StubHandler(req =>
        {
            var path = req.RequestUri!.AbsolutePath;
            var q = req.RequestUri.Query;
            if (path.EndsWith("/games")) return StubHandler.Json("{\"array\":[{\"id\":1,\"name\":\"onepiece\",\"display_name\":\"One Piece Card Game\"}]}");
            if (path.EndsWith("/expansions")) return StubHandler.Json("[" + string.Join(",", expansions.Select(e => $"{{\"id\":{e.id},\"game_id\":1,\"name\":\"{e.name}\",\"code\":\"{e.code}\"}}")) + "]");
            var ex = expansions.Single(e => q.Contains("expansion_id=" + e.id));
            if (path.EndsWith("/blueprints/export"))
                return StubHandler.Json("[" + string.Join(",", ex.bps.Select(b => $"{{\"id\":{b.id},\"name\":\"{b.name}\",\"version\":\"{b.version}\"}}")) + "]");
            return StubHandler.Json("{" + string.Join(",", ex.bps.Select(b => $"\"{b.id}\":[" + string.Join(",", b.cents.Select(c => Offer(c, b.lang))) + "]")) + "}");
        });
        var svc = new CardTraderService(db, new StubHttpClientFactory(handler), TestConfig.Of(("CardTrader:Token", "t")));
        await svc.SyncAsync();
        return db;
    }

    private static CardRow C(string code, string id, string set, string price) => new() { CardSetId = code, CardImageId = id, SetName = set, MarketPrice = price, CardName = "x", Rarity = "SR" };

    [Fact]
    public async Task Op02_004_every_version_gets_its_own_english_price()
    {
        using var dir = new TempDir();
        var db = await Run(dir,
            new[]
            {
                C("OP02-004", "OP02-004", "Paramount War", "0.49"), C("OP02-004", "OP02-004_p1", "Paramount War", "9.75"),
                C("OP02-004", "OP02-004_p2", "Kingdoms of Intrigue", "108.21"), C("OP02-004", "OP02-004_p4", "Premium Booster -The Best-", "5.74"),
                C("OP02-004", "OP02-004_r1", "Premium Booster -The Best-", "0.4"), C("OP02-004", "OP02-004_pm1", "One Piece Promotion Cards", "30"),
            },
            new[]
            {
                (1, "OP-02: Paramount War", "op02", new[] { (101, "Edward.Newgate (OP02-004)", "Super Rare", new[] { 12 }, "en"), (102, "Edward.Newgate (OP02-004a)", "Alternate Art", new[] { 511 }, "en") }),
                (2, "OP-04: Kingdoms of Intrigue", "op04", new[] { (201, "Edward.Newgate (OP02-004a)", "Alternate Art", new[] { 4558 }, "en") }),
                (3, "PRB-01: The Best - Premium Booster", "prb01", new[] { (301, "Edward.Newgate (OP02-004a)", "Alternate Art", new[] { 410 }, "en"), (302, "Edward.Newgate (OP02-004)", "Reprint | missing pen symbol next to the artist name", new[] { 11 }, "en") }),
                (4, "One Piece Promos", "promo", new[] { (401, "Edward.Newgate (OP02-004)", "Promotion Pack EX Vol.1", new[] { 3040 }, "en") }),
            });

        var report = JsonDocument.Parse(db.LoadShared(CardTraderService.AuditKey)!).RootElement;
        Assert.True(report.TryGetProperty("issues", out _));
        var p = db.Prices().Prices;
        Assert.Equal(0.12, p["OP02-004"]);
        Assert.Equal(5.11, p["OP02-004_p1"]);
        Assert.Equal(45.58, p["OP02-004_p2"]);
        Assert.Equal(4.10, p["OP02-004_p4"]);
        Assert.Equal(0.11, p["OP02-004_r1"]);
        Assert.Equal(30.40, p["OP02-004_pm1"]);
    }

    [Fact]
    public async Task Japanese_only_offers_give_no_price_and_a_reprint_in_another_set_is_still_found()
    {
        using var dir = new TempDir();
        var db = await Run(dir,
            new[]
            {
                C("OP09-118", "OP09-118", "Emperors in the New World", "18.06"), C("OP09-118", "OP09-118_p1", "Emperors in the New World", "43.25"),
                C("OP09-118", "OP09-118_p2", "Emperors in the New World", "5500"), C("OP09-118", "OP09-118_p3", "Carrying On His Will", "125.27"),
            },
            new[]
            {
                (1, "OP-09: Emperors in the New World", "op09", new[]
                {
                    (101, "Gol.D.Roger (OP09-118)", "Secret Rare", new[] { 208 }, "jp"),
                    (102, "Gol.D.Roger (OP09-118a)", "Alternate Art", new[] { 1827 }, "en"),
                    (103, "Gol.D.Roger (OP09-118a)", "Gold Manga Panel Alternate Art", new[] { 650064 }, "en"),
                }),
                (2, "OP-13: Carrying On His Will", "op13", new[] { (201, "Gol.D.Roger (OP09-118w)", "WANTED | Alternate Art", new[] { 9264 }, "en") }),
            });

        var p = db.Prices().Prices;
        Assert.False(p.ContainsKey("OP09-118"));      // solo offerte giapponesi: niente prezzo
        Assert.Equal(18.27, p["OP09-118_p1"]);
        Assert.Equal(6500.64, p["OP09-118_p2"]);
        Assert.Equal(92.64, p["OP09-118_p3"]);
    }
}
