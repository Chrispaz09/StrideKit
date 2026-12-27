using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrideKit.Api;
using StrideKit.Api.ExceptionHandlers;
using StrideKit.Api.Services.Auth;
using StrideKit.Application.Implementations.Services;
using StrideKit.Application.Interfaces.Repositories;
using StrideKit.Application.Interfaces.Services;
using StrideKit.Application.Interfaces.Services.Auth;
using StrideKit.Infrastructure.Identity.Entities;
using StrideKit.Infrastructure.Identity.Services;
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

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.SignIn.RequireConfirmedEmail = false;
    options.User.RequireUniqueEmail = false;
})
.AddEntityFrameworkStores<StrideKitDbContext>();

builder.Services.AddAuthorization();

builder.Services.AddScoped<IShoeRepository, ShoeRepository>();
builder.Services.AddScoped<IShoeService, ShoeService>();
builder.Services.AddScoped<IRunRepository, RunRepository>();
builder.Services.AddScoped<IRunService, RunService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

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

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
