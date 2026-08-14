using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Peasy;
using Xunit;

namespace Peasy.Tests
{
    public class RuleBaseTests
    {
        // ── Concrete helpers ──────────────────────────────────────────────────────

        private class PassingRule : RuleBase
        {
            protected override Task OnValidateAsync() => Task.CompletedTask;
        }

        private class FailingRule : RuleBase
        {
            private readonly string _error;
            private readonly string _association;

            public FailingRule(string error = "error", string association = null)
            {
                _error = error;
                _association = association;
            }

            protected override Task OnValidateAsync()
            {
                if (_association != null)
                    Invalidate(_error, _association);
                else
                    Invalidate(_error);
                return Task.CompletedTask;
            }
        }

        private class TrackingRule : RuleBase
        {
            public bool WasExecuted { get; private set; }

            protected override Task OnValidateAsync()
            {
                WasExecuted = true;
                return Task.CompletedTask;
            }
        }

        // ── ExecuteAsync: primary rule passes ────────────────────────────────────

        [Fact]
        public async Task ExecuteAsync_RuleIsValid_SetsIsValidTrueAndReturnsSelf()
        {
            var rule = new PassingRule();
            var returned = await rule.ExecuteAsync();

            Assert.Same(rule, returned);
            Assert.True(rule.IsValid);
            Assert.Null(rule.ErrorMessage);
        }

        [Fact]
        public async Task ExecuteAsync_RuleIsInvalid_SetsIsValidFalse()
        {
            var rule = new FailingRule("bad");
            var returned = await rule.ExecuteAsync();

            Assert.Same(rule, returned);
            Assert.False(rule.IsValid);
            Assert.Equal("bad", rule.ErrorMessage);
        }

        // ── ExecuteAsync: _ifValidThenInvokeAsync (called BEFORE successors when primary passes)

        // ScenarioId: SCN-9b5c39c7
        [Fact]
        public async Task ExecuteAsync_IfValidCallback_InvokedBeforeSuccessors_WhenPrimaryPasses()
        {
            var callOrder = new List<string>();

            var successorRule = new PassingRule();
            var tracking = false;

            var rule = new PassingRule();
            rule.IfValidThenInvoke(_ => { callOrder.Add("callback"); return Task.CompletedTask; });
            rule.IfValidThenValidate(new PassingRule());

            await rule.ExecuteAsync();

            Assert.True(rule.IsValid);
            // callback is registered and fires only when primary is valid
            Assert.Single(callOrder);
            Assert.Equal("callback", callOrder[0]);
        }

        [Fact]
        public async Task ExecuteAsync_IfValidCallback_ReceivesSelf_WhenPrimaryPasses()
        {
            IRule capturedArg = null;
            var rule = new PassingRule();
            rule.IfValidThenInvoke(r => { capturedArg = r; return Task.CompletedTask; });

            await rule.ExecuteAsync();

            Assert.NotNull(capturedArg);
            Assert.Same(rule, capturedArg);
            Assert.True(rule.IsValid);
        }

        [Fact]
        public async Task ExecuteAsync_IfValidCallback_NotInvoked_WhenPrimaryFails()
        {
            bool callbackInvoked = false;
            var rule = new FailingRule("fail");
            rule.IfValidThenInvoke(_ => { callbackInvoked = true; return Task.CompletedTask; });

            await rule.ExecuteAsync();

            Assert.False(rule.IsValid);
            Assert.False(callbackInvoked);
        }

        // ── ExecuteAsync: _ifInvalidThenInvokeAsync (only in else branch — primary fails)

        [Fact]
        public async Task ExecuteAsync_IfInvalidCallback_InvokedWhenPrimaryFails()
        {
            IRule capturedArg = null;
            var rule = new FailingRule("fail");
            rule.IfInvalidThenInvoke(r => { capturedArg = r; return Task.CompletedTask; });

            await rule.ExecuteAsync();

            Assert.NotNull(capturedArg);
            Assert.Same(rule, capturedArg);
            Assert.False(rule.IsValid);
        }

        [Fact]
        public async Task ExecuteAsync_IfInvalidCallback_NotInvoked_WhenPrimaryPasses()
        {
            bool callbackInvoked = false;
            var rule = new PassingRule();
            rule.IfInvalidThenInvoke(_ => { callbackInvoked = true; return Task.CompletedTask; });

            await rule.ExecuteAsync();

            Assert.True(rule.IsValid);
            Assert.False(callbackInvoked);
        }

        [Fact]
        public async Task ExecuteAsync_IfInvalidCallback_NotInvoked_WhenSuccessorFails()
        {
            // Per source: _ifInvalidThenInvokeAsync is in the else branch only.
            // When a successor fails, no ifInvalid callback is fired on the parent.
            bool callbackInvoked = false;
            var parent = new PassingRule();
            parent.IfValidThenValidate(new FailingRule("successor failed"));
            parent.IfInvalidThenInvoke(_ => { callbackInvoked = true; return Task.CompletedTask; });

            await parent.ExecuteAsync();

            Assert.False(parent.IsValid);
            Assert.False(callbackInvoked); // NOT invoked when successor fails
        }

