using FileProcessor.Testing;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Imposter.Abstractions;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FileProcessor.BusinessLogic.Managers;
using FileProcessor.Bootstrapper;
using FileProcessor.Common;
using Xunit;

namespace FileProcessor.BusinessLogic.Tests
{
    using Lamar;
    using Microsoft.Extensions.DependencyInjection;
    using Services;
    using TransactionProcessing.Shared.DomainDrivenDesign.EventSourcing;
    using TransactionProcessing.Shared.EventStore.Aggregate;
    using TransactionProcessing.Shared.General;

    public class MediatorTests
    {
        private List<IBaseRequest> Requests = new List<IBaseRequest>();

        public MediatorTests()
        {
            this.Requests.Add(TestData.UploadFileCommand);
            this.Requests.Add(TestData.ProcessUploadedFileCommand);
            this.Requests.Add(TestData.ProcessTransactionForFileLineCommand);
            this.Requests.Add(TestData.GetFileQuery);
            this.Requests.Add(TestData.GetImportLogsQuery);
            this.Requests.Add(TestData.GetImportLogQuery);
        }

        [Fact]
        public async Task Mediator_Send_RequestHandled()
        {
            IWebHostEnvironmentImposter hostingEnvironment = new IWebHostEnvironmentImposter();
            hostingEnvironment.EnvironmentName.Getter().Returns("Development");
            hostingEnvironment.ContentRootPath.Getter().Returns("/home");
            hostingEnvironment.ApplicationName.Getter().Returns("Test Application");

            ServiceRegistry services = new ServiceRegistry();
            IConfigurationRoot configuration = this.SetupMemoryConfiguration();
            ConfigurationReader.Initialise(configuration);

            this.AddTestRegistrations(services, hostingEnvironment.Instance(), configuration);
            TypeProvider.LoadDomainEventsTypeDynamically();
            services.IncludeRegistry<MediatorRegistry>();
            services.IncludeRegistry(new DomainEventHandlerRegistry(configuration));
            services.IncludeRegistry(new RepositoryRegistry(configuration, hostingEnvironment.Instance()));
            services.IncludeRegistry(new MiddlewareRegistry(configuration,hostingEnvironment.Instance()));
            services.IncludeRegistry<FileRegistry>();
            services.IncludeRegistry<MiscRegistry>();
            services.IncludeRegistry(new ClientRegistry(hostingEnvironment.Instance()));
            services.IncludeRegistry<SerialiserRegistry>();

            using Container container = new Container(services);

            List<String> errors = new List<String>();
            IMediator mediator = container.GetService<IMediator>();
            foreach (IBaseRequest baseRequest in this.Requests)
            {
                try
                {
                    await mediator.Send(baseRequest);
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }
            }

            if (errors.Any() == true)
            {
                String errorMessage = String.Join(Environment.NewLine, errors);
                throw new Exception(errorMessage);
            }
        }

        private IConfigurationRoot SetupMemoryConfiguration()
        {
            IConfigurationBuilder builder = new ConfigurationBuilder();

            //configuration.Add("ConnectionStrings:HealthCheck", "HeathCheckConnString");
            //configuration.Add("SecurityConfiguration:Authority", "https://127.0.0.1");
            //configuration.Add("EventStoreSettings:ConnectionString", "https://127.0.0.1:2113");
            //configuration.Add("EventStoreSettings:ConnectionName", "UnitTestConnection");
            //configuration.Add("EventStoreSettings:UserName", "admin");
            //configuration.Add("EventStoreSettings:Password", "changeit");
            //configuration.Add("AppSettings:UseConnectionStringConfig", "false");
            //configuration.Add("AppSettings:SecurityService", "http://127.0.0.1");
            //configuration.Add("AppSettings:MessagingServiceApi", "http://127.0.0.1");
            //configuration.Add("AppSettings:TransactionProcessorApi", "http://127.0.0.1");
            //configuration.Add("AppSettings:DatabaseEngine", "SqlServer");
            //configuration.Add("AppSettings:EmailProxy", "UnitTest");
            //configuration.Add("AppSettings:SMSProxy", "UnitTest");

            builder.AddInMemoryCollection(TestData.DefaultAppSettings);

            return builder.Build();
        }

        private void AddTestRegistrations(ServiceRegistry services,
                                          IWebHostEnvironment hostingEnvironment,
                                          IConfiguration configuration)
        {
            services.AddLogging();
            DiagnosticListener diagnosticSource = new DiagnosticListener(hostingEnvironment.ApplicationName);
            services.AddSingleton<DiagnosticSource>(diagnosticSource);
            services.AddSingleton<DiagnosticListener>(diagnosticSource);
            services.AddSingleton<IWebHostEnvironment>(hostingEnvironment);
            services.AddSingleton<IHostEnvironment>(hostingEnvironment);
            services.AddSingleton<IConfiguration>(configuration);

            services.OverrideServices(s => {
                s.AddSingleton<IFileProcessorDomainService, DummyFileProcessorDomainService>();
                s.AddSingleton<IFileProcessorManager, DummyFileProcessorManager>();
            });
        }
    }

    public record TestAggregate : Aggregate
    {
        public override void PlayEvent(IDomainEvent domainEvent)
        {

        }

        protected override Object GetMetadata()
        {
            return new Object();
        }
    }
}
