namespace MiniSoftware
{
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    [System.Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.MiniWord instead.")]
    public static class MiniWord
    {
        public static void SaveAsByTemplate(string path, string templatePath, object value)
        {
            Apache.Luovell.MiniWord.SaveAsByTemplate(path, templatePath, value);
        }

        public static void SaveAsByTemplate(string path, byte[] templateBytes, object value)
        {
            Apache.Luovell.MiniWord.SaveAsByTemplate(path, templateBytes, value);
        }

        public static void SaveAsByTemplate(this Stream stream, string templatePath, object value)
        {
            Apache.Luovell.MiniWord.SaveAsByTemplate(stream, templatePath, value);
        }

        public static void SaveAsByTemplate(this Stream stream, byte[] templateBytes, object value)
        {
            Apache.Luovell.MiniWord.SaveAsByTemplate(stream, templateBytes, value);
        }

        public static async Task SaveAsByTemplateAsync(this Stream stream, byte[] templateBytes, object value, CancellationToken token = default(CancellationToken))
        {
            await Apache.Luovell.MiniWord.SaveAsByTemplateAsync(stream, templateBytes, value, token).ConfigureAwait(false);
        }

        public static async Task SaveAsByTemplateAsync(this Stream stream, string templatePath, object value, CancellationToken token = default(CancellationToken))
        {
            await Apache.Luovell.MiniWord.SaveAsByTemplateAsync(stream, templatePath, value, token).ConfigureAwait(false);
        }

        public static async Task SaveAsByTemplateAsync(string path, string templatePath, object value, CancellationToken token = default(CancellationToken))
        {
            await Apache.Luovell.MiniWord.SaveAsByTemplateAsync(path, templatePath, value, token).ConfigureAwait(false);
        }

        public static async Task SaveAsByTemplateAsync(string path, byte[] templateBytes, object value, CancellationToken token = default(CancellationToken))
        {
            await Apache.Luovell.MiniWord.SaveAsByTemplateAsync(path, templateBytes, value, token).ConfigureAwait(false);
        }
    }
}
