using FileProcessor.Bootstrapper;
using FileProcessor.Common;
using FileProcessor.Endpoints;
using FileProcessor.Services;
using FileProcessor.BusinessLogic.Services;
using Lamar;
using Lamar.Microsoft.DependencyInjection;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using LogManager = NLog.LogManager;
using Sentry.Extensibility;
using TransactionProcessing.Shared.EventStore.EventHandling;
using TransactionProcessing.Shared.Extensions;
using TransactionProcessing.Shared.General;
using TransactionProcessing.Shared.Logger;
using TransactionProcessing.Shared.Middleware;
using TransactionProcessing.Shared.Serialisation;
using TransactionProcessing.Shared.DomainDrivenDesign.EventSourcing;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using System;
using System.IO;
using System.Reflection;
using NLog;
using Logger = TransactionProcessing.Shared.Logger.Logger;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using TransactionProcessing.Shared.EventStore.Aggregate;
using TransactionProcessing.Shared.EventStore.SubscriptionWorker;
using System.IO.Abstractions;
using System.Net.Http;
using TransactionProcessing.ApiDefaults;
using TransactionProcessing.CertificateDefaults;
using TransactionProcessing.ConfigurationService;
using TransactionProcessing.UnionResults.AspNetCore;

namespace FileProcessor;

[ExcludeFromCodeCoverage]
public class Program
{
    public static void Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
        builder.Services.AddUnionResults();

        FileInfo assemblyFile = new FileInfo(Assembly.GetExecutingAssembly().Location);
        string assemblyDirectory = assemblyFile.DirectoryName!;
        string contentRoot = Directory.GetCurrentDirectory();
        string nlogConfigPath = Path.Combine(contentRoot, "nlog.config");

        LogManager.Setup(b =>
        {
            b.SetupLogFactory(setup =>
            {
                setup.AddCallSiteHiddenAssembly(typeof(NlogLogger).Assembly);
                setup.AddCallSiteHiddenAssembly(typeof(TransactionProcessing.Shared.Logger.Logger).Assembly);
                setup.AddCallSiteHiddenAssembly(typeof(TenantMiddleware).Assembly);
            });
            b.LoadConfigurationFromFile(nlogConfigPath);
        });

        builder.Host.UseWindowsService();
        builder.Host.UseLamar();
        builder.Logging.AddConsole();
        builder.Logging.AddNLog();
        bool isIntegrationTest = builder.Environment.IsEnvironment("IntegrationTest");
        IReadOnlySet<IConfigurationProvider> trackedProviders = builder.Configuration.TrackConfigurationProviders(configuration => {
            configuration.AddConfigurationService(options => {
                string? configServiceUrl = Environment.GetEnvironmentVariable("CONFIG_SERVICE_URL");
                string baseAddress = string.IsNullOrWhiteSpace(configServiceUrl)
                    ? configuration["ConfigurationHost:BaseAddress"]!
                    : configServiceUrl;
                options.BaseAddress = new Uri(baseAddress);
                options.ServiceId = configuration["ConfigurationHost:ServiceId"]!;
                options.ApiKey = configuration["ConfigurationHost:ApiKey"]!;

                if (isIntegrationTest) {
                    options.HttpClient = new HttpClient(new HttpClientHandler {
                                                                                  ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
                                                                              });
                }
            });

            configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                                                                                    ["HealthMonitoring:Service:Version"] =
                                                                                        Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "0.0.0.0"
                                                                                });

