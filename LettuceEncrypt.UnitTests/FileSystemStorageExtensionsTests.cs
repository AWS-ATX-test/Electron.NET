// Copyright (c) Nate McMaster.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Linq;
using LettuceEncrypt;
using LettuceEncrypt.Internal;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace LettuceEncrypt.UnitTests;

public class FileSystemStorageExtensionsTests : IDisposable
{
    private readonly string _tempPath;

    public FileSystemStorageExtensionsTests()
    {
        _tempPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempPath);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempPath, recursive: true); } catch { }
    }

    private (ILettuceEncryptServiceBuilder builder, ServiceCollection services) CreateBuilderWithServices()
    {
        var services = new ServiceCollection();
        var mockBuilder = new Mock<ILettuceEncryptServiceBuilder>();
        mockBuilder.Setup(b => b.Services).Returns(services);
        return (mockBuilder.Object, services);
    }

    private ILettuceEncryptServiceBuilder CreateBuilder()
    {
        var services = new ServiceCollection();
        var mockBuilder = new Mock<ILettuceEncryptServiceBuilder>();
        mockBuilder.Setup(b => b.Services).Returns(services);
        return mockBuilder.Object;
    }

    private DirectoryInfo GetTempDir(string subName)
    {
        var path = Path.Combine(_tempPath, subName);
        Directory.CreateDirectory(path);
        return new DirectoryInfo(path);
    }

    // ScenarioId: SCN-4d7f7a5b
    [Fact]
    public void PersistDataToDirectory_HappyPath_ReturnsBuilderAndRegistersRepo()
    {
        // Arrange
        var (builder, services) = CreateBuilderWithServices();
        var dir = GetTempDir("happy");

        // Act
        var result = builder.PersistDataToDirectory(dir, "mypassword");

        // Assert: builder is returned and ICertificateRepository was registered
        Assert.Same(builder, result);

        var certRepoDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(ICertificateRepository));
        Assert.NotNull(certRepoDescriptor);
        Assert.Equal(ServiceLifetime.Singleton, certRepoDescriptor.Lifetime);
    }

    // ScenarioId: SCN-8e3b009c
    [Fact]
    public void PersistDataToDirectory_SameDirInstance_TrueBranch_ReturnsEarlyNoDuplicate()
    {
        // Arrange: use the SAME DirectoryInfo instance so RootDir.Equals(directory) is true
        // (DirectoryInfo does not override Equals; equality is reference-based)
        var (builder, services) = CreateBuilderWithServices();
        var dir = GetTempDir("same-dir-instance");

        // First call registers the repo
        builder.PersistDataToDirectory(dir, "samepassword");
        var countBefore = services.Count(d => d.ServiceType == typeof(ICertificateRepository));

        // Act: second call with THE SAME DirectoryInfo instance and same password → true branch → returns early
        var result = builder.PersistDataToDirectory(dir, "samepassword");

        // Assert: returns the builder and no duplicate was added
        Assert.Same(builder, result);
        var countAfter = services.Count(d => d.ServiceType == typeof(ICertificateRepository));
        Assert.Equal(countBefore, countAfter);
    }

    // ScenarioId: SCN-78124993
    [Fact]
    public void PersistDataToDirectory_DifferentDirInstances_FalseBranch_AddsNewRepo()
    {
        // Arrange: two DIFFERENT DirectoryInfo instances (different paths) so RootDir.Equals(directory) is false
        var (builder, services) = CreateBuilderWithServices();
        var dir1 = GetTempDir("dir-a");
        var dir2 = GetTempDir("dir-b");

        builder.PersistDataToDirectory(dir1, "pass1");
        var countBefore = services.Count(d => d.ServiceType == typeof(ICertificateRepository));

        // Act: second call for a different directory → false branch → a new repo is added
        var result = builder.PersistDataToDirectory(dir2, "pass2");

        // Assert: a new ICertificateRepository was added
        Assert.Same(builder, result);
        var countAfter = services.Count(d => d.ServiceType == typeof(ICertificateRepository));
        Assert.True(countAfter > countBefore,
            $"Expected more ICertificateRepository registrations after adding dir2; before={countBefore}, after={countAfter}");
    }

    // ScenarioId: SCN-1639b4b9
    [Fact]
    public void PersistDataToDirectory_SameDirDifferentPassword_ThrowsArgumentException()
    {
        // Arrange: register a repo with the same DirectoryInfo instance but with a different password
        var (builder, services) = CreateBuilderWithServices();
        var dir = GetTempDir("conflict-dir");

        builder.PersistDataToDirectory(dir, "original");

        // Act & Assert: same instance, different password → PfxPassword != pfxPassword → throws
        var ex = Assert.Throws<ArgumentException>(() =>
            builder.PersistDataToDirectory(dir, "different"));

        Assert.Equal(
            $"Another file system repo has been configured for {dir}, but with a different password.",
            ex.Message);
    }

    // ScenarioId: SCN-672d11b2
    [Fact]
    public void PersistDataToDirectory_SameDirSamePassword_DoesNotThrow_NoNewRegistration()
    {
        // Arrange: register a repo with the same DirectoryInfo instance and same password
        var (builder, services) = CreateBuilderWithServices();
        var dir = GetTempDir("no-conflict-dir");

        builder.PersistDataToDirectory(dir, "consistent");

        // Act: same instance, same password → PfxPassword != pfxPassword is FALSE → no exception, returns early
        var result = builder.PersistDataToDirectory(dir, "consistent");

        // Assert: no exception, builder returned, no duplicate registration
        Assert.Same(builder, result);
        var repoCount = services.Count(d => d.ServiceType == typeof(ICertificateRepository));
        Assert.Equal(1, repoCount);
    }

    // ScenarioId: SCN-052c07b1
    [Fact]
    public void PersistDataToDirectory_NullBuilder_ThrowsArgumentNullException()
    {
        // Arrange
        var dir = GetTempDir("null-builder");
        ILettuceEncryptServiceBuilder? builder = null;

        // Act & Assert
        var ex = Assert.Throws<ArgumentNullException>(() =>
            builder!.PersistDataToDirectory(dir, "pass"));

        Assert.Equal("builder", ex.ParamName);
    }

    // ScenarioId: SCN-8b73c48c
    [Fact]
    public void PersistDataToDirectory_NullDirectory_ThrowsArgumentNullException()
    {
        // Arrange
        var builder = CreateBuilder();
        DirectoryInfo? dir = null;

        // Act & Assert
        var ex = Assert.Throws<ArgumentNullException>(() =>
            builder.PersistDataToDirectory(dir!, "pass"));

        Assert.Equal("directory", ex.ParamName);
    }

    // ScenarioId: SCN-d8f9558d
    [Fact]
    public void PersistDataToDirectory_SameDirDifferentPassword_ThrowsArgumentException_WithExactMessage()
    {
        // Arrange
        var (builder, services) = CreateBuilderWithServices();
        var dir = GetTempDir("msg-check-dir");

        builder.PersistDataToDirectory(dir, "passwordA");

        // Act & Assert: verify the exact exception message
        var ex = Assert.Throws<ArgumentException>(() =>
            builder.PersistDataToDirectory(dir, "passwordB"));

        Assert.Equal(
            $"Another file system repo has been configured for {dir}, but with a different password.",
            ex.Message);
    }
}
