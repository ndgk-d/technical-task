using System.ComponentModel;
using Altorney.Api.Middlewares;
using Altorney.Application.Commands.Products.Csv;
using Altorney.Domain.Repositories;
using Altorney.Infrastructure.Repositories;
using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Serilog;

[assembly: ApiController]

namespace Altorney.Api;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File("logs/altorney-.log", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        builder.Host.UseSerilog();

        // Add services to the container.
        builder.Services.AddControllers();
        
        builder.Services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(typeof(UploadProductsCsvCommand).Assembly));

        builder.Services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });
        
        builder.Services.AddExceptionHandler<ExceptionHandler>();
        builder.Services.AddProblemDetails();
        
        builder.Services.AddSingleton<IProductRepository, ProductRepository>();

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        app.UseHttpsRedirection();

        app.UseExceptionHandler();

        app.UseSerilogRequestLogging();
        
        app.MapControllers();

        app.Run();
    }
}