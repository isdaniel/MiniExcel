using Apache.Luovell.Core.Attributes;
using Apache.Luovell.OpenXml;

// ReSharper disable CheckNamespace
namespace MiniExcelLibs.Attributes;


[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnAttribute instead.")]
public sealed class ExcelColumnAttribute : MiniExcelColumnAttribute;

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnIndexAttribute instead.")]
public sealed class ExcelColumnIndexAttribute : MiniExcelColumnIndexAttribute
{
    public ExcelColumnIndexAttribute(int excelColumnIndex) : base(excelColumnIndex) { }
    public ExcelColumnIndexAttribute(string excelColumnName) : base(excelColumnName) { }
}

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnNameAttribute instead.")]
public sealed class ExcelColumnNameAttribute(string excelColumnName)
    : MiniExcelColumnNameAttribute(columnName: excelColumnName)
{
    public string ExcelColumnName 
    {
        get => Name;
        set => Name = value;
    }
}

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelColumnWidthAttribute instead.")]
public sealed class ExcelColumnWidthAttribute(double width) : MiniExcelColumnWidthAttribute(width);

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelFormatAttribute instead.")]
public sealed class ExcelFormatAttribute(string format) : MiniExcelFormatAttribute(format);

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.Core.Attributes.MiniExcelIgnoreAttribute instead.")]
public sealed class ExcelIgnoreAttribute(bool excelIgnore = true) : MiniExcelIgnoreAttribute(excelIgnore);

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.OpenXml.MiniExcelSheetAttribute instead.")]
public sealed class ExcelSheetAttribute : MiniExcelSheetAttribute;

[Obsolete("This compatibility attribute will be removed in a future release. Use Apache.Luovell.OpenXml.DynamicExcelSheetAttribute instead.")]
public sealed class DynamicExcelSheetAttribute(string key) : Apache.Luovell.OpenXml.DynamicExcelSheetAttribute(key);
