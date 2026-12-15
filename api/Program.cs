using OpTracker.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
// in hosting (Render, Docker…) la porta arriva da PORT; in locale resta localhost:5080
var port = Environment.GetEnvironmentVariable("PORT");
builder.WebHost.UseUrls(string.IsNullOrEmpty(port) ? "http://localhost:5080" : $"http://0.0.0.0:{port}");
builder.Services.AddOpTracker(builder.Configuration, builder.WebHost);

var app = builder.Build();
app.UseOpTracker();
app.UseFrontend();
app.MapControllers();
app.MapFrontendFallback();
app.Run();