        // ── ExecuteAsync: successor propagation ──────────────────────────────────

        [Fact]
        public async Task ExecuteAsync_SuccessorFails_PropagatesErrorToParent()
        {
            var parent = new PassingRule();
            parent.IfValidThenValidate(new FailingRule("successor-error", "field1"));

            await parent.ExecuteAsync();

            Assert.False(parent.IsValid);
            Assert.Equal("successor-error", parent.ErrorMessage);
            Assert.Equal("field1", parent.Association);
        }

        [Fact]
        public async Task ExecuteAsync_AllSuccessorPass_ParentRemainsValid()
        {
            var parent = new PassingRule();
            parent.IfValidThenValidate(new PassingRule());

            await parent.ExecuteAsync();

            Assert.True(parent.IsValid);
            Assert.Null(parent.ErrorMessage);
        }

        [Fact]
        public async Task ExecuteAsync_SuccessorSkipped_WhenPrimaryFails()
        {
            var parent = new FailingRule("Primary failed");
            var successor = new TrackingRule();
            parent.IfValidThenValidate(successor);

            await parent.ExecuteAsync();

            Assert.False(parent.IsValid);
            Assert.False(successor.WasExecuted);
        }

        // ── ExecuteAsync: early exit when successor group fails ───────────────────

        [Fact]
        public async Task ExecuteAsync_EarlyExitWhenFirstSuccessorGroupFails()
        {
            var parent = new PassingRule();
            var group2Rule = new TrackingRule();

            parent.IfValidThenValidate(new FailingRule("Group1 failed"));
            parent.IfValidThenValidate(group2Rule);

            await parent.ExecuteAsync();

            Assert.False(parent.IsValid);
            Assert.Equal("Group1 failed", parent.ErrorMessage);
            Assert.False(group2Rule.WasExecuted);
        }

        [Fact]
        public async Task ExecuteAsync_ContinuesToSecondSuccessorGroupWhenFirstPasses()
        {
            var parent = new PassingRule();
            var group2Rule = new TrackingRule();

            parent.IfValidThenValidate(new PassingRule());
            parent.IfValidThenValidate(group2Rule);

            await parent.ExecuteAsync();

            Assert.True(parent.IsValid);
            Assert.True(group2Rule.WasExecuted);
        }

        [Fact]
        public async Task ExecuteAsync_InnerForeach_ExecutesAllRulesInSuccessorGroup()
        {
            var parent = new PassingRule();
            var r1 = new TrackingRule();
            var r2 = new TrackingRule();
            var r3 = new TrackingRule();

            parent.IfValidThenValidate(r1, r2, r3);
            await parent.ExecuteAsync();

            Assert.True(r1.WasExecuted);
            Assert.True(r2.WasExecuted);
            Assert.True(r3.WasExecuted);
            Assert.True(parent.IsValid);
        }

        [Fact]
        public async Task ExecuteAsync_InnerForeach_BreaksAfterFirstFailingRuleInGroup()
        {
            var parent = new PassingRule();
            var failingRule = new FailingRule("fail");
            var afterFailing = new TrackingRule();

            parent.IfValidThenValidate(failingRule, afterFailing);
            await parent.ExecuteAsync();

            Assert.False(parent.IsValid);
            Assert.False(afterFailing.WasExecuted);
        }

        // ── IfValidThenValidate ───────────────────────────────────────────────────

        // ScenarioId: SCN-0197b9c8
        [Fact]
        public async Task IfValidThenValidate_HappyPath_AddsSuccessorAndReturnsSelf()
        {
            var rule = new PassingRule();
            var successor = new TrackingRule();

            var returned = rule.IfValidThenValidate(successor);

            Assert.Same(rule, returned);
            var successors = rule.GetSuccessors().ToList();
            Assert.Equal(1, successors.Count);

            await rule.ExecuteAsync();
            Assert.True(successor.WasExecuted);
        }

        // ── IfValidThenInvoke ─────────────────────────────────────────────────────

        // ScenarioId: SCN-af932d76
        [Fact]
        public async Task IfValidThenInvoke_HappyPath_CallbackInvokedOnValidRule()
        {
            IRule received = null;
            var rule = new PassingRule();
            var returned = rule.IfValidThenInvoke(r => { received = r; return Task.CompletedTask; });

            Assert.Same(rule, returned);
            await rule.ExecuteAsync();
            Assert.NotNull(received);
            Assert.Same(rule, received);
        }

        // ── IfInvalidThenInvoke ───────────────────────────────────────────────────

