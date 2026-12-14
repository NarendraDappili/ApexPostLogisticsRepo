using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability.Logging;

/// <summary>
/// The first line of masking: when an object is logged with <c>{@Object}</c> and it has a sensitive property
/// (<see cref="SensitiveData.IsSensitiveName"/>), that property is written as *** and its value is never read. Other
/// properties are destructured as usual, so nested objects pass through this policy again. Objects with no sensitive
/// property are left to Serilog's default destructuring.
/// </summary>
public sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]?> Plans = new();

    public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory, [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(propertyValueFactory);
        var type = value.GetType();
        var properties = Plans.GetOrAdd(type, Plan);
        if (properties is null)
        {
            result = null;
            return false;
        }

        result = new StructureValue(
            properties.Select(property => new LogEventProperty(
                property.Name,
                SensitiveData.IsSensitiveName(property.Name) ? SensitiveData.Redacted : propertyValueFactory.CreatePropertyValue(Read(property, value), destructureObjects: true))),
            // Anonymous types have no useful name; Serilog leaves their tag out too.
            type.Name.StartsWith('<') ? null : type.Name);
        return true;
    }

    // Only plain objects with at least one sensitive property; strings, numbers, enums and collections keep Serilog's
    // own handling (a dictionary's keys are checked by SensitiveDataMaskingEnricher).
    private static PropertyInfo[]? Plan(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || typeof(IEnumerable).IsAssignableFrom(type)) return null;
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.GetIndexParameters().Length == 0)
            .ToArray();
        return properties.Any(property => SensitiveData.IsSensitiveName(property.Name)) ? properties : null;
    }

    private static object? Read(PropertyInfo property, object owner)
    {
        try
        {
            return property.GetValue(owner);
        }
        catch (TargetInvocationException exception)
        {
            return $"The property accessor threw {exception.InnerException?.GetType().Name}";
        }
    }
}
