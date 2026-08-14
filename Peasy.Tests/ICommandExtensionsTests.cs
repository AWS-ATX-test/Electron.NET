using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Moq;
using Peasy;
using Peasy.Extensions;
using Peasy.Synchronous;
using Xunit;

namespace Peasy.Tests
{
    public class ICommandExtensionsTests
    {
        // ── helpers ────────────────────────────────────────────────────────────────

        /// <summary>
        /// A command that also implements ISupportCommandValidation and IRulesContainer.
        /// </summary>
        private class FullAsyncCommand : ICommand, ISupportCommandValidation, IRulesContainer
        {
            private readonly ICommandValidationResult _validationResult;
            private readonly IEnumerable<IRule> _rules;

            public FullAsyncCommand(ICommandValidationResult validationResult, IEnumerable<IRule> rules)
            {
                _validationResult = validationResult;
                _rules = rules;
            }

            public Task<ExecutionResult> ExecuteAsync() => Task.FromResult(new ExecutionResult { Success = true });

            Task<ICommandValidationResult> ISupportCommandValidation.ValidateAsync()
                => Task.FromResult(_validationResult);

            Task<IEnumerable<IRule>> IRulesContainer.GetRulesAsync()
                => Task.FromResult(_rules);
        }

        /// <summary>A bare ICommand that does NOT implement ISupportCommandValidation or IRulesContainer.</summary>
        private class BareAsyncCommand : ICommand
        {
            public Task<ExecutionResult> ExecuteAsync() => Task.FromResult(new ExecutionResult { Success = true });
        }

        /// <summary>A bare ICommand<T> that does NOT implement ISupportCommandValidation<T> or IRulesContainer.</summary>
        private class BareAsyncCommandT : ICommand<int>
        {
            public Task<ExecutionResult<int>> ExecuteAsync() => Task.FromResult(new ExecutionResult<int> { Success = true, Value = 42 });
        }

        private class FullAsyncCommandT : ICommand<int>, ISupportCommandValidation<int>, IRulesContainer
        {
            private readonly ICommandValidationResult<int> _validationResult;
            private readonly IEnumerable<IRule> _rules;

            public FullAsyncCommandT(ICommandValidationResult<int> validationResult, IEnumerable<IRule> rules)
            {
                _validationResult = validationResult;
                _rules = rules;
            }

            public Task<ExecutionResult<int>> ExecuteAsync() => Task.FromResult(new ExecutionResult<int> { Success = true, Value = 42 });

            Task<ICommandValidationResult<int>> ISupportCommandValidation<int>.ValidateAsync()
                => Task.FromResult(_validationResult);

            Task<IEnumerable<IRule>> IRulesContainer.GetRulesAsync()
                => Task.FromResult(_rules);
        }

        private class FullSyncCommand : ISynchronousCommand, ISupportSynchronousCommandValidation, ISynchronousRulesContainer
        {
            private readonly ISynchronousCommandValidationResult _validationResult;
            private readonly IEnumerable<ISynchronousRule> _rules;

            public FullSyncCommand(ISynchronousCommandValidationResult validationResult, IEnumerable<ISynchronousRule> rules)
            {
                _validationResult = validationResult;
                _rules = rules;
            }

            public ExecutionResult Execute() => new ExecutionResult { Success = true };

            ISynchronousCommandValidationResult ISupportSynchronousCommandValidation.Validate()
                => _validationResult;

            IEnumerable<ISynchronousRule> ISynchronousRulesContainer.GetRules()
                => _rules;
        }

        private class FullSyncCommandT : ISynchronousCommand<int>, ISupportSynchronousCommandValidation<int>, ISynchronousRulesContainer
        {
            private readonly ISynchronousCommandValidationResult<int> _validationResult;
            private readonly IEnumerable<ISynchronousRule> _rules;

            public FullSyncCommandT(ISynchronousCommandValidationResult<int> validationResult, IEnumerable<ISynchronousRule> rules)
            {
                _validationResult = validationResult;
                _rules = rules;
            }

            public ExecutionResult<int> Execute() => new ExecutionResult<int> { Success = true, Value = 42 };

            ISynchronousCommandValidationResult<int> ISupportSynchronousCommandValidation<int>.Validate()
                => _validationResult;

            IEnumerable<ISynchronousRule> ISynchronousRulesContainer.GetRules()
                => _rules;
        }

        private class BareSyncCommand : ISynchronousCommand
        {
            public ExecutionResult Execute() => new ExecutionResult { Success = true };
        }

        private class BareSyncCommandT : ISynchronousCommand<int>
        {
            public ExecutionResult<int> Execute() => new ExecutionResult<int> { Success = true, Value = 42 };
        }

        // ── ValidateAsync(ICommand) ────────────────────────────────────────────────

