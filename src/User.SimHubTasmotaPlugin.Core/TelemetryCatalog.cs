using GameReaderCommon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace User.SimHubTasmotaPlugin
{
    public static class TelemetryCatalog
    {
        public static IReadOnlyList<TelemetryPropertyDescriptor> GetNormalizedScalarProperties()
        {
            return GetScalarProperties(typeof(StatusDataBase));
        }

        public static IReadOnlyList<TelemetryPropertyDescriptor> GetScalarProperties(Type sourceType)
        {
            return sourceType
                .GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(IsSupportedProperty)
                .Select(p => new TelemetryPropertyDescriptor { Name = p.Name, ValueType = p.PropertyType })
                .OrderBy(p => p.Name)
                .ToList();
        }

        private static bool IsSupportedProperty(PropertyInfo property)
        {
            if (property.GetIndexParameters().Length != 0 || !property.CanRead)
            {
                return false;
            }

            Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            return type.IsPrimitive || type == typeof(decimal) || type == typeof(string);
        }
    }
}
