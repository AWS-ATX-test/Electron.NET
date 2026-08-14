using System;
using System.Collections.Generic;
using System.Linq;
using Peasy;
using Peasy.Synchronous;
using Xunit;

namespace Peasy.Tests
{
    public class SynchronousRuleBaseTests
    {
        // ── Concrete helpers ──────────────────────────────────────────────────────

        private class PassingRule_1 : SynchronousRuleBase
        {
            protected override void OnValidate() { }
        }

        private class FailingRule_1 : SynchronousRuleBase
        {
            private readonly string _error;
            private readonly string _association;

            public FailingRule_1(string error = "error", string association = null)
            {
                _error = error;
                _association = association;
            }

            protected override void OnValidate()
            {
                if (_association != null)
                    Invalidate(_error, _association);
                else
                    Invalidate(_error);
            }
        }

        private class TrackingRule_1 : SynchronousRuleBase
        {
            public bool WasExecuted { get; private set; }

            protected override void OnValidate()
            {
                WasExecuted = true;
            }
        }

        // ── Execute: primary rule passes ──────────────────────────────────────────

        // ScenarioId: SCN-609364a3
        [Fact]
        public void Execute_HappyPath_ReturnsValidRuleInstance()
        {
            var rule = new PassingRule_1();
            var returned = rule.Execute();

            Assert.Same(rule, returned);
            Assert.True(rule.IsValid);
            Assert.Null(rule.ErrorMessage);
        }

        [Fact]
        public void Execute_ReturnsInvalid_WhenOnValidate_Invalidates()
        {
            var rule = new FailingRule_1("Primary rule failed");
            var returned = rule.Execute();

            Assert.Same(rule, returned);
            Assert.False(rule.IsValid);
            Assert.Equal("Primary rule failed", rule.ErrorMessage);
        }

        // ── Execute: _ifValidThenInvoke (called AFTER successors, always within if(IsValid) block)

        [Fact]
        public void Execute_IfValidCallback_InvokedWhenPrimaryPasses_NoSuccessors()
        {
            ISynchronousRule capturedArg = null;
            var rule = new PassingRule_1();
            rule.IfValidThenInvoke(r => capturedArg = r);

            rule.Execute();

            Assert.NotNull(capturedArg);
            Assert.Same(rule, capturedArg);
            Assert.True(rule.IsValid);
        }

        [Fact]
        public void Execute_IfValidCallback_NotInvoked_WhenPrimaryFails()
        {
            bool callbackInvoked = false;
            var rule = new FailingRule_1("fail");
            rule.IfValidThenInvoke(_ => callbackInvoked = true);

            rule.Execute();

            Assert.False(rule.IsValid);
            Assert.False(callbackInvoked);
        }

        [Fact]
        public void Execute_IfValidCallback_InvokedEvenWhenSuccessorFails()
        {
            // Per source: _ifValidThenInvoke is at the end of if(IsValid) block, AFTER successor loop.
            // It fires even if a successor invalidated the parent.
            bool validCallbackInvoked = false;
            var parent = new PassingRule_1();
            parent.IfValidThenValidate(new FailingRule_1("successor failed"));
            parent.IfValidThenInvoke(_ => validCallbackInvoked = true);

            parent.Execute();

            Assert.False(parent.IsValid);
            Assert.True(validCallbackInvoked); // still invoked!
        }

        // ── Execute: _ifInvalidThenInvoke (called both in successor-fail AND else branch)

        [Fact]
        public void Execute_IfInvalidCallback_InvokedWhenPrimaryFails()
        {
            ISynchronousRule capturedArg = null;
            var rule = new FailingRule_1("failed");
            rule.IfInvalidThenInvoke(r => capturedArg = r);

            rule.Execute();

            Assert.NotNull(capturedArg);
            Assert.Same(rule, capturedArg);
            Assert.False(rule.IsValid);
        }

        [Fact]
        public void Execute_IfInvalidCallback_NotInvoked_WhenPrimaryPasses_NoSuccessors()
        {
            bool callbackInvoked = false;
            var rule = new PassingRule_1();
            rule.IfInvalidThenInvoke(_ => callbackInvoked = true);

            rule.Execute();

            Assert.False(callbackInvoked);
            Assert.True(rule.IsValid);
        }

        [Fact]
        public void Execute_IfInvalidCallback_InvokedWhenSuccessorFails()
        {
            // Per source: _ifInvalidThenInvoke is called inside the inner foreach
            // immediately when a successor fails.
            ISynchronousRule capturedArg = null;
            var parent = new PassingRule_1();
            parent.IfValidThenValidate(new FailingRule_1("Successor failed"));
            parent.IfInvalidThenInvoke(r => capturedArg = r);

            parent.Execute();

            Assert.NotNull(capturedArg);
            Assert.Same(parent, capturedArg);
            Assert.False(parent.IsValid);
        }

        // ── Execute: successor propagation ───────────────────────────────────────

        [Fact]
        public void Execute_PropagatesInvalid_WhenSuccessorRuleFails()
        {
            var parent = new PassingRule_1();
            parent.IfValidThenValidate(new FailingRule_1("Successor failed", "SuccessorField"));

            var returned = parent.Execute();

            Assert.Same(parent, returned);
            Assert.False(parent.IsValid);
            Assert.Equal("Successor failed", parent.ErrorMessage);
            Assert.Equal("SuccessorField", parent.Association);
        }

