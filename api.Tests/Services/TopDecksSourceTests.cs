using OpTracker.Api.Services;
using Xunit;

namespace OpTracker.Api.Tests.Services;

public class TopDecksSourceTests
{
    // leader + 12×4 + 2 = 51 carte
    private const string Deck = "1nOP08-058a4nOP08-001a4nOP08-002a4nOP08-003a4nOP08-004a4nOP08-005a4nOP08-006a4nOP08-007a4nOP08-008a4nOP08-009a4nOP08-010a4nOP08-011a4nOP08-012a2nOP08-013a";
    private const string Short = "1nOP08-058a4nOP08-001a";

    private static string Row(string deck, string date, string author, string place, string tournament) =>
        $"<tr><td>{deck}</td><td><a href=\"/x?dn=1\"><img alt=\"\"></a></td><td>Purple</td><td>op8pudding</td><td>PY Pudding</td><td>{date}</td><td>USA</td><td>{author}</td><td>{place}</td><td>{tournament}</td><td>Host</td></tr>";

    private const string Head =
        "<table><thead><tr><th>Deck Composition</th><th>Details</th><th>Deck Color</th><th>Deck Profile</th><th>Deck Name</th><th>Date</th><th>Country</th><th>Author</th><th>Placement</th><th>Tournament</th><th>Host</th></tr></thead><tbody>";

    private static List<ExternalDeck> Parse(params string[] rows) => TopDecksSource.ParsePage(Head + string.Concat(rows) + "</tbody></table>");

    [Fact]
    public void ParsePage_reads_leader_cards_player_place_and_date_of_a_big_event()
    {
        var d = Assert.Single(Parse(Row(Deck, "10/24/2026", "MerryTCG", "1st (5-0)", "Regional")));
        Assert.Equal("OP08-058", d.Leader);
        Assert.Equal("MerryTCG", d.Player);
        Assert.Equal(1, d.Place);
        Assert.Equal("2026-10-24", d.Date);
        Assert.Equal(51, d.Cards.Values.Sum());
        Assert.Equal(4, d.Cards["OP08-001"]);
    }

    [Fact]
    public void ParsePage_skips_small_events_missing_author_unclear_placement_and_incomplete_lists()
    {
        var res = Parse(
            Row(Deck, "10/24/2026", "A", "1st", "StoreCS"),
            Row(Deck, "10/24/2026", "B", "1st", "SB"),
            Row(Deck, "10/24/2026", "", "1st", "Regional"),
            Row(Deck, "10/24/2026", "C", "NA(5-1)", "Regional"),
            Row(Short, "10/24/2026", "D", "1st", "Regional"),
            Row(Deck, "10/25/2026", "E", "T8 (6-1)", "FS"));
        var d = Assert.Single(res);
        Assert.Equal("E", d.Player);
        Assert.Equal(8, d.Place);
    }

    [Fact]
    public void ParsePage_finds_the_columns_from_the_header_even_if_reordered()
    {
        var html = "<table><tr><th>Placement</th><th>Author</th><th>Tournament</th><th>Date</th><th>Deck Composition</th></tr>"
                   + $"<tr><td>2nd</td><td>Zed</td><td>Treasure Cup</td><td>11/02/2026</td><td>{Deck}</td></tr></table>";
        var d = Assert.Single(TopDecksSource.ParsePage(html));
        Assert.Equal("Zed", d.Player);
        Assert.Equal(2, d.Place);
        Assert.Equal("2026-11-02", d.Date);
    }

    [Fact]
    public void ParsePage_returns_nothing_for_a_page_without_a_table()
    {
        Assert.Empty(TopDecksSource.ParsePage("<html><body>nothing</body></html>"));
    }

    [Fact]
    public void FindLinks_picks_only_english_pages_of_the_set()
    {
        var html = "<a href=\"https://onepiecetopdecks.com/deck-list/english-eb05op18-deck-list-heroines/\">1</a>"
                   + "<a href=\"https://onepiecetopdecks.com/deck-list/japan-eb05op18-deck-list-heroines/\">2</a>"
                   + "<a href=\"https://onepiecetopdecks.com/deck-list/english-op17-deck-list-warriors/\">3</a>"
                   + "<a href=\"https://onepiecetopdecks.com/deck-list/english-op15-eb04-deck-list-kami/\">4</a>"
                   + "<a href=\"https://onepiecetopdecks.com/deck-list/english-op18-deck-list-heroines/\">5</a>"
                   + "<a href=\"https://onepiecetopdecks.com/deck-list/english-op180-weird/\">6</a>";
        Assert.Equal(new[] { "https://onepiecetopdecks.com/deck-list/english-eb05op18-deck-list-heroines/", "https://onepiecetopdecks.com/deck-list/english-op18-deck-list-heroines/" }, TopDecksSource.FindLinks(html, "OP18").ToArray());
        Assert.Equal(new[] { "https://onepiecetopdecks.com/deck-list/english-op17-deck-list-warriors/" }, TopDecksSource.FindLinks(html, "OP17").ToArray());
    }
}
