namespace Apache.Luovell.Core.Abstractions;

public interface IInputValueExtractor
{
    IDictionary<string, object?> ToValueDictionary(object valueObject);
}