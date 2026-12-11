using System;
using System.Linq;
using System.Reflection;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using MqttService;
using MqttService.Abstraction;

using RaceServer;
using RaceServer.Abstraction;
using RaceServer.Models;

using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Host
    .ConfigureServices((context, services) =>
    {
        var configurationRoot = context.Configuration;
        services.Configure<RobotMapping>(configurationRoot.GetSection(nameof(RobotMapping)));
    });

builder.Services
    .AddHostedService<MqttBackgroundService>()
    .AddSingleton<IMqttService, MappingService>();

builder.Services.AddOpenApi();
builder.Services.AddCors();

var app = builder.Build();

app.UsePathBase("/inputserver");

// if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Add CORS to support Single Page Apps (SPAs)
app.UseCors(b => b.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin());

app.UseHttpsRedirection();

// Angular client (ClientApp, built into wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

static Info Info()
{
    var ass     = Assembly.GetExecutingAssembly();
    var assName = ass.GetName();

    return new Info()
    {
        Version   = ass.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion!,
        Copyright = ass.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright!,
        Name      = assName.Name!,
        FullName  = assName.FullName,
    };
}

const string InfoTag    = "Info";
const string MappingTag = "Mapping";
const string DeviceTag  = "Device";

app.MapGet("/api/info",           () => Info()).WithTags(InfoTag);
app.MapGet("/api/info/version",   () => Info().Version.ToString()).WithTags(InfoTag);
app.MapGet("/api/info/name",      () => Info().Name).WithTags(InfoTag);
app.MapGet("/api/info/fullname",  () => Info().FullName).WithTags(InfoTag);
app.MapGet("/api/info/copyright", () => Info().Copyright).WithTags(InfoTag);

app.MapGet("/api/mapping", (IMqttService service) => ((IMappingService)service).GetMapping().Select(x => new MappingEntry(x.from, x.to))).WithTags(MappingTag);
app.MapDelete("/api/mapping/{from}", (string from, IMqttService service) => ((IMappingService)service).RemoveMapping(from)).WithTags(MappingTag);
app.MapPut("/api/mapping/{from}", (string from, string to, IMqttService service) =>
{
    from = from.Trim();
    to   = to.Trim();
    if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to))
    {
        return Results.BadRequest("'from' and 'to' must not be empty");
    }

    if (string.Equals(from, to, StringComparison.Ordinal))
    {
        return Results.BadRequest("a device cannot be mapped to itself");
    }

    ((IMappingService)service).UpdateMapping(from, to);
    return Results.Ok();
}).WithTags(MappingTag);
app.MapPost("/api/mapping/reset", (IMqttService service) => ((IMappingService)service).ResetMapping()).WithTags(MappingTag);

app.MapGet("/api/devices", (IMqttService service) => ((IMappingService)service).GetDevices()).WithTags(DeviceTag);

await app.RunAsync();