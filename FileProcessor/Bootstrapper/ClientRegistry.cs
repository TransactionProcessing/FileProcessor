using TransactionProcessing.ClientProxyBase;
using TransactionProcessing.Shared.EventStore.SubscriptionWorker;

namespace FileProcessor.Bootstrapper;

using Lamar;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SecurityService.Client;
using TransactionProcessing.Shared.General;
using TransactionProcessing.Shared.Serialisation;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using TransactionProcessor.Client;

[ExcludeFromCodeCoverage]
public class ClientRegistry : ServiceRegistry
{
    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientRegistry"/> class.
    /// </summary>
    public ClientRegistry() : this(false) { }

    public ClientRegistry(IHostEnvironment environment) : this(environment.IsEnvironment("IntegrationTest")) { }

    private ClientRegistry(Boolean isIntegrationTestEnvironment) {
        this.AddHttpContextAccessor();
        Boolean httpClientIgnoreCertificateErrors = isIntegrationTestEnvironment &&
            ConfigurationReader.GetValueOrDefault<Boolean>("AppSettings", "HttpClientIgnoreCertificateErrors", false);
        this.RegisterHttpClient<ISecurityServiceClient, SecurityServiceClient>(ignoreCertificateErrors: httpClientIgnoreCertificateErrors);
        this.RegisterHttpClient<ITransactionProcessorClient, TransactionProcessorClient>();

        Func<String, String> resolver(IServiceProvider container) => serviceName => { return ConfigurationReader.GetBaseServerUri(serviceName).OriginalString; };
        
        this.AddSingleton<Func<String, String>>(resolver);
    }

    #endregion
}

[ExcludeFromCodeCoverage]
public class SerialiserRegistry : ServiceRegistry
{
    public SerialiserRegistry()
    {
        this.AddSingleton<IStringSerialiser, SystemTextJsonSerializer>();
        this.AddSingleton<Func<Object, String>>(_ => obj => StringSerialiser.Serialise(obj));
        this.AddSingleton<Func<String, Type, Object>>(_ => (str, type) => StringSerialiser.DeserializeObject<Object>(str, type));

        var serialiserSettings = SystemTextJsonSerializer.GetDefaultJsonSerializerOptions().AddModifier(JsonTypeInfoModifierExtensions.ForType<PersistentSubscriptionInfo>(typeInfo =>
        {
            typeInfo.RenameProperty<PersistentSubscriptionInfo>(x => x.StreamName, "eventStreamId");
        }));

        this.AddSingleton(serialiserSettings);
    }
}
