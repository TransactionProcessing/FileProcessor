using DotNet.Testcontainers.Builders;
using KurrentDB.Client;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace FileProcessor.IntegrationTests.Common
{
    using Client;
    using Microsoft.Data.SqlClient;
    using SecurityService.Client;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using TestHosts.Clients;
    using TransactionProcessing.Shared.IntegrationTesting;
    using TransactionProcessing.Shared.IntegrationTesting.TestContainers;
    using TransactionProcessing.Shared.Serialisation;
    using TransactionProcessing.UnionResults;
    using TransactionProcessor.Client;

    public class DockerHelper : global::TransactionProcessing.Shared.IntegrationTesting.Docker.NewDockerHelper{
        #region Fields
        
        public HttpClient TestHostHttpClient;

        /// <summary>
        /// The security service client
        /// </summary>
        public ISecurityServiceClient SecurityServiceClient;

        /// <summary>
        /// The file processor client
        /// </summary>
        public IFileProcessorClient FileProcessorClient;

        public ITransactionProcessorClient TransactionProcessorClient;

        private readonly TestingContext TestingContext;

        public KurrentDBProjectionManagementClient ProjectionManagementClient;

        public IAgencyBankingClient AgencyBankingClient;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="DockerHelper" /> class.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="testingContext">The testing context.</param>
        public DockerHelper(){
            this.TestingContext = new TestingContext();
            StringSerialiser.Initialise((IStringSerialiser)new SystemTextJsonSerializer(SystemTextJsonSerializer.GetDefaultJsonSerializerOptions()));
        }

        #endregion

        #region Methods

        //public override Dictionary<String, String> GetAdditionalVariables(ContainerType containerType) {
        //    Dictionary<String, String> variables = base.GetAdditionalVariables(containerType);
        //    if (containerType == ContainerType.CallbackHandler) {
        //        variables["ASPNETCORE_ENVIRONMENT"] = "IntegrationTest";
        //    }

        //    variables["CONFIG_SERVICE_URL"] = $"https://{this.ConfigServiceContainerName}:{DockerPorts.ConfigServiceDockerPort}";

        //    return variables;
        //}

        //public override async Task CreateSubscriptions(CancellationToken cancellationToken){
        //    List<(String streamName, String groupName, Int32 maxRetries)> subscriptions = new();
        //    subscriptions.AddRange(MessagingService.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
        //    subscriptions.AddRange(TransactionProcessor.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
        //    subscriptions.AddRange(FileProcessor.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
            
        //    foreach ((String streamName, String groupName, Int32 maxRetries) subscription in subscriptions)
        //    {
        //        var x = subscription;
        //        x.maxRetries = 2;
        //        await this.CreatePersistentSubscription(x);
        //    }
        //}

        //public override ContainerBuilder SetupFileProcessorContainer()
        //{
        //    //this.AdditionalVariables[ContainerType.FileProcessor] = new Dictionary<String, String>
        //    //{
        //    //    ["ASPNETCORE_ENVIRONMENT"] = "IntegrationTest",
        //    //    //["AppSettings:HttpClientIgnoreCertificateErrors"] = "true"
        //    //};

        //    return base.SetupFileProcessorContainer();
        //}

        //public override ContainerBuilder SetupTransactionProcessorContainer()
       // {
        //    if (this.IntegrationTestCertificate is null)
        //    {
        //        throw new InvalidOperationException("Integration test certificate was not initialised before TransactionProcessor container setup.");
        //    }

        //    this.AdditionalVariables[ContainerType.TransactionProcessor] = new Dictionary<String, String>
        //    {
        //        ["OperatorConfiguration:AgencyBanking:Url"] = $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/api/agencybanking",
        //        ["ServiceOptions:KestrelOptions:Path"] = this.IntegrationTestCertificate.GetContainerCertificatePath(),
        //        ["ServiceOptions:KestrelOptions:Password"] = this.IntegrationTestCertificate.Password,
        //        ["HealthMonitoring:Service:HealthUrl"] = $"https://localhost:{DockerPorts.TransactionProcessorDockerPort}/healthui"
        //    };

        //    this.SkipHealthChecks = true;
        //    Dictionary<String, String> environmentVariables = this.GetCommonEnvironmentVariables();
        //    environmentVariables.Add("urls", $"https://*:{DockerPorts.TransactionProcessorDockerPort}");
        //    environmentVariables.Add("AppSettings:SubscriptionFilter", "TransactionProcessor");
        //    environmentVariables.Add("OperatorConfiguration:Safaricom:Url", $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/api/safaricom");
        //    environmentVariables.Add("OperatorConfiguration:PataPawaPostPay:Url", $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/PataPawaPostPayService/basichttp");
        //    environmentVariables.Add("OperatorConfiguration:PataPawaPrePay:Url", $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/api/patapawaprepay");
        //    environmentVariables.Add("ConnectionStrings:TransactionProcessorReadModel", this.SetConnectionString("TransactionProcessorReadModel", this.UseSecureSqlServerDatabase));

        //    foreach (KeyValuePair<String, String> additionalVariable in this.GetAdditionalVariables(ContainerType.TransactionProcessor))
        //    {
        //        environmentVariables.Add(additionalVariable.Key, additionalVariable.Value);
        //    }

        //    (String imageName, Boolean useLatest) imageDetails = this.GetImageDetails(ContainerType.TransactionProcessor).GetValueOrThrow();
        //    return new ContainerBuilder(imageDetails.imageName)
        //        .WithName(this.TransactionProcessorContainerName)
        //        .WithEnvironment(environmentVariables)
        //        .MountHostFolder(this.HostTraceFolder)
        //        .WithPortBinding(DockerPorts.TransactionProcessorDockerPort, true)
        //        .WithResourceMapping(this.IntegrationTestCertificate.CertificateDirectory,
        //                             this.IntegrationTestCertificate.ContainerCertificateDirectory);
        //}

        //public override ContainerBuilder SetupMessagingServiceContainer()
        //{
        //    if (this.IntegrationTestCertificate is null)
        //    {
        //        throw new InvalidOperationException("Integration test certificate was not initialised before MessagingService container setup.");
        //    }

        //    this.SkipHealthChecks = true;
        //    this.AdditionalVariables[ContainerType.MessagingService] = new Dictionary<String, String>
        //    {
        //        ["MessagingService:Https:CertificatePath"] = this.IntegrationTestCertificate.GetContainerCertificatePath(),
        //        ["MessagingService:Https:CertificatePassword"] = this.IntegrationTestCertificate.Password
        //    };

        //    return base.SetupMessagingServiceContainer()
        //        .WithResourceMapping(this.IntegrationTestCertificate.CertificateDirectory,
        //                             this.IntegrationTestCertificate.ContainerCertificateDirectory);
        //}

        //public override Dictionary<String, String> GetCommonEnvironmentVariables()
        //{
        //    Dictionary<String, String> environmentVariables = base.GetCommonEnvironmentVariables();
        //    environmentVariables["AppSettings:TransactionProcessorApi"] = $"https://{this.TransactionProcessorContainerName}:{DockerPorts.TransactionProcessorDockerPort}";
        //    environmentVariables["AppSettings:MessagingServiceApi"] = $"https://{this.MessagingServiceContainerName}:{DockerPorts.MessagingServiceDockerPort}";
        //    return environmentVariables;
        //}

        public String AccessToken;

        //protected override String GenerateKurrentDbConnectionString(String userName = "admin", String password = "changeit")
        //{
        //    String eventStoreAddress = $"esdb://{userName}:{password}@{this.KurrentDbContainerName}:{DockerPorts.KurrentDbHttpDockerPort}?tls=false&defaultDeadline=240000";

        //    return eventStoreAddress;
        //}

        public override async Task StartContainersForScenarioRun(String scenarioName, DockerServices dockerServices, CancellationToken cancellationToken)
        {
            
            await base.StartContainersForScenarioRun(scenarioName, dockerServices, cancellationToken);

            // Setup the base address resolvers
            String FileProcessorBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.FileProcessor]}";
            String SecurityServiceBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.SecurityService]}";
            String TransactionProcessorBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.TransactionProcessor]}";
            String TestHostServiceBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.TestHost]}";

            HttpClientHandler clientHandler = new HttpClientHandler{
                                                                       ServerCertificateCustomValidationCallback = (message,
                                                                                                                    certificate2,
                                                                                                                    arg3,
                                                                                                                    arg4) => {
                                                                                                                       return true;
                                                                                                                   }
                                                                   };

            var httpMessageHandler = new SocketsHttpHandler{
                                                               SslOptions ={
                                                                               RemoteCertificateValidationCallback = (sender,
                                                                                                                      certificate,
                                                                                                                      chain,
                                                                                                                      errors) => true,
                                                                           }
                                                           };
            HttpClient httpClient = new HttpClient(httpMessageHandler);
            this.SecurityServiceClient = new SecurityServiceClient(SecurityServiceBaseAddressResolver, httpClient, Serialise, Deserialise);
            this.FileProcessorClient = new FileProcessorClient(FileProcessorBaseAddressResolver, httpClient, Serialise, Deserialise);
            this.TransactionProcessorClient = new TransactionProcessorClient(TransactionProcessorBaseAddressResolver, httpClient, Serialise, Deserialise);
            this.TestHostHttpClient = new HttpClient(clientHandler);
            this.TestHostHttpClient.BaseAddress = new Uri($"https://127.0.0.1:{this.HostPorts[ContainerType.TestHost]}");
            this.AgencyBankingClient = new AgencyBankingClient(TestHostServiceBaseAddressResolver, httpClient, Serialise_CamelCase, this.Deserialise_CamelCase);
            
            this.ProjectionManagementClient = new KurrentDBProjectionManagementClient(this.ConfigureKurrentDbSettings());

            TransactionProcessing.UnionResults.Result<SecurityService.DataTransferObjects.TokenResponse> bootstrapToken = await this.SecurityServiceClient.GetToken("management-bootstrap", "management-bootstrap-secret", CancellationToken.None);
            if (bootstrapToken.IsSuccess() == false || String.IsNullOrWhiteSpace(bootstrapToken.GetValueOrThrow()?.AccessToken))
            {
                throw new InvalidOperationException($"Unable to obtain the integration-test management bootstrap token: {bootstrapToken.GetErrorMessage() ?? "No error details were returned."}");
            }
            this.AccessToken = bootstrapToken.GetValueOrThrow().AccessToken;
        }

        //private async Task WaitForSecurityService(CancellationToken cancellationToken)
        //{
        //    DateTimeOffset timeout = DateTimeOffset.UtcNow.AddMinutes(3);
        //    String lastError = "Health check has not completed.";

        //    while (DateTimeOffset.UtcNow < timeout)
        //    {
        //        cancellationToken.ThrowIfCancellationRequested();
        //        try
        //        {
        //            TransactionProcessing.UnionResults.Result<String> healthCheck = await this.HealthCheckClient.PerformHealthCheck(
        //                "https",
        //                "localhost",
        //                this.SecurityServicePort,
        //                cancellationToken);

        //            if (healthCheck.IsSuccess())
        //            {
        //                return;
        //            }

        //            lastError = healthCheck.GetErrorMessage() ?? lastError;
        //        }
        //        catch (HttpRequestException exception)
        //        {
        //            lastError = exception.GetBaseException().Message;
        //        }

        //        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        //    }

        //    throw new InvalidOperationException($"SecurityService did not become ready over HTTPS: {lastError}");
        //}

        String Serialise(Object arg)
        {
            return StringSerialiser.Serialise<Object>(arg, new SerialiserOptions(SerialiserPropertyFormat.SnakeCase));
        }

        Object Deserialise(String arg, Type type)
        {
            return StringSerialiser.DeserializeObject<Object>(arg, type, new SerialiserOptions(SerialiserPropertyFormat.SnakeCase));
        }

        String Serialise_CamelCase(Object arg)
        {
            return StringSerialiser.Serialise<Object>(arg, new SerialiserOptions(SerialiserPropertyFormat.CamelCase));
        }

        Object Deserialise_CamelCase(String arg, Type type)
        {
            return StringSerialiser.DeserializeObject<Object>(arg, type, new SerialiserOptions(SerialiserPropertyFormat.CamelCase));
        }

        public override async Task StopContainersForScenarioRun(DockerServices dockerServices) {
            await base.StopContainersForScenarioRun(dockerServices).ConfigureAwait(false);

            // Shared SQL can contain catalogs from multiple services for this scenario.
            if (!this.UseSharedSql || this.SharedSql is null || this.TestId == Guid.Empty ||
                this.Containers.Count != 0 || this.TestNetworks.Count != 0)
                return;

            SqlServerTestRunFixture sql = this.SharedSql;
            SqlConnectionStringBuilder connectionString = new() {
                DataSource = $"127.0.0.1,{sql.MappedPort}",
                InitialCatalog = "master",
                UserID = sql.UserName,
                Password = sql.Password,
                Encrypt = false,
                Pooling = false,
                ConnectTimeout = 10
            };
            String testIdMarker = $"-{this.TestId:D}";
            List<String> databases = new();
            await using SqlConnection connection = new(connectionString.ConnectionString);
            await connection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
            await using (SqlCommand find = new("SELECT name FROM sys.databases WHERE CHARINDEX(@testIdMarker, name) > 0", connection)) {
                find.Parameters.AddWithValue("@testIdMarker", testIdMarker);
                await using SqlDataReader reader = await find.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false)) {
                    String name = reader.GetString(0);
                    if (IsScenarioDatabase(name, this.TestId))
                        databases.Add(name);
                }
            }

            List<Exception> errors = new();
            foreach (String name in databases) {
                try {
                    // Only catalogs with this scenario's ID and an optional resource GUID are eligible.
                    await using SqlCommand drop = new(@"
DECLARE @sql nvarchar(max) = N'ALTER DATABASE ' + QUOTENAME(@name) +
    N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@name);
EXEC sys.sp_executesql @sql;", connection);
                    drop.Parameters.AddWithValue("@name", name);
                    drop.CommandTimeout = 120;
                    await drop.ExecuteNonQueryAsync().ConfigureAwait(false);
                    this.Trace($"Dropped scenario database [{name}]");
                }
                catch (Exception exception) {
                    errors.Add(new InvalidOperationException($"Failed to drop scenario database [{name}].", exception));
                }
            }

            if (errors.Count > 0)
                throw new AggregateException("Failed to clean up databases for the scenario.", errors);
        }

        internal static Boolean IsScenarioDatabase(String name, Guid testId) {
            if (testId == Guid.Empty || String.IsNullOrEmpty(name))
                return false;

            String marker = $"-{testId:D}";
            Int32 markerIndex = name.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex <= 0)
                return false;

            String suffix = name.Substring(markerIndex + marker.Length);
            return suffix.Length == 0 ||
                   (suffix.StartsWith("-", StringComparison.Ordinal) && Guid.TryParseExact(suffix.Substring(1), "D", out _));
        }

        protected override async Task<Result> CreateSubscription(EndpointDefinition endpointDefinition, String indexName, String tag, CancellationToken cancellationToken) {
            if (endpointDefinition == null) {
                return Results.Fail("Endpoint definition must not be null");
            }

            if (this.SubscriptionServiceClient == null) {
                return Results.Fail("SubscriptionServiceClient needs initialised");
            }

            // Check if the endpoint exists already
            SubscriptionApiResponse<IReadOnlyCollection<EndpointDefinition>> existingEndpoints = await this.SubscriptionServiceClient.GetEndpointsAsync(cancellationToken);
            if (existingEndpoints.IsSuccessStatusCode == false) {
                return Results.Fail($"Error getting existing endpoints Status Code = {existingEndpoints.StatusCode}");
            }


            if (existingEndpoints.Value.SingleOrDefault(s => s.Url == endpointDefinition.Url) == null) {
                // Need to create a new endpoint here
                SubscriptionApiResponse<EndpointDefinition> result = await this.SubscriptionServiceClient.CreateEndpointAsync(endpointDefinition, cancellationToken);
                if (result.IsSuccessStatusCode == false)
                    return Results.Fail($"Error creating endpoint name {endpointDefinition.Name} Status Code = {result.StatusCode}");
            }

            String subscriptionId = $"{indexName}_{endpointDefinition.Name}_{tag}";

            SubscriptionApiResponse<IReadOnlyCollection<SubscriptionDefinition>> subscriptionConfigList = await this.SubscriptionServiceClient.GetSubscriptionConfigurationsAsync(cancellationToken);

            if (!subscriptionConfigList.IsSuccessStatusCode)
                return Results.Fail($"Error getting subscription configurations Status Code = {subscriptionConfigList.StatusCode}");

            if (subscriptionConfigList.Value.SingleOrDefault(x => x.SubscriptionId == subscriptionId) == null) {
                SubscriptionConfigurationRequest subscriptionConfigurationRequest = new();
                subscriptionConfigurationRequest = subscriptionConfigurationRequest with {
                    ContinueOnParked = true,
                    CheckpointBatchSize = 100,
                    EndpointUrl = endpointDefinition.Url,
                    RetryDelaySeconds = 5,
                    RetryMaxAttempts = 2,
                    SecondaryIndexName = indexName,
                    SoftDeleteParked = true,
                    SubscriptionId = subscriptionId,
                    Tag = tag,
                    TimeoutSeconds = 60,
                };

                SubscriptionApiResponse<SubscriptionDefinition> result = await this.SubscriptionServiceClient.CreateSubscriptionConfigurationAsync(subscriptionConfigurationRequest, cancellationToken);
                if (result.IsSuccessStatusCode == false)
                    return Results.Fail($"Error subscription configuration id {subscriptionConfigurationRequest.SubscriptionId} Status Code = {result.StatusCode}");
            }

            return Results.Ok();
        }

        #endregion
    }
}
