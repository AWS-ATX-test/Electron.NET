using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Moq;
using Peasy;
using Xunit;

namespace Peasy.Tests
{
    // ── Domain objects — must be public/internal to satisfy new() constraint ────

    public class ServiceBaseTestEntity : IDomainObject<int>
    {
        public int ID { get; set; }
    }

    // ── Concrete service ──────────────────────────────────────────────────────────

    public class TestServiceImpl : ServiceBase<ServiceBaseTestEntity, int>
    {
        public TestServiceImpl(IDataProxy<ServiceBaseTestEntity, int> dataProxy) : base(dataProxy) { }
    }

    public class ServiceBaseTests
    {
        // ── Test helpers ──────────────────────────────────────────────────────────

        private static (TestServiceImpl service, Mock<IDataProxy<ServiceBaseTestEntity, int>> proxy) CreateSut()
        {
            var proxy = new Mock<IDataProxy<ServiceBaseTestEntity, int>>();
            proxy.Setup(p => p.GetByIDAsync(It.IsAny<int>()))
                 .ReturnsAsync(new ServiceBaseTestEntity { ID = 1 });
            proxy.Setup(p => p.GetAllAsync())
                 .ReturnsAsync(new List<ServiceBaseTestEntity>
                 {
                     new ServiceBaseTestEntity { ID = 1 },
                     new ServiceBaseTestEntity { ID = 2 }
                 });
            proxy.Setup(p => p.InsertAsync(It.IsAny<ServiceBaseTestEntity>()))
                 .ReturnsAsync(new ServiceBaseTestEntity { ID = 99 });
            proxy.Setup(p => p.UpdateAsync(It.IsAny<ServiceBaseTestEntity>()))
                 .ReturnsAsync(new ServiceBaseTestEntity { ID = 55 });
            proxy.Setup(p => p.DeleteAsync(It.IsAny<int>()))
                 .Returns(Task.CompletedTask);

            var service = new TestServiceImpl(proxy.Object);
            return (service, proxy);
        }

        // ScenarioId: SCN-69a7c4a0
        [Fact]
        public async Task GetByIDCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();

            var command = service.GetByIDCommand(1);

            Assert.NotNull(command);
            var result = await command.ExecuteAsync();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal(1, result.Value.ID);
        }

        // ScenarioId: SCN-a3636a82
        [Fact]
        public async Task GetAllCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();

            var command = service.GetAllCommand();

            Assert.NotNull(command);
            var result = await command.ExecuteAsync();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
        }

        // ScenarioId: SCN-3eeb6404
        [Fact]
        public async Task InsertCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();
            var entity = new ServiceBaseTestEntity { ID = 0 };

            var command = service.InsertCommand(entity);

            Assert.NotNull(command);
            var result = await command.ExecuteAsync();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal(99, result.Value.ID);
        }

        // ScenarioId: SCN-5c576ed3
        [Fact]
        public async Task UpdateCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();
            var entity = new ServiceBaseTestEntity { ID = 55 };

            var command = service.UpdateCommand(entity);

            Assert.NotNull(command);
            var result = await command.ExecuteAsync();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal(55, result.Value.ID);
        }

        // ScenarioId: SCN-d4b9b35b
        [Fact]
        public async Task DeleteCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();

            var command = service.DeleteCommand(1);

            Assert.NotNull(command);
            var result = await command.ExecuteAsync();
            Assert.NotNull(result);
            Assert.True(result.Success);
            proxy.Verify(p => p.DeleteAsync(It.Is<int>(id => id == 1)), Times.Once);
        }

        [Fact]
        public void Constructor_SetsDataProxy_CommandCanBeObtained()
        {
            var proxy = new Mock<IDataProxy<ServiceBaseTestEntity, int>>();
            var service = new TestServiceImpl(proxy.Object);

            var getByIdCommand = service.GetByIDCommand(42);
            var getAllCommand = service.GetAllCommand();

            Assert.NotNull(getByIdCommand);
            Assert.NotNull(getAllCommand);
        }
    }
}