        // ScenarioId: SCN-730e9587
        [Fact]
        public async Task ValidateAsync_ICommand_HappyPath()
        {
            var mockResult = new Mock<ICommandValidationResult>();
            mockResult.Setup(r => r.CanContinue).Returns(true);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullAsyncCommand(mockResult.Object, Array.Empty<IRule>());

            var result = await command.ValidateAsync();

            Assert.NotNull(result);
            Assert.True(result.CanContinue);
        }

        [Fact]
        public async Task ValidateAsync_ICommand_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareAsyncCommand();
            var ex = await Assert.ThrowsAsync<InvalidCastException>(() => command.ValidateAsync());
            Assert.Contains("ISupportCommandValidation", ex.Message);
        }

        // ── ValidateAsync<T>(ICommand<T>) ──────────────────────────────────────────

        // ScenarioId: SCN-14bf9bb2
        [Fact]
        public async Task ValidateAsync_T_ICommandT_HappyPath()
        {
            var mockResult = new Mock<ICommandValidationResult<int>>();
            mockResult.Setup(r => r.CanContinue).Returns(true);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullAsyncCommandT(mockResult.Object, Array.Empty<IRule>());

            var result = await command.ValidateAsync();

            Assert.NotNull(result);
            Assert.True(result.CanContinue);
        }

