using System;
using System.Collections.Generic;
using Moq;
using Peasy;
using Peasy.Synchronous;
using Xunit;

namespace Peasy.Tests
{
    // ── Domain objects — must be public/internal to satisfy new() constraint ────

    public class SyncServiceBaseTestEntity : IDomainObject<int>
    {
        public int ID { get; set; }
    }

    // ── Concrete service ──────────────────────────────────────────────────────────

    public class TestSyncServiceImpl : SynchronousServiceBase<SyncServiceBaseTestEntity, int>
    {
        public TestSyncServiceImpl(ISynchronousDataProxy<SyncServiceBaseTestEntity, int> dataProxy) : base(dataProxy) { }
    }

    public class SynchronousServiceBaseTests
    {
        // ── Test helpers ──────────────────────────────────────────────────────────

        private static (TestSyncServiceImpl service, Mock<ISynchronousDataProxy<SyncServiceBaseTestEntity, int>> proxy) CreateSut()
        {
            var proxy = new Mock<ISynchronousDataProxy<SyncServiceBaseTestEntity, int>>();
            proxy.Setup(p => p.GetByID(It.IsAny<int>()))
                 .Returns(new SyncServiceBaseTestEntity { ID = 1 });
            proxy.Setup(p => p.GetAll())
                 .Returns(new List<SyncServiceBaseTestEntity>
                 {
                     new SyncServiceBaseTestEntity { ID = 1 },
                     new SyncServiceBaseTestEntity { ID = 2 }
                 });
            proxy.Setup(p => p.Insert(It.IsAny<SyncServiceBaseTestEntity>()))
                 .Returns(new SyncServiceBaseTestEntity { ID = 99 });
            proxy.Setup(p => p.Update(It.IsAny<SyncServiceBaseTestEntity>()))
                 .Returns(new SyncServiceBaseTestEntity { ID = 55 });
            proxy.Setup(p => p.Delete(It.IsAny<int>()));

            var service = new TestSyncServiceImpl(proxy.Object);
            return (service, proxy);
        }

        // ScenarioId: SCN-68b2b344
        [Fact]
        public void GetByIDCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();

            var command = service.GetByIDCommand(1);

            Assert.NotNull(command);
            var result = command.Execute();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal(1, result.Value.ID);
        }

        // ScenarioId: SCN-832a60b0
        [Fact]
        public void GetAllCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();

            var command = service.GetAllCommand();

            Assert.NotNull(command);
            var result = command.Execute();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
        }

        // ScenarioId: SCN-999cda77
        [Fact]
        public void InsertCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();
            var entity = new SyncServiceBaseTestEntity { ID = 0 };

            var command = service.InsertCommand(entity);

            Assert.NotNull(command);
            var result = command.Execute();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal(99, result.Value.ID);
        }

        // ScenarioId: SCN-88c0cc7c
        [Fact]
        public void UpdateCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();
            var entity = new SyncServiceBaseTestEntity { ID = 55 };

            var command = service.UpdateCommand(entity);

            Assert.NotNull(command);
            var result = command.Execute();
            Assert.NotNull(result);
            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal(55, result.Value.ID);
        }

        // ScenarioId: SCN-fefb44ca
        [Fact]
        public void DeleteCommand_HappyPath_ReturnsCommandThatExecutesSuccessfully()
        {
            var (service, proxy) = CreateSut();

            var command = service.DeleteCommand(1);

            Assert.NotNull(command);
            var result = command.Execute();
            Assert.NotNull(result);
            Assert.True(result.Success);
            proxy.Verify(p => p.Delete(It.Is<int>(id => id == 1)), Times.Once);
        }

        [Fact]
        public void Constructor_SetsDataProxy_CommandCanBeObtained()
        {
            var proxy = new Mock<ISynchronousDataProxy<SyncServiceBaseTestEntity, int>>();
            var service = new TestSyncServiceImpl(proxy.Object);

            var getByIdCommand = service.GetByIDCommand(42);
            var getAllCommand = service.GetAllCommand();

            Assert.NotNull(getByIdCommand);
            Assert.NotNull(getAllCommand);
        }
    }
}
