using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;

namespace User.SimHubTasmotaPlugin
{
    public class RuleEvaluator
    {
        private readonly ConcurrentDictionary<string, Func<object, object>> _accessors = new ConcurrentDictionary<string, Func<object, object>>();

        public RuleEvaluation Evaluate(RuleDefinition rule, object telemetry)
        {
            if (rule == null)
            {
                return RuleEvaluation.Failed("Rule is null.");
            }

            if (telemetry == null)
            {
                return RuleEvaluation.Failed("Telemetry is null.");
            }

            if (string.IsNullOrWhiteSpace(rule.SourcePropertyName))
            {
                return RuleEvaluation.Failed("Source property is empty.");
            }

            Func<object, object> accessor = GetAccessor(telemetry.GetType(), rule.SourcePropertyName);
            if (accessor == null)
            {
                return RuleEvaluation.Failed("Unknown source property: " + rule.SourcePropertyName);
            }

            object value;
            try
            {
                value = accessor(telemetry);
            }
            catch (Exception ex)
            {
                return RuleEvaluation.Failed("Could not read " + rule.SourcePropertyName + ": " + ex.Message);
            }

            return Compare(value, rule.Operator, rule.CompareValue);
        }

        private Func<object, object> GetAccessor(Type sourceType, string propertyName)
        {
            string key = sourceType.FullName + "|" + propertyName;
            Func<object, object> cached;
            if (_accessors.TryGetValue(key, out cached))
            {
                return cached;
            }

            PropertyInfo property = sourceType.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
            if (property == null || property.GetIndexParameters().Length != 0 || !property.CanRead)
            {
                return null;
            }

            Func<object, object> accessor = source => property.GetValue(source, null);
            return _accessors.GetOrAdd(key, accessor);
        }

        private static RuleEvaluation Compare(object value, RuleOperator op, string compareValue)
        {
            if (value == null)
            {
                return RuleEvaluation.Matched(op == RuleOperator.NotEquals && !string.IsNullOrWhiteSpace(compareValue));
            }

            Type valueType = Nullable.GetUnderlyingType(value.GetType()) ?? value.GetType();
            if (valueType == typeof(string))
            {
                return CompareString(Convert.ToString(value, CultureInfo.InvariantCulture), op, compareValue);
            }

            bool boolValue;
            if (TryConvertToBool(value, out boolValue))
            {
                bool compareBool;
                if (TryParseBool(compareValue, out compareBool))
                {
                    return CompareBool(boolValue, op, compareBool);
                }
            }

            double number;
            double compareNumber;
            if (TryConvertToDouble(value, out number) && double.TryParse(compareValue, NumberStyles.Float, CultureInfo.InvariantCulture, out compareNumber))
            {
                return CompareNumber(number, op, compareNumber);
            }

            return CompareString(Convert.ToString(value, CultureInfo.InvariantCulture), op, compareValue);
        }

        private static RuleEvaluation CompareBool(bool value, RuleOperator op, bool compare)
        {
            switch (op)
            {
                case RuleOperator.Equals:
                    return RuleEvaluation.Matched(value == compare);
                case RuleOperator.NotEquals:
                    return RuleEvaluation.Matched(value != compare);
                default:
                    return RuleEvaluation.Failed("Operator " + op + " is not valid for boolean values.");
            }
        }

        private static RuleEvaluation CompareNumber(double value, RuleOperator op, double compare)
        {
            switch (op)
            {
                case RuleOperator.Equals:
                    return RuleEvaluation.Matched(Math.Abs(value - compare) < 0.000001);
                case RuleOperator.NotEquals:
                    return RuleEvaluation.Matched(Math.Abs(value - compare) >= 0.000001);
                case RuleOperator.LessThan:
                    return RuleEvaluation.Matched(value < compare);
                case RuleOperator.LessThanOrEqual:
                    return RuleEvaluation.Matched(value <= compare);
                case RuleOperator.GreaterThan:
                    return RuleEvaluation.Matched(value > compare);
                case RuleOperator.GreaterThanOrEqual:
                    return RuleEvaluation.Matched(value >= compare);
                default:
                    return RuleEvaluation.Failed("Operator " + op + " is not valid for numeric values.");
            }
        }

        private static RuleEvaluation CompareString(string value, RuleOperator op, string compare)
        {
            value = value ?? string.Empty;
            compare = compare ?? string.Empty;

            switch (op)
            {
                case RuleOperator.Equals:
                    return RuleEvaluation.Matched(string.Equals(value, compare, StringComparison.OrdinalIgnoreCase));
                case RuleOperator.NotEquals:
                    return RuleEvaluation.Matched(!string.Equals(value, compare, StringComparison.OrdinalIgnoreCase));
                case RuleOperator.Contains:
                    return RuleEvaluation.Matched(value.IndexOf(compare, StringComparison.OrdinalIgnoreCase) >= 0);
                default:
                    return RuleEvaluation.Failed("Operator " + op + " is not valid for string values.");
            }
        }

        private static bool TryConvertToDouble(object value, out double number)
        {
            try
            {
                number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return true;
            }
            catch
            {
                number = 0;
                return false;
            }
        }

        private static bool TryConvertToBool(object value, out bool boolValue)
        {
            if (value is bool)
            {
                boolValue = (bool)value;
                return true;
            }

            if (value is byte || value is sbyte || value is short || value is ushort || value is int || value is uint || value is long || value is ulong)
            {
                boolValue = Convert.ToInt64(value, CultureInfo.InvariantCulture) != 0;
                return true;
            }

            boolValue = false;
            return false;
        }

        private static bool TryParseBool(string value, out bool boolValue)
        {
            if (bool.TryParse(value, out boolValue))
            {
                return true;
            }

            if (string.Equals(value, "1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "on", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase))
            {
                boolValue = true;
                return true;
            }

            if (string.Equals(value, "0", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "off", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "no", StringComparison.OrdinalIgnoreCase))
            {
                boolValue = false;
                return true;
            }

            return false;
        }
    }
}
