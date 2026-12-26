namespace MiniSoftware.Extensions
{
    [System.Obsolete("This compatibility API will be removed in a future release. Use Apache.Luovell.Extensions.StringExtension instead.")]
    public static class StringExtension
    {
        public static string FirstCharacterToLower(this string str)
        {
            return Apache.Luovell.Extensions.StringExtension.FirstCharacterToLower(str);
        }
    }
}
