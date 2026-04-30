using HackerNewsApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMemoryCache();
builder.Services.AddControllers();

builder.Services.AddHttpClient<IHackerNewsService, HackerNewsService>(client =>
{
    client.DefaultRequestHeaders.Add("User-Agent", "HackerNewsApi/1.0");
    client.Timeout = TimeSpan.FromSeconds(30);
});

var app = builder.Build();

app.UseHttpsRedirection();
app.MapControllers();
app.Run();
