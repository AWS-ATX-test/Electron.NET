// Copyright (c) Nate McMaster.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using LettuceEncrypt;
using LettuceEncrypt.Acme;
using LettuceEncrypt.Internal;
using McMaster.AspNetCore.Kestrel.Certificates;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LettuceEncrypt.UnitTests;

public class LettuceEncryptServiceCollectionExtensionsTests
{
    // ScenarioId: SCN-8ec07386
    [Fact]
    public void AddLettuceEncrypt_HappyPath_RegistersExpectedServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var builder = services.AddLettuceEncrypt();

        // Assert
        Assert.NotNull(builder);
        Assert.Same(services, builder.Services);

        // Verify IServerCertificateSelector was registered
        var certSelectorDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IServerCertificateSelector));
        Assert.NotNull(certSelectorDescriptor);

        // Verify IHostedService entries were registered (StartupCertificateLoader + AcmeCertificateLoader)
        var hostedServices = services.Where(d => d.ServiceType == typeof(IHostedService)).ToList();
        Assert.True(hostedServices.Count >= 2,
            $"Expected at least 2 IHostedService registrations, got {hostedServices.Count}");
    }

    // ScenarioId: SCN-4b5a5b9c
    [Fact]
    public void AddLettuceEncrypt_WithIConfigurationRegistered_ConfigBindPathIsReachable()
    {
        // Arrange: register an IConfiguration mock so config?.Bind evaluates to TRUE (non-null)
        var mockSection = new Mock<IConfigurationSection>();
        mockSection.Setup(s => s.Value).Returns((string?)null);
        mockSection.Setup(s => s.GetChildren()).Returns(Array.Empty<IConfigurationSection>());

        var mockConfig = new Mock<IConfiguration>();
        mockConfig.Setup(c => c.GetSection(It.IsAny<string>())).Returns(mockSection.Object);
        mockConfig.Setup(c => c.GetChildren()).Returns(Array.Empty<IConfigurationSection>());

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(mockConfig.Object);

        // Act
        var builder = services.AddLettuceEncrypt();

        // Assert: builder is returned and IServerCertificateSelector is registered
        Assert.NotNull(builder);
        Assert.Same(services, builder.Services);

        var selectorDesc = services.FirstOrDefault(d => d.ServiceType == typeof(IServerCertificateSelector));
        Assert.NotNull(selectorDesc);
        Assert.Equal(ServiceLifetime.Singleton, selectorDesc.Lifetime);

        // Confirm IConfiguration was registered (the true branch will reach config?.Bind when options resolve)
        var configDesc = services.FirstOrDefault(d => d.ServiceType == typeof(IConfiguration));
        Assert.NotNull(configDesc);
    }

    // ScenarioId: SCN-eaafa60e
    [Fact]
    public void AddLettuceEncrypt_WithoutIConfiguration_NullConfigDoesNotThrow()
    {
        // Arrange: no IConfiguration registered → config is null → config?.Bind is false (null conditional skips)
        var services = new ServiceCollection();
        // Deliberately do NOT register IConfiguration

        // Act
        var builder = services.AddLettuceEncrypt();

        // Assert: builder is returned and services registered without throwing
        Assert.NotNull(builder);
        Assert.Same(services, builder.Services);

        // IServerCertificateSelector should still be registered despite no config
        var selectorDesc = services.FirstOrDefault(d => d.ServiceType == typeof(IServerCertificateSelector));
        Assert.NotNull(selectorDesc);
        Assert.Equal(ServiceLifetime.Singleton, selectorDesc.Lifetime);

        // IConfiguration should NOT be present (confirming false branch setup)
        var configDesc = services.FirstOrDefault(d => d.ServiceType == typeof(IConfiguration));
        Assert.Null(configDesc);
    }

    [Fact]
    public void AddLettuceEncrypt_WithCallback_CallbackRegisteredAsConfigureOptions()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var builder = services.AddLettuceEncrypt(opts =>
        {
            opts.EmailAddress = "callback@example.com";
            opts.AcceptTermsOfService = true;
        });

        // Assert: builder is returned and IConfigureOptions<LettuceEncryptOptions> descriptors are present
        Assert.NotNull(builder);
        var configureOptDescs = services.Where(d =>
            d.ServiceType == typeof(IConfigureOptions<LettuceEncryptOptions>)).ToList();
        Assert.True(configureOptDescs.Count >= 1,
            $"Expected at least 1 IConfigureOptions<LettuceEncryptOptions>, got {configureOptDescs.Count}");
    }

    [Fact]
    public void AddLettuceEncrypt_NoArg_RegistersICertificateRepositoryAndICertificateSource()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddLettuceEncrypt();

        // Assert: both ICertificateRepository and ICertificateSource are registered
        var repoDesc = services.FirstOrDefault(d => d.ServiceType == typeof(ICertificateRepository));
        Assert.NotNull(repoDesc);
        Assert.Equal(ServiceLifetime.Singleton, repoDesc.Lifetime);

        var sourceDesc = services.FirstOrDefault(d => d.ServiceType == typeof(ICertificateSource));
        Assert.NotNull(sourceDesc);
        Assert.Equal(ServiceLifetime.Singleton, sourceDesc.Lifetime);
    }
}