            // Add any other sources you want the endpoint to include here.

        });
        builder.Configuration.AddEnvironmentVariables();

        ConfigurationReader.Initialise((IConfigurationRoot)builder.Configuration);
        builder.Services.AddHostedService<FileProfileDirectoryRefreshService>();

        builder.Host.ConfigureContainer<ServiceRegistry>((context, services) =>
        {
            TypeProvider.LoadDomainEventsTypeDynamically();
            services.IncludeRegistry<MediatorRegistry>();
            services.IncludeRegistry(new DomainEventHandlerRegistry(builder.Configuration));
            services.IncludeRegistry(new RepositoryRegistry(builder.Configuration, builder.Environment));
            services.IncludeRegistry(new MiddlewareRegistry(builder.Configuration, builder.Environment));
            services.IncludeRegistry<FileRegistry>();
            services.IncludeRegistry<MiscRegistry>();
            services.IncludeRegistry(new ClientRegistry(builder.Environment));
            services.IncludeRegistry<SerialiserRegistry>();
        });

        String? urls = builder.Configuration["ASPNETCORE_URLS"] ?? builder.Configuration["urls"];
        if (String.IsNullOrWhiteSpace(urls))
        {
            throw new InvalidOperationException("Configure ASPNETCORE_URLS or urls before starting FileProcessor.");
        }
        CertificateRotationDefaults.EnableUnlessConfigured(builder.Configuration);
        builder.WebHost.ConfigureTransactionProcessingHttps();
        builder.WebHost.ConfigureKestrel(options => {
            options.Limits.MaxRequestBodySize = UploadFileSettings.GetMaximumMultipartRequestSizeBytes();
        });

        if (builder.Configuration.GetSection("SentryConfiguration").Exists() && builder.Environment.IsDevelopment() == false)
        {
            IConfiguration sentryConfiguration = builder.Configuration;
            builder.WebHost.UseSentry(options =>
            {
                options.Dsn = sentryConfiguration["SentryConfiguration:Dsn"];
                options.SendDefaultPii = true;
                options.MaxRequestBodySize = RequestSize.Always;
                options.CaptureBlockingCalls = ConfigurationReader.GetValueOrDefault("SentryConfiguration", "CaptureBlockingCalls", false);
                options.IncludeActivityData = ConfigurationReader.GetValueOrDefault("SentryConfiguration", "IncludeActivityData", false);
                options.Release = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
            });
        }

        WebApplication app = builder.Build();
        StringSerialiser.Initialise(app.Services.GetRequiredService<IStringSerialiser>());

        ConfigurePipeline(app, trackedProviders);
        app.Run();
    }

    private static void ConfigurePipeline(WebApplication app, IReadOnlySet<IConfigurationProvider> trackedProviders)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }

        LogManager.Setup().LoadConfigurationFromFile("NLog.config");
        NLog.Logger logger = LogManager.GetLogger("FileProcessor");
        TransactionProcessing.Shared.Logger.Logger.Initialise(logger, "FileProcessor");
        IConfigurationRoot configuration = (IConfigurationRoot)app.Configuration;
        configuration.LogConfiguration(Logger.LogWarning);
        ConfigurationReader.Initialise(configuration);

        app.UseMiddleware<TenantMiddleware>();
        app.AddRequestResponseLogging();
        app.AddExceptionHandler();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapDomainEventEndpoint();
        app.MapFileEndpoints();
        app.MapFileImportLogEndpoints();
        app.MapFileProfileEndpoints();
        app.MapMigrationEndpoints();
        app.MapConfigurationEndpoint(trackedProviders);

        // Liveness details for every registered health check.
        app.MapHealthChecks("health", new HealthCheckOptions
        {
            Predicate = _ => true,
            ResponseWriter = TransactionProcessing.Shared.HealthChecks.HealthCheckMiddleware.WriteResponse
        });
        // Health-check payload formatted for the Health Checks UI client.
        app.MapHealthChecks("healthui", new HealthCheckOptions
        {
            Predicate = _ => true,
            ResponseWriter = HealthChecks.UI.Client.UIResponseWriter.WriteHealthCheckUIResponse
        });

        IContainer container = (IContainer)app.Services;
        app.PreWarm(container.GetInstance<IFileSystem>(),
                    container.GetInstance<IFileProfileDirectorySynchronizer>(),
                    container.GetInstance<IFileProfileDirectoryRecoveryService>(),
                    app.Configuration,
                    container.GetInstance<IDomainEventHandlerResolver>("Main"),
                    container.GetInstance<Func<string, int, ISubscriptionRepository>>());
        app.UseApiDefaults();
    }
}