        [Fact]
        public void Execute_DoesNotPropagateInvalid_WhenSuccessorRulePasses()
        {
            var parent = new PassingRule_1();
            parent.IfValidThenValidate(new PassingRule_1());

            var returned = parent.Execute();

            Assert.Same(parent, returned);
            Assert.True(parent.IsValid);
            Assert.Null(parent.ErrorMessage);
        }

        [Fact]
        public void Execute_SuccessorSkipped_WhenPrimaryFails()
        {
            var parent = new FailingRule_1("Primary failed");
            var successor = new TrackingRule_1();
            parent.IfValidThenValidate(successor);

            parent.Execute();

            Assert.False(parent.IsValid);
            Assert.False(successor.WasExecuted);
        }

        // ── Execute: early exit ───────────────────────────────────────────────────

        [Fact]
        public void Execute_BreaksOutOfSuccessorGroups_WhenInvalidated()
        {
            var parent = new PassingRule_1();
            var secondGroupRule = new TrackingRule_1();

            parent.IfValidThenValidate(new FailingRule_1("Group1 failed"));
            parent.IfValidThenValidate(secondGroupRule);

            parent.Execute();

            Assert.False(parent.IsValid);
            Assert.Equal("Group1 failed", parent.ErrorMessage);
            Assert.False(secondGroupRule.WasExecuted);
        }

        [Fact]
        public void Execute_ContinuesToNextSuccessorGroup_WhenFirstGroupPasses()
        {
            var parent = new PassingRule_1();
            var group1Rule = new TrackingRule_1();
            var group2Rule = new TrackingRule_1();

            parent.IfValidThenValidate(group1Rule);
            parent.IfValidThenValidate(group2Rule);

            parent.Execute();

            Assert.True(parent.IsValid);
            Assert.True(group1Rule.WasExecuted);
            Assert.True(group2Rule.WasExecuted);
        }

        [Fact]
        public void Execute_InnerForeach_BreaksAfterFirstFailingRuleInGroup()
        {
            var parent = new PassingRule_1();
            var failingRule = new FailingRule_1("fail");
            var afterFailing = new TrackingRule_1();

            parent.IfValidThenValidate(failingRule, afterFailing);
            parent.Execute();

            Assert.False(parent.IsValid);
            Assert.False(afterFailing.WasExecuted);
        }

        [Fact]
        public void Execute_InnerForeach_ExecutesAllRulesInSuccessorGroup_WhenAllPass()
        {
            var parent = new PassingRule_1();
            var r1 = new TrackingRule_1();
            var r2 = new TrackingRule_1();
            var r3 = new TrackingRule_1();

            parent.IfValidThenValidate(r1, r2, r3);
            parent.Execute();

            Assert.True(r1.WasExecuted);
            Assert.True(r2.WasExecuted);
            Assert.True(r3.WasExecuted);
            Assert.True(parent.IsValid);
        }

        // ── IfValidThenValidate ───────────────────────────────────────────────────

        // ScenarioId: SCN-0e11b59e
        [Fact]
        public void IfValidThenValidate_HappyPath_AddsSuccessorAndReturnsSelf()
        {
            var rule = new PassingRule_1();
            var successor = new TrackingRule_1();

            var returned = rule.IfValidThenValidate(successor);

            Assert.Same(rule, returned);
            var successors = rule.GetSuccessors().ToList();
            Assert.Equal(1, successors.Count);

            rule.Execute();
            Assert.True(successor.WasExecuted);
        }

        // ── IfValidThenInvoke ─────────────────────────────────────────────────────

        // ScenarioId: SCN-2519018f
        [Fact]
        public void IfValidThenInvoke_HappyPath_CallbackInvokedOnValidRule()
        {
            ISynchronousRule received = null;
            var rule = new PassingRule_1();
            var returned = rule.IfValidThenInvoke(r => received = r);

            Assert.Same(rule, returned);
            rule.Execute();
            Assert.NotNull(received);
            Assert.Same(rule, received);
        }

        // ── IfInvalidThenInvoke ───────────────────────────────────────────────────

        // ScenarioId: SCN-840dbaa3
        [Fact]
        public void IfInvalidThenInvoke_HappyPath_CallbackInvokedOnInvalidRule()
        {
            ISynchronousRule received = null;
            var rule = new FailingRule_1("bad");
            var returned = rule.IfInvalidThenInvoke(r => received = r);

            Assert.Same(rule, returned);
            rule.Execute();
            Assert.NotNull(received);
            Assert.Same(rule, received);
        }

        // ── GetSuccessors ─────────────────────────────────────────────────────────

        // ScenarioId: SCN-4be4d0d8
        [Fact]
        public void GetSuccessors_HappyPath_ReturnsRegisteredSuccessors()
        {
            var rule = new PassingRule_1();
            Assert.Empty(rule.GetSuccessors());

            rule.IfValidThenValidate(new PassingRule_1());
            var successors = rule.GetSuccessors().ToList();
            Assert.Equal(1, successors.Count);
            Assert.NotNull(successors[0]);
        }
    }
}
