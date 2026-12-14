using OpTracker.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5080");
builder.Services.AddOpTracker(builder.Configuration, builder.WebHost);

var app = builder.Build();
app.UseOpTracker();
app.MapControllers();
app.Run();
