#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TransactionProcessing.CertificateDefaults;
using Xunit;

namespace FileProcessor.Tests;

public sealed class CertificateRotationTests
{
    [Theory]
    [InlineData(null, "true")]
    [InlineData("false", "false")]
    [InlineData("true", "true")]
    public void Rotation_defaults_to_enabled_and_respects_configuration(string? configured, string expected)
    {
        var configuration = new ConfigurationManager();
        const string key = "ServiceOptions:KestrelOptions:ReloadEnabled";
        if (configured is not null)
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = configured });
        }

        CertificateRotationDefaults.EnableUnlessConfigured(configuration);
        configuration[key].ShouldBe(expected);
    }

    [Fact]
    public async Task New_connections_receive_replacement_and_existing_connections_remain_usable()
    {
        string directory = Directory.CreateTempSubdirectory("fileprocessor-tls-").FullName;
        string path = Path.Combine(directory, "service.pfx");
        const string password = "test-password";
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        try
        {
            using RSA caKey = RSA.Create(2048);
            var caRequest = new CertificateRequest("CN=FileProcessor Test CA", caKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            caRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
            DateTimeOffset now = DateTimeOffset.UtcNow;
            using X509Certificate2 ca = caRequest.CreateSelfSigned(now.AddDays(-1), now.AddDays(2));
            using X509Certificate2 original = CreateLeaf(ca, now.AddMinutes(20));
            using X509Certificate2 renewed = CreateLeaf(ca, now.AddMinutes(40));
            WritePfx(path, password, original, ca);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiceOptions:KestrelOptions:Path"] = path,
                ["ServiceOptions:KestrelOptions:Password"] = password
            });
            CertificateRotationDefaults.EnableUnlessConfigured(builder.Configuration);
            builder.WebHost.ConfigureTransactionProcessingHttps();
            await using WebApplication app = builder.Build();
            app.Urls.Add("https://127.0.0.1:0");
            app.MapGet("/", () => "ready");
            await app.StartAsync(cancellationToken);
            string address = System.Linq.Enumerable.Single(
                app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses);

            using HttpClient existing = Client(ca, out var existingThumbprint, out var handshakes);
            (await existing.GetStringAsync(address, cancellationToken)).ShouldBe("ready");
            existingThumbprint().ShouldBe(original.Thumbprint);
            handshakes().ShouldBe(1);

            System.IO.File.WriteAllText(path, "incomplete");
            // The shared service retries every five seconds inside the expiry window.
            await Task.Delay(TimeSpan.FromSeconds(6), cancellationToken);
            using (HttpClient probe = Client(ca, out var thumbprint))
            {
                (await probe.GetStringAsync(address, cancellationToken)).ShouldBe("ready");
                thumbprint().ShouldBe(original.Thumbprint);
            }

            string temporary = path + ".new";
            WritePfx(temporary, password, renewed, ca);
            System.IO.File.Move(temporary, path, overwrite: true);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            while (true)
            {
                using HttpClient probe = Client(ca, out var thumbprint);
                (await probe.GetStringAsync(address, timeout.Token)).ShouldBe("ready");
                if (thumbprint() == renewed.Thumbprint) break;
                await Task.Delay(250, timeout.Token);
            }

            (await existing.GetStringAsync(address, cancellationToken)).ShouldBe("ready");
            existingThumbprint().ShouldBe(original.Thumbprint);
            await app.StopAsync(cancellationToken);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 ca, DateTimeOffset expiry)
    {
        using RSA key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var san = new SubjectAlternativeNameBuilder();
        san.AddIpAddress(System.Net.IPAddress.Loopback);
        request.CertificateExtensions.Add(san.Build());
        using X509Certificate2 publicLeaf = request.Create(ca, DateTimeOffset.UtcNow.AddMinutes(-5), expiry, RandomNumberGenerator.GetBytes(16));
        return publicLeaf.CopyWithPrivateKey(key);
    }

    private static void WritePfx(string path, string password, X509Certificate2 leaf, X509Certificate2 ca)
    {
        using X509Certificate2 publicCa = X509CertificateLoader.LoadCertificate(ca.RawData);
        var collection = new X509Certificate2Collection { leaf, publicCa };
        System.IO.File.WriteAllBytes(path, collection.Export(X509ContentType.Pkcs12, password)!);
    }

    private static HttpClient Client(X509Certificate2 ca, out Func<string?> thumbprint) =>
        Client(ca, out thumbprint, out _);

    private static HttpClient Client(X509Certificate2 ca, out Func<string?> thumbprint, out Func<int> handshakes)
    {
        string? captured = null;
        int count = 0;
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
            DisableCertificateDownloads = true
        };
        policy.CustomTrustStore.Add(ca);
        var handler = new SocketsHttpHandler { UseProxy = false };
        handler.SslOptions.CertificateChainPolicy = policy;
        handler.SslOptions.AllowTlsResume = false;
        handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
        {
            captured = certificate?.GetCertHashString();
            Interlocked.Increment(ref count);
            return errors == SslPolicyErrors.None;
        };
        thumbprint = () => captured;
        handshakes = () => count;
        return new HttpClient(handler);
    }
}