        [Fact]
        public async Task ValidateAsync_T_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareAsyncCommandT();
            var ex = await Assert.ThrowsAsync<InvalidCastException>(() => command.ValidateAsync());
            Assert.Contains("ISupportCommandValidation", ex.Message);
        }

        // ── Validate(ISynchronousCommand) ─────────────────────────────────────────

        // ScenarioId: SCN-b9afa36c
        [Fact]
        public void Validate_ISynchronousCommand_HappyPath()
        {
            var mockResult = new Mock<ISynchronousCommandValidationResult>();
            mockResult.Setup(r => r.CanContinue).Returns(true);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullSyncCommand(mockResult.Object, Array.Empty<ISynchronousRule>());

            var result = command.Validate();

            Assert.NotNull(result);
            Assert.True(result.CanContinue);
        }

        [Fact]
        public void Validate_ISynchronousCommand_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareSyncCommand();
            var ex = Assert.Throws<InvalidCastException>(() => command.Validate());
            Assert.Contains("ISupportSynchronousCommandValidation", ex.Message);
        }

        // ── Validate<T>(ISynchronousCommand<T>) ───────────────────────────────────

        // ScenarioId: SCN-2ec5a25e
        [Fact]
        public void Validate_T_ISynchronousCommandT_HappyPath()
        {
            var mockResult = new Mock<ISynchronousCommandValidationResult<int>>();
            mockResult.Setup(r => r.CanContinue).Returns(true);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullSyncCommandT(mockResult.Object, Array.Empty<ISynchronousRule>());

            var result = command.Validate();

            Assert.NotNull(result);
            Assert.True(result.CanContinue);
        }

        [Fact]
        public void Validate_T_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareSyncCommandT();
            var ex = Assert.Throws<InvalidCastException>(() => command.Validate());
            Assert.Contains("ISupportSynchronousCommandValidation", ex.Message);
        }

        // ── GetRulesAsync(ICommand) ────────────────────────────────────────────────

        // ScenarioId: SCN-585ee939
        [Fact]
        public async Task GetRulesAsync_ICommand_HappyPath()
        {
            var mockRule = new Mock<IRule>();
            mockRule.Setup(r => r.IsValid).Returns(true);
            var rules = new IRule[] { mockRule.Object };

            var mockResult = new Mock<ICommandValidationResult>();
            mockResult.Setup(r => r.CanContinue).Returns(true);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullAsyncCommand(mockResult.Object, rules);

            var result = await command.GetRulesAsync();

            Assert.NotNull(result);
            Assert.Contains(mockRule.Object, result);
        }

        [Fact]
        public async Task GetRulesAsync_ICommand_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareAsyncCommand();
            var ex = await Assert.ThrowsAsync<InvalidCastException>(() => command.GetRulesAsync());
            Assert.Contains("IRulesContainer", ex.Message);
        }

        // ── GetRulesAsync<T>(ICommand<T>) ─────────────────────────────────────────

        // ScenarioId: SCN-d5ae54a2
        [Fact]
        public async Task GetRulesAsync_T_ICommandT_HappyPath()
        {
            var mockRule = new Mock<IRule>();
            mockRule.Setup(r => r.IsValid).Returns(true);
            var rules = new IRule[] { mockRule.Object };

            var mockResult = new Mock<ICommandValidationResult<int>>();
            mockResult.Setup(r => r.CanContinue).Returns(true);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullAsyncCommandT(mockResult.Object, rules);

            var result = await command.GetRulesAsync();

            Assert.NotNull(result);
            Assert.Contains(mockRule.Object, result);
        }

        [Fact]
        public async Task GetRulesAsync_T_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareAsyncCommandT();
            var ex = await Assert.ThrowsAsync<InvalidCastException>(() => command.GetRulesAsync());
            Assert.Contains("IRulesContainer", ex.Message);
        }

        // ── GetRules(ISynchronousCommand) ─────────────────────────────────────────

        // ScenarioId: SCN-4e7da165
        [Fact]
        public void GetRules_ISynchronousCommand_HappyPath()
        {
            var mockRule = new Mock<ISynchronousRule>();
            mockRule.Setup(r => r.IsValid).Returns(true);
            var rules = new ISynchronousRule[] { mockRule.Object };

            var mockResult = new Mock<ISynchronousCommandValidationResult>();
            var command = new FullSyncCommand(mockResult.Object, rules);

            var result = command.GetRules();

            Assert.NotNull(result);
            Assert.Contains(mockRule.Object, result);
        }

        [Fact]
        public void GetRules_ISynchronousCommand_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareSyncCommand();
            var ex = Assert.Throws<InvalidCastException>(() => command.GetRules());
            Assert.Contains("ISynchronousRulesContainer", ex.Message);
        }

        // ── GetRules<T>(ISynchronousCommand<T>) ───────────────────────────────────

        // ScenarioId: SCN-99f1ddb6
        [Fact]
        public void GetRules_T_ISynchronousCommandT_HappyPath()
        {
            var mockRule = new Mock<ISynchronousRule>();
            mockRule.Setup(r => r.IsValid).Returns(true);
            var rules = new ISynchronousRule[] { mockRule.Object };

            var mockResult = new Mock<ISynchronousCommandValidationResult<int>>();
            var command = new FullSyncCommandT(mockResult.Object, rules);

            var result = command.GetRules();

            Assert.NotNull(result);
            Assert.Contains(mockRule.Object, result);
        }

        [Fact]
        public void GetRules_T_ThrowsWhenCommandDoesNotImplementInterface()
        {
            var command = new BareSyncCommandT();
            var ex = Assert.Throws<InvalidCastException>(() => command.GetRules());
            Assert.Contains("ISynchronousRulesContainer", ex.Message);
        }

        // ── Standalone extension method overloads (no-argument tests) ─────────────

        // ScenarioId: SCN-3a8f591f
        [Fact]
        public async Task ValidateAsync_HappyPath_ReturnsValidationResult()
        {
            var mockResult = new Mock<ICommandValidationResult>();
            mockResult.Setup(r => r.CanContinue).Returns(false);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullAsyncCommand(mockResult.Object, Array.Empty<IRule>());

            var result = await ICommandExtensions.ValidateAsync(command);

            Assert.NotNull(result);
            Assert.False(result.CanContinue);
        }

        // ScenarioId: SCN-71268ead
        [Fact]
        public void Validate_HappyPath_ReturnsValidationResult()
        {
            var mockResult = new Mock<ISynchronousCommandValidationResult>();
            mockResult.Setup(r => r.CanContinue).Returns(false);
            mockResult.Setup(r => r.Errors).Returns(Array.Empty<System.ComponentModel.DataAnnotations.ValidationResult>());

            var command = new FullSyncCommand(mockResult.Object, Array.Empty<ISynchronousRule>());

            var result = ICommandExtensions.Validate(command);

            Assert.NotNull(result);
            Assert.False(result.CanContinue);
        }

        // ScenarioId: SCN-0739f312
        [Fact]
        public async Task GetRulesAsync_HappyPath_ReturnsRules()
        {
            var mockRule = new Mock<IRule>();
            var rules = new IRule[] { mockRule.Object };
            var mockResult = new Mock<ICommandValidationResult>();
            var command = new FullAsyncCommand(mockResult.Object, rules);

            var result = await ICommandExtensions.GetRulesAsync(command);

            Assert.NotNull(result);
            var ruleList = new List<IRule>(result);
            Assert.Equal(1, ruleList.Count);
        }

        // ScenarioId: SCN-b0d4485a
        [Fact]
        public void GetRules_HappyPath_ReturnsRules()
        {
            var mockRule = new Mock<ISynchronousRule>();
            var rules = new ISynchronousRule[] { mockRule.Object };
            var mockResult = new Mock<ISynchronousCommandValidationResult>();
            var command = new FullSyncCommand(mockResult.Object, rules);

            var result = ICommandExtensions.GetRules(command);

            Assert.NotNull(result);
            var ruleList = new List<ISynchronousRule>(result);
            Assert.Equal(1, ruleList.Count);
        }
    }
}
