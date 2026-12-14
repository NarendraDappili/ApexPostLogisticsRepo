using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability.Logging;

/// <summary>
/// The second line of masking, and the last enricher of every logger: it runs after every other enricher (the log
/// context, the request properties) and before any sink, so no sink ever receives what it replaces. It checks every
/// property of the event, at any depth: a sensitive name (<see cref="SensitiveData.IsSensitiveName"/>) is written as
/// ***, and JWTs, bearer tokens and email addresses inside any text are masked (<see cref="SensitiveData.MaskText"/>).
/// </summary>
/// <remarks>
/// The rendered message is built from these properties, so it is masked too. An exception's own message and stack
/// trace are not: code must not put secrets into exception messages (OBSERVABILITY.md).
/// </remarks>
public sealed class SensitiveDataMaskingEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        foreach (var (name, value) in logEvent.Properties.ToArray())
        {
            var masked = SensitiveData.IsSensitiveName(name) ? SensitiveData.Redacted : Mask(value);
            if (!ReferenceEquals(masked, value)) logEvent.AddOrUpdateProperty(new LogEventProperty(name, masked));
        }
    }

    /// <summary>The value with every sensitive part masked, or the same instance when nothing needed masking.</summary>
    public static LogEventPropertyValue Mask(LogEventPropertyValue value) => value switch
    {
        ScalarValue { Value: string text } => SensitiveData.MaskText(text) is var masked && !ReferenceEquals(masked, text) ? new ScalarValue(masked) : value,
        StructureValue structure => MaskStructure(structure),
        SequenceValue sequence => MaskSequence(sequence),
        DictionaryValue dictionary => MaskDictionary(dictionary),
        _ => value,
    };

    private static LogEventPropertyValue MaskStructure(StructureValue structure)
    {
        var changed = false;
        var properties = structure.Properties.Select(property =>
        {
            var masked = SensitiveData.IsSensitiveName(property.Name) ? SensitiveData.Redacted : Mask(property.Value);
            changed |= !ReferenceEquals(masked, property.Value);
            return new LogEventProperty(property.Name, masked);
        }).ToArray();
        return changed ? new StructureValue(properties, structure.TypeTag) : structure;
    }

    private static LogEventPropertyValue MaskSequence(SequenceValue sequence)
    {
        var elements = sequence.Elements.Select(Mask).ToArray();
        return elements.Where((element, index) => !ReferenceEquals(element, sequence.Elements[index])).Any() ? new SequenceValue(elements) : sequence;
    }

    // Headers, form fields and other name/value collections arrive as dictionaries: the key decides, as a name does.
    private static LogEventPropertyValue MaskDictionary(DictionaryValue dictionary)
    {
        var changed = false;
        var elements = dictionary.Elements.Select(element =>
        {
            var masked = element.Key.Value is string key && SensitiveData.IsSensitiveName(key) ? SensitiveData.Redacted : Mask(element.Value);
            changed |= !ReferenceEquals(masked, element.Value);
            return new KeyValuePair<ScalarValue, LogEventPropertyValue>(element.Key, masked);
        }).ToArray();
        return changed ? new DictionaryValue(elements) : dictionary;
    }
}
