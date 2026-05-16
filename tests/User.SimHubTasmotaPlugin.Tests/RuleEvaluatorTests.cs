using Xunit;

namespace User.SimHubTasmotaPlugin.Tests
{
    public class RuleEvaluatorTests
    {
        [Fact]
        public void EvaluatesIntegerFlagsAsBooleans()
        {
            RuleEvaluator evaluator = new RuleEvaluator();
            RuleDefinition rule = new RuleDefinition
            {
                SourcePropertyName = nameof(TelemetrySample.EngineIgnitionOn),
                Operator = RuleOperator.Equals,
                CompareValue = "true"
            };

            RuleEvaluation result = evaluator.Evaluate(rule, new TelemetrySample { EngineIgnitionOn = 1 });

            Assert.True(result.Success);
            Assert.True(result.IsMatch);
        }

        [Fact]
        public void EvaluatesNumericComparisons()
        {
            RuleEvaluator evaluator = new RuleEvaluator();
            RuleDefinition rule = new RuleDefinition
            {
                SourcePropertyName = nameof(TelemetrySample.SpeedKmh),
                Operator = RuleOperator.GreaterThan,
                CompareValue = "80"
            };

            RuleEvaluation result = evaluator.Evaluate(rule, new TelemetrySample { SpeedKmh = 91.5 });

            Assert.True(result.Success);
            Assert.True(result.IsMatch);
        }

        [Fact]
        public void RejectsInvalidOperatorForStringComparison()
        {
            RuleEvaluator evaluator = new RuleEvaluator();
            RuleDefinition rule = new RuleDefinition
            {
                SourcePropertyName = nameof(TelemetrySample.Gear),
                Operator = RuleOperator.GreaterThan,
                CompareValue = "2"
            };

            RuleEvaluation result = evaluator.Evaluate(rule, new TelemetrySample { Gear = "3" });

            Assert.False(result.Success);
        }

        private class TelemetrySample
        {
            public int EngineIgnitionOn { get; set; }
            public double SpeedKmh { get; set; }
            public string Gear { get; set; }
        }
    }
}
