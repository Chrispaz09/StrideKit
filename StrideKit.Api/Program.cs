using Microsoft.EntityFrameworkCore;
using StrideKit.Api.ExceptionHandlers;
using StrideKit.Application.Implementations.Services;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Application.Interfaces.Services;
using StrideKit.Infrastructure.Persistence;
using StrideKit.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddProblemDetails();

//Gloval Exception Handler
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
});

builder.Services.AddDbContext<StrideKitDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("StrideKitDb")));

builder.Services.AddScoped<IShoeRepository, ShoeRepository>();
builder.Services.AddScoped<IShoeService, ShoeService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
        options.SwaggerEndpoint("/openapi/v1.json", "StrideKit API v1"));
}


app.UseExceptionHandler();
app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
