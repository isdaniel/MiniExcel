// ReSharper disable once CheckNamespace
namespace MiniExcelLibs.Csv;

[Obsolete("This compatibility type will be removed in a future release. Use Apache.Luovell.Csv.CsvConfiguration instead.")]
public sealed class CsvConfiguration : Apache.Luovell.Csv.CsvConfiguration, Apache.Luovell.IConfiguration
{
    public bool ReadEmptyStringAsNull
    {
        get => ReadEmptyFieldsAsDefault;
        set => ReadEmptyFieldsAsDefault = value;
    }
}
