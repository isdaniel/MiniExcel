using Apache.Luovell.Core;

namespace MiniExcelLib;

[Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.MiniExcelV2 instead.")]
public static class MiniExcelV2
{
    public static readonly MiniExcelExporterProvider Exporters = Apache.Luovell.MiniExcelV2.Exporters;
    public static readonly MiniExcelImporterProvider Importers = Apache.Luovell.MiniExcelV2.Importers;
    public static readonly MiniExcelTemplaterProvider Templaters = Apache.Luovell.MiniExcelV2.Templaters;
    public static readonly MiniExcelEditorProvider Editors = Apache.Luovell.MiniExcelV2.Editors;
}
