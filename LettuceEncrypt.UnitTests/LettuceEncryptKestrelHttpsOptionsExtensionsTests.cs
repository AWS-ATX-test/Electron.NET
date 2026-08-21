// Copyright (c) Nate McMaster.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Net.Security;
using LettuceEncrypt;
using LettuceEncrypt.Internal;
using McMaster.AspNetCore.Kestrel.Certificates;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Xunit;

namespace LettuceEncrypt.UnitTests;

public class LettuceEncryptKestrelHttpsOptionsExtensionsTests
{
    private const string MissingServicesMessage =
        "Missing required LettuceEncrypt services. Did you call '.AddLettuceEncrypt()' to add these your DI container?";

    private static IServiceProvider BuildFullProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<IHostEnvironment>());
        services.AddLettuceEncrypt();
        return services.BuildServiceProvider();
    }

    // ScenarioId: SCN-340eca0d
    [Fact]
    public void UseLettuceEncrypt_HappyPath_ConfiguresOptionsAndReturnsInstance()
    {
        // Arrange
        var provider = BuildFullProvider();
        var httpsOptions = new HttpsConnectionAdapterOptions();

        // Act
        var result = httpsOptions.UseLettuceEncrypt(provider);

        // Assert
        Assert.NotNull(result);
        Assert.Same(httpsOptions, result);
        // ServerCertificateSelector should be configured (non-null)
        Assert.NotNull(result.ServerCertificateSelector);
    }

    // ScenarioId: SCN-a70bde0a
    [Fact]
    public void UseLettuceEncrypt_SelectorIsNull_ThrowsInvalidOperationException()
    {
        // Arrange: service provider does NOT have IServerCertificateSelector
        var services = new ServiceCollection();
        var provider = services.BuildServiceProvider();

        var httpsOptions = new HttpsConnectionAdapterOptions();

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() =>
            httpsOptions.UseLettuceEncrypt(provider));

        Assert.Equal(MissingServicesMessage, ex.Message);
    }

    // ScenarioId: SCN-0e4fb4b3
    [Fact]
    public void UseLettuceEncrypt_SelectorIsNotNull_ProceedsToTlsResponderCheck()
    {
        // Arrange: service provider has IServerCertificateSelector but NOT TlsAlpnChallengeResponder
        var services = new ServiceCollection();
        var mockSelector = new Mock<IServerCertificateSelector>();
        services.AddSingleton(mockSelector.Object);
        // Do NOT add TlsAlpnChallengeResponder
        var provider = services.BuildServiceProvider();

        var httpsOptions = new HttpsConnectionAdapterOptions();

        // Act & Assert: selector is found (false branch on "selector is null"),
        // but TlsAlpnChallengeResponder is missing → throws InvalidOperationException with the same message
        var ex = Assert.Throws<InvalidOperationException>(() =>
            httpsOptions.UseLettuceEncrypt(provider));

        Assert.Equal(MissingServicesMessage, ex.Message);
    }

    // ScenarioId: SCN-020d30df
    [Fact]
    public void UseLettuceEncrypt_TlsResponderIsNull_ThrowsInvalidOperationException()
    {
        // Arrange: service provider has IServerCertificateSelector but NOT TlsAlpnChallengeResponder
        var services = new ServiceCollection();
        var mockSelector = new Mock<IServerCertificateSelector>();
        services.AddSingleton(mockSelector.Object);
        // Do NOT add TlsAlpnChallengeResponder — so tlsResponder is null
        var provider = services.BuildServiceProvider();

        var httpsOptions = new HttpsConnectionAdapterOptions();

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() =>
            httpsOptions.UseLettuceEncrypt(provider));

        Assert.Equal(MissingServicesMessage, ex.Message);
    }

    // ScenarioId: SCN-122bca14
    [Fact]
    public void UseLettuceEncrypt_TlsResponderIsNotNull_ConfiguresBothHandlers()
    {
        // Arrange: service provider has both IServerCertificateSelector AND TlsAlpnChallengeResponder
        var provider = BuildFullProvider();
        var httpsOptions = new HttpsConnectionAdapterOptions();

        // Act
        var result = httpsOptions.UseLettuceEncrypt(provider);

        // Assert: ServerCertificateSelector AND OnAuthenticate handler are both configured
        Assert.NotNull(result);
        Assert.Same(httpsOptions, result);
        Assert.NotNull(result.ServerCertificateSelector);
        Assert.NotNull(result.OnAuthenticate);
    }

    // ScenarioId: SCN-b7f70135
    [Fact]
    public void UseLettuceEncrypt_MissingServices_ThrowsExactMessage()
    {
        // Arrange: empty service provider (no LettuceEncrypt services at all)
        var services = new ServiceCollection();
        var provider = services.BuildServiceProvider();
        var httpsOptions = new HttpsConnectionAdapterOptions();

        // Act & Assert
        var ex = Assert.Throws<InvalidOperationException>(() =>
            httpsOptions.UseLettuceEncrypt(provider));

        Assert.Equal(
            "Missing required LettuceEncrypt services. Did you call '.AddLettuceEncrypt()' to add these your DI container?",
            ex.Message);
    }
}
