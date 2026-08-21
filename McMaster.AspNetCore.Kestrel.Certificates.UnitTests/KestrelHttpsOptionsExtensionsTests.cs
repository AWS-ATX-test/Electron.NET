// Copyright (c) Nate McMaster.
// Licensed under the Apache License, Version 2.0. See License.txt in the project root for license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using McMaster.AspNetCore.Kestrel.Certificates;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Moq;
using Xunit;

namespace McMaster.AspNetCore.Kestrel.Certificates.UnitTests;

public class KestrelHttpsOptionsExtensionsTests
{
    // ---------------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------------

    private static X509Certificate2 CreateTestCertificate()
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest(
            "CN=TestCert",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(365));
    }

    // ---------------------------------------------------------------------------
    // SCN-8c37a02f  happy path
    // ---------------------------------------------------------------------------

    // ScenarioId: SCN-8c37a02f
    [Fact]
    public void UseServerCertificateSelector_HappyPath_ReturnsSameOptionsInstance()
    {
        // Arrange
        var httpsOptions = new HttpsConnectionAdapterOptions();
        var cert = CreateTestCertificate();

        var selectorMock = new Mock<IServerCertificateSelector>();
        selectorMock
            .Setup(s => s.Select(It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(), It.IsAny<string?>()))
            .Returns(cert);

        // Act – call extension method via static call to avoid ambiguity
        var result = KestrelHttpsOptionsExtensions.UseServerCertificateSelector(httpsOptions, selectorMock.Object);

        // Assert – fluent API must return the same instance; selector must now be set
        Assert.Same(httpsOptions, result);
        Assert.NotNull(result.ServerCertificateSelector);
    }

    // ---------------------------------------------------------------------------
    // SCN-e573e366  branch_true: primaryCert is non-null → fallback is NOT invoked
    // ---------------------------------------------------------------------------

    // ScenarioId: SCN-e573e366
    [Fact]
    public void UseServerCertificateSelector_PrimaryCertNonNull_ReturnsPrimaryCertAndFallbackNotCalled()
    {
        // Arrange
        var httpsOptions = new HttpsConnectionAdapterOptions();
        var primaryCert = CreateTestCertificate();
        var fallbackCert = CreateTestCertificate();

        bool fallbackCalled = false;
        httpsOptions.ServerCertificateSelector = (ctx, domain) =>
        {
            fallbackCalled = true;
            return fallbackCert;
        };

        var selectorMock = new Mock<IServerCertificateSelector>();
        selectorMock
            .Setup(s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == "example.com")))
            .Returns(primaryCert);

        // Act
        KestrelHttpsOptionsExtensions.UseServerCertificateSelector(httpsOptions, selectorMock.Object);
        // Invoke the newly installed selector simulating Kestrel (pass null ConnectionContext — it is nullable)
        var returnedCert = httpsOptions.ServerCertificateSelector!(null, "example.com");

        // Assert – primary cert returned; fallback was never called
        Assert.Same(primaryCert, returnedCert);
        Assert.False(fallbackCalled,
            "The fallback selector must NOT be called when the primary selector returns a certificate.");
        selectorMock.Verify(
            s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == "example.com")),
            Times.Once);
    }

    // ---------------------------------------------------------------------------
    // SCN-8ee6ac2a  branch_false: primaryCert is null → fallback IS invoked
    // ---------------------------------------------------------------------------

    // ScenarioId: SCN-8ee6ac2a
    [Fact]
    public void UseServerCertificateSelector_PrimaryCertNull_FallsBackToOriginalSelector()
    {
        // Arrange
        var httpsOptions = new HttpsConnectionAdapterOptions();
        var fallbackCert = CreateTestCertificate();

        bool fallbackCalled = false;
        httpsOptions.ServerCertificateSelector = (ctx, domain) =>
        {
            fallbackCalled = true;
            return fallbackCert;
        };

        // Primary selector returns null → triggers the ?? fallback branch
        var selectorMock = new Mock<IServerCertificateSelector>();
        selectorMock
            .Setup(s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == "example.com")))
            .Returns((X509Certificate2?)null);

        // Act
        KestrelHttpsOptionsExtensions.UseServerCertificateSelector(httpsOptions, selectorMock.Object);
        var returnedCert = httpsOptions.ServerCertificateSelector!(null, "example.com");

        // Assert – fallback cert returned; fallback WAS called
        Assert.Same(fallbackCert, returnedCert);
        Assert.True(fallbackCalled,
            "The fallback selector MUST be called when the primary selector returns null.");
        selectorMock.Verify(
            s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == "example.com")),
            Times.Once);
    }

    // ---------------------------------------------------------------------------
    // Extra: no original fallback, primary returns null → result is null
    // ---------------------------------------------------------------------------
    [Fact]
    public void UseServerCertificateSelector_PrimaryCertNullNoFallback_ReturnsNull()
    {
        // Arrange — no fallback selector installed
        var httpsOptions = new HttpsConnectionAdapterOptions();

        var selectorMock = new Mock<IServerCertificateSelector>();
        selectorMock
            .Setup(s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.IsAny<string?>()))
            .Returns((X509Certificate2?)null);

        // Act
        KestrelHttpsOptionsExtensions.UseServerCertificateSelector(httpsOptions, selectorMock.Object);
        var returnedCert = httpsOptions.ServerCertificateSelector!(null, "unknown.com");

        // Assert – null primary + no fallback → null result
        Assert.Null(returnedCert);
        selectorMock.Verify(
            s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == "unknown.com")),
            Times.Once);
    }

    // ---------------------------------------------------------------------------
    // Extra: null domain name (SNI not available), primary returns cert
    // ---------------------------------------------------------------------------
    [Fact]
    public void UseServerCertificateSelector_NullDomainName_PrimarySelectedCertIsReturned()
    {
        // Arrange
        var httpsOptions = new HttpsConnectionAdapterOptions();
        var cert = CreateTestCertificate();

        var selectorMock = new Mock<IServerCertificateSelector>();
        selectorMock
            .Setup(s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == null)))
            .Returns(cert);

        // Act
        KestrelHttpsOptionsExtensions.UseServerCertificateSelector(httpsOptions, selectorMock.Object);
        var returnedCert = httpsOptions.ServerCertificateSelector!(null, null);

        // Assert – cert returned even with null domain name
        Assert.Same(cert, returnedCert);
        selectorMock.Verify(
            s => s.Select(
                It.IsAny<Microsoft.AspNetCore.Connections.ConnectionContext>(),
                It.Is<string?>(d => d == null)),
            Times.Once);
    }
}