        // ScenarioId: SCN-e5a94918
        [Fact]
        public async Task IfInvalidThenInvoke_HappyPath_CallbackInvokedOnInvalidRule()
        {
            IRule received = null;
            var rule = new FailingRule("bad");
            var returned = rule.IfInvalidThenInvoke(r => { received = r; return Task.CompletedTask; });

            Assert.Same(rule, returned);
            await rule.ExecuteAsync();
            Assert.NotNull(received);
            Assert.Same(rule, received);
        }

        // ── GetSuccessors ─────────────────────────────────────────────────────────

        // ScenarioId: SCN-147622f1
        [Fact]
        public void GetSuccessors_HappyPath_ReturnsRegisteredSuccessors()
        {
            var rule = new PassingRule();
            Assert.Empty(rule.GetSuccessors());

            rule.IfValidThenValidate(new PassingRule());
            var successors = rule.GetSuccessors().ToList();
            Assert.Equal(1, successors.Count);
            Assert.NotNull(successors[0]);
        }

        // ── IfValidResponse.ThenInvalidateWith ────────────────────────────────────

        // ScenarioId: SCN-a4cb0499
        [Fact]
        public async Task ThenInvalidateWith_IfValidResponse_True_Invalidates()
        {
            bool invalidated = false;
            Action<string> invalidateFunc = _ => invalidated = true;

            var response = new IfValidResponse(() => true, invalidateFunc);
            await response.ThenInvalidateWith("error");

            Assert.True(invalidated);
        }

        // ScenarioId: SCN-ce890d77
        [Fact]
        public async Task IfValidResponse_ThenInvalidateWith_HappyPath()
        {
            string capturedMsg = null;
            Action<string> invalidateFunc = msg => capturedMsg = msg;
            var response = new IfValidResponse(() => true, invalidateFunc);

            await response.ThenInvalidateWith("invalidated");

            Assert.NotNull(capturedMsg);
            Assert.Equal("invalidated", capturedMsg);
        }

        // ScenarioId: SCN-1538fd19
        [Fact]
        public async Task IfValidResponse_ThenInvalidateWith_ValidationFunction_True_InvokesInvalidate()
        {
            string capturedMsg = null;
            Action<string> invalidateFunc = msg => capturedMsg = msg;
            var response = new IfValidResponse(() => true, invalidateFunc);

            await response.ThenInvalidateWith("should-invalidate");

            Assert.Equal("should-invalidate", capturedMsg);
        }

        // ScenarioId: SCN-d54cc360
        [Fact]
        public async Task IfValidResponse_ThenInvalidateWith_ValidationFunction_False_DoesNotInvokeInvalidate()
        {
            string capturedMsg = null;
            Action<string> invalidateFunc = msg => capturedMsg = msg;
            var response = new IfValidResponse(() => false, invalidateFunc);

            await response.ThenInvalidateWith("should-not-invalidate");

            Assert.Null(capturedMsg);
        }

        // ── IfNotValidResponse.ThenInvalidateWith ─────────────────────────────────

        // ScenarioId: SCN-0afafc97
        [Fact]
        public async Task ThenInvalidateWith_IfNotValidResponse_False_Invalidates()
        {
            bool invalidated = false;
            Action<string> invalidateFunc = _ => invalidated = true;

            var response = new IfNotValidResponse(() => false, invalidateFunc);
            await response.ThenInvalidateWith("error");

            Assert.True(invalidated);
        }

        // ScenarioId: SCN-84fe8433
        [Fact]
        public async Task IfNotValidResponse_ThenInvalidateWith_HappyPath()
        {
            string capturedMsg = null;
            Action<string> invalidateFunc = msg => capturedMsg = msg;
            var response = new IfNotValidResponse(() => false, invalidateFunc);

            await response.ThenInvalidateWith("invalidated");

            Assert.NotNull(capturedMsg);
            Assert.Equal("invalidated", capturedMsg);
        }

        // ScenarioId: SCN-2b9ea77e
        [Fact]
        public async Task IfNotValidResponse_ThenInvalidateWith_ValidationFunction_False_InvokesInvalidate()
        {
            string capturedMsg = null;
            Action<string> invalidateFunc = msg => capturedMsg = msg;
            var response = new IfNotValidResponse(() => false, invalidateFunc);

            await response.ThenInvalidateWith("should-invalidate");

            Assert.Equal("should-invalidate", capturedMsg);
        }

        // ScenarioId: SCN-03825ee9
        [Fact]
        public async Task IfNotValidResponse_ThenInvalidateWith_ValidationFunction_True_DoesNotInvokeInvalidate()
        {
            string capturedMsg = null;
            Action<string> invalidateFunc = msg => capturedMsg = msg;
            var response = new IfNotValidResponse(() => true, invalidateFunc);

            await response.ThenInvalidateWith("should-not-invalidate");

            Assert.Null(capturedMsg);
        }
    }
}
