using Common.Caching.Redis;
using Common.Caching.SampleApi.Data;
using Common.Caching.SampleApi.Endpoints;
using Common.Caching.SampleApi.Extras;
using Common.Caching.SampleApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCommonRedisCaching(
    builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379",
    options => options.DefaultExpiration = TimeSpan.FromSeconds(30));

builder.Services.AddSingleton<IProductRepository, InMemoryProductRepository>();
builder.Services.AddSingleton<CacheStatistics>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddHostedService<CacheWarmupWorker>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<CacheExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapProductEndpoints();
app.MapCacheEndpoints();

app.Run();
