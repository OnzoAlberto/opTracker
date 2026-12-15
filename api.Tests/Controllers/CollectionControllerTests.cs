using Microsoft.AspNetCore.Mvc;
using OpTracker.Api.Controllers;
using OpTracker.Api.Models;
using OpTracker.Api.Persistence;
using OpTracker.Api.Services;
using OpTracker.Api.Tests.Support;
using Xunit;

namespace OpTracker.Api.Tests.Controllers;

public class CollectionControllerTests
{
    private static (CollectionController controller, Db db) Create(TempDir dir, string user = "u1")
    {
        var db = TestConfig.NewDb(dir);
        var auth = new AuthService(TestConfig.Of(), new StubHttpClientFactory(new StubHandler(_ => new HttpResponseMessage())));
        var controller = new CollectionController(db, auth).WithUser(new Identity(user, null, true));
        return (controller, db);
    }

    [Fact]
    public void SetQty_stores_the_quantity_for_the_current_user()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);

        var result = controller.SetQty("OP01-001", new QtyBody(3));

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(3, db.User("u1", false).Collection()["OP01-001"]);
    }

    [Fact]
    public void Get_returns_only_the_current_users_collection()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir, "u1");
        db.User("u2", false).SetQty("OTHER", 5);
        controller.SetQty("MINE", new QtyBody(1));

        var ok = Assert.IsType<OkObjectResult>(controller.Get());

        var data = Assert.IsType<Dictionary<string, int>>(ok.Value);
        Assert.Equal(new[] { "MINE" }, data.Keys.ToArray());
    }

    [Theory]
    [InlineData("bad id", 1)]
    [InlineData("../x", 1)]
    [InlineData("OP01-001", -1)]
    [InlineData("OP01-001", 10_000)]
    public void SetQty_rejects_invalid_input_with_400(string imageId, int qty)
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);

        var result = controller.SetQty(imageId, new QtyBody(qty));

        Assert.Equal(400, result.StatusOf());
        Assert.Empty(db.User("u1", false).Collection());
    }

    [Fact]
    public void Import_replaces_the_whole_collection()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);
        controller.SetQty("OLD", new QtyBody(1));

        var result = controller.Import(new() { ["NEW"] = 2 });

        Assert.IsType<NoContentResult>(result);
        Assert.Equal(new Dictionary<string, int> { ["NEW"] = 2 }, db.User("u1", false).Collection());
    }

    [Fact]
    public void Import_rejects_invalid_entries_and_keeps_the_existing_data()
    {
        using var dir = new TempDir();
        var (controller, db) = Create(dir);
        controller.SetQty("KEEP", new QtyBody(1));

        var result = controller.Import(new() { ["bad id"] = 2 });

        Assert.Equal(400, result.StatusOf());
        Assert.Equal(1, db.User("u1", false).Collection()["KEEP"]);
    }
}
