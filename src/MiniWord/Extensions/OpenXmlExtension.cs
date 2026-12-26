namespace Apache.Luovell.Extensions
{
    using DocumentFormat.OpenXml.Wordprocessing;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Dynamic;
    using System.Linq;
    using System.Text;

    internal static class OpenXmlExtension
    {
        /// <summary>
        /// Gets contiguous text segments from a paragraph.
        /// </summary>
        /// <param name="paragraph">The paragraph to inspect.</param>
        /// <returns>Each segment contains the combined text, its runs, and their text elements.</returns>
        internal static List<Tuple<string, List<Run>, List<Text>>> GetContinuousString(this Paragraph paragraph)
        {
            List<Tuple<string, List<Run>, List<Text>>> tuples = new List<Tuple<string, List<Run>, List<Text>>>();
            if (paragraph == null)
                return tuples;

            var sb = new StringBuilder();
            var runs = new List<Run>();
            var texts = new List<Text>();

            foreach (var pChildElement in paragraph.ChildElements)
            {
                if (pChildElement is Run run)
                {
                    if (run.IsText())
                    {
                        var text = run.GetFirstChild<Text>();
                        runs.Add(run);
                        texts.Add(text);
                        sb.Append(text.Text);
                    }
                    else
                    {
                        if (runs.Any())
                            tuples.Add(new Tuple<string, List<Run>, List<Text>>(sb.ToString(), runs, texts));

                        sb = new StringBuilder();
                        runs = new List<Run>();
                        texts = new List<Text>();
                    }
                }
                // Non-run elements, such as formulas and bookmarks.
                else
                {
                    if (pChildElement is BookmarkStart || pChildElement is BookmarkEnd)
                    {

                    }
                    else
                    {
                        if (runs.Any())
                            tuples.Add(new Tuple<string, List<Run>, List<Text>>(sb.ToString(), runs, texts));

                        sb = new StringBuilder();
                        runs = new List<Run>();
                        texts = new List<Text>();
                    }
                }
            }

            if (runs.Any())
                tuples.Add(new Tuple<string, List<Run>, List<Text>>(sb.ToString(), runs, texts));

            sb = null;
            runs = null;
            texts = null;

            return tuples;
        }

        /// <summary>
        /// Distributes replacement text across the existing text elements.
        /// </summary>
        /// <param name="texts">The existing text elements.</param>
        /// <param name="text">The replacement text.</param>
        internal static void TrimStringToInContinuousString(this IEnumerable<Text> texts, string text)
        {
            var allTxtx = string.Concat(texts.SelectMany(o => o.Text));
            var indexState = allTxtx.IndexOf(text);
            if (indexState == -1)
                return;

            int indexEnd = indexState + text.Length - 1;
            List<Tuple<int, char>> yl = new List<Tuple<int, char>>(allTxtx.Length);
            int iRun = 0;
            int iIndex = 0;
            int iRunOf = -1;
            foreach (var item in texts)
            {
                foreach (var item2 in item.Text)
                {
                    if (indexState <= iIndex && iIndex <= indexEnd)
                    {
                        if (iRunOf == -1)
                            iRunOf = iRun;

                        yl.Add(new Tuple<int, char>(iRunOf, item2));
                    }
                    else
                    {
                        yl.Add(new Tuple<int, char>(iRun, item2));
                    }

                    iIndex++;
                }
                iRun++;
            }

            int i = 0;
            foreach (var item in texts)
            {
                item.Text = string.Concat(yl.Where(o => o.Item1 == i).Select(o => o.Item2));
                i++;
            }

        }


        internal static bool IsText(this Run run)
        {
            return run.Elements().All(o => o is Text || o is RunProperties);
        }
    }
}