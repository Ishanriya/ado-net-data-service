using AdoNetDataService.Data;
using AdoNetDataService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AdoNetDataService.Api.ApiExceptionHandler>();
builder.Services.AddMemoryCache();
builder.Services.Configure<CacheOptions>(builder.Configuration.GetSection("Cache"));
builder.Services.AddSingleton<ProductCache>();
builder.Services.AddScoped<ProductRepository>();

var app = builder.Build();
app.UseExceptionHandler();
app.MapControllers();

app.Run();
