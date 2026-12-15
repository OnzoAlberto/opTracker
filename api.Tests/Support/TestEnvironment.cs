using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using OpTracker.Api.Persistence;

namespace OpTracker.Api.Tests.Support;

/// <summary>cartella temporanea eliminata a fine test</summary>
public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "optracker-tests-" + Guid.NewGuid().ToString("N"));

    public TempDir() => Directory.CreateDirectory(Path);

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch { /* best effort */ }
    }
}

/// <summary>ambiente di hosting minimo: il Db legge e scrive in {ContentRootPath}/data</summary>
public sealed class FakeHostEnvironment : IWebHostEnvironment
{
    public FakeHostEnvironment(string contentRoot) => ContentRootPath = contentRoot;

    public string ApplicationName { get; set; } = "OpTracker.Api.Tests";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public string ContentRootPath { get; set; }
    public string EnvironmentName { get; set; } = "Test";
    public string WebRootPath { get; set; } = "";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}

public static class TestConfig
{
    public static IConfiguration Of(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    public static Db NewDb(TempDir dir, params (string Key, string? Value)[] values) =>
        new(new FakeHostEnvironment(dir.Path), Of(values));
}
