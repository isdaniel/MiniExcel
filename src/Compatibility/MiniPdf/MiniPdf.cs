namespace MiniSoftware;

[Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.MiniPdf instead.")]
public static class MiniPdf
{
    public static void RegisterFont(string name, byte[] fontData)
    {
        Apache.Luovell.MiniPdf.RegisterFont(name, fontData);
    }

    public static void ClearRegisteredFonts()
    {
        Apache.Luovell.MiniPdf.ClearRegisteredFonts();
    }

    public static void ConvertToPdf(string inputPath, string outputPath, Apache.Luovell.MiniPdfConversionOptions? options = null)
    {
        Apache.Luovell.MiniPdf.ConvertToPdf(inputPath, outputPath, options);
    }

    public static byte[] ConvertToPdf(string inputPath, Apache.Luovell.MiniPdfConversionOptions? options = null)
    {
        return Apache.Luovell.MiniPdf.ConvertToPdf(inputPath, options);
    }

    public static byte[] ConvertToPdf(Stream inputStream, Apache.Luovell.MiniPdfConversionOptions? options = null)
    {
        return Apache.Luovell.MiniPdf.ConvertToPdf(inputStream, options);
    }

    public static void ConvertToPdf(Stream inputStream, Stream outputStream, Apache.Luovell.MiniPdfConversionOptions? options = null)
    {
        Apache.Luovell.MiniPdf.ConvertToPdf(inputStream, outputStream, options);
    }
}
