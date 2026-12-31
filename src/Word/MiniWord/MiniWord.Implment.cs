// Licensed to the Apache Software Foundation (ASF) under one
// or more contributor license agreements.  See the NOTICE file
// distributed with this work for additional information
// regarding copyright ownership.  The ASF licenses this file
// to you under the Apache License, Version 2.0 (the
// "License"); you may not use this file except in compliance
// with the License.  You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing,
// software distributed under the License is distributed on an
// "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
// KIND, either express or implied.  See the License for the
// specific language governing permissions and limitations
// under the License.

namespace Apache.Luovell
{
    using Extensions;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml.Linq;

    public static partial class MiniWord
    {
        private static void SaveAsByTemplateImpl(
            Stream stream,
            byte[] template,
            Dictionary<string, object> data)
        {
            SaveAsByTemplateImplAsync(stream, template, data).GetAwaiter().GetResult();
        }

        private static async Task SaveAsByTemplateImplAsync(
            Stream stream,
            byte[] template,
            Dictionary<string, object> data,
            CancellationToken token = default(CancellationToken))
        {
            var package = MiniWordPackage.Open(template, token);
            var mainPart = package.GetMainDocumentPart();
            var parts = package.GetHeaderAndFooterParts(mainPart).ToList();
            parts.Add(mainPart);

            foreach (var part in parts)
            {
                var root = part.Document.Root;
                if (root == null)
                {
                    continue;
                }

                Generate(root, package, part, data);
                package.UpdatePart(part);
            }

            using (var output = new MemoryStream())
            {
                package.Save(output);
                output.Position = 0;
                await output.CopyToAsync(stream, 81920, token).ConfigureAwait(false);
            }
        }

        private static void Generate(
            XElement xmlElement,
            MiniWordPackage package,
            MiniWordPart part,
            Dictionary<string, object> tags)
        {
            AvoidSplitTagText(xmlElement);
            ReplaceForeachStatements(xmlElement, package, part, tags);

            var tables = xmlElement.Descendants(part.WordNamespace + "tbl")
                .Where(x => GetInnerText(x).Contains("{{"))
                .ToArray();

            foreach (var table in tables)
            {
                GenerateTable(table, package, part, tags);
            }

            ReplaceIfStatements(xmlElement, tags);
            ReplaceText(xmlElement, package, part, tags);
        }

        private static void GenerateTable(
            XElement table,
            MiniWordPackage package,
            MiniWordPart part,
            Dictionary<string, object> tags)
        {
            var rows = table.Descendants(part.WordNamespace + "tr").ToArray();

            foreach (var row in rows)
            {
                var innerText = GetInnerText(row)
                    .Replace("{{foreach", "")
                    .Replace("endforeach}}", "")
                    .Replace("{{if(", "")
                    .Replace(")if", "")
                    .Replace("endif}}", "");

                var matches = Regex.Matches(innerText, "(?<={{).*?\\..*?(?=}})")
                    .Cast<Match>()
                    .GroupBy(x => x.Value)
                    .Select(x => x.First().Value)
                    .ToArray();

                if (matches.Length > 0)
                {
                    var listLevelKeys = matches
                        .Select(x => x.Substring(0, x.LastIndexOf('.')))
                        .Distinct()
                        .ToArray();

                    if (listLevelKeys.Length > 2)
                    {
                        throw new NotSupportedException(
                            "MiniWord doesn't support more than 2 list in same row");
                    }

                    var tagObject = GetObjVal(tags, listLevelKeys[0]);
                    if (tagObject == null)
                    {
                        continue;
                    }

                    var values = tagObject as IEnumerable;
                    if (values == null)
                    {
                        var valuesByKey = new Dictionary<string, object>();
                        foreach (var property in tagObject.GetType().GetProperties())
                        {
                            valuesByKey[listLevelKeys[0] + "." + property.Name] =
                                property.GetValue(tagObject);
                        }

                        ReplaceIfStatements(row, tags: tagObject.ToDictionary());
                        ReplaceText(row, package, part, valuesByKey);
                        continue;
                    }

                    foreach (var item in values)
                    {
                        var valuesByKey = new Dictionary<string, object>();
                        var dictionary = item as IDictionary;
                        var newRow = new XElement(row);

                        if (dictionary != null)
                        {
                            foreach (DictionaryEntry entry in dictionary)
                            {
                                valuesByKey[listLevelKeys[0] + "." + entry.Key] = entry.Value;
                            }
                        }
                        else
                        {
                            foreach (var property in item.GetType().GetProperties())
                            {
                                valuesByKey[listLevelKeys[0] + "." + property.Name] =
                                    property.GetValue(item);
                            }
                        }

                        ReplaceIfStatements(newRow, tags: valuesByKey);
                        ReplaceText(newRow, package, part, valuesByKey);

                        if (table.Descendants(part.WordNamespace + "tr").Contains(row))
                        {
                            row.AddBeforeSelf(newRow);
                        }
                        else
                        {
                            table.Add(newRow);
                        }
                    }

                    row.Remove();
                }
                else
                {
                    var matchTextProperty = new Regex(@"(?<={{).*?\.?.*?(?=}})")
                        .Match(innerText);

                    if (matchTextProperty.Success)
                    {
                        ReplaceText(row, package, part, tags);
                    }
                }
            }
        }

        private static object GetObjVal(object source, string propertyNames)
        {
            return GetObjVal(source, propertyNames.Split('.'));
        }

        private static object GetObjVal(object source, string[] propertyNames)
        {
            if (source == null)
            {
                return null;
            }

            var remaining = propertyNames.Skip(1).ToArray();
            var dictionary = source as IDictionary;

            if (dictionary != null)
            {
                if (!dictionary.Contains(propertyNames[0]))
                {
                    return null;
                }

                var value = dictionary[propertyNames[0]];
                return propertyNames.Length > 1
                    ? GetObjVal(value, remaining)
                    : value;
            }

            var property = source.GetType().GetProperty(propertyNames[0]);
            if (property == null)
            {
                return null;
            }

            var propertyValue = property.GetValue(source);
            return propertyNames.Length == 1
                ? propertyValue
                : GetObjVal(propertyValue, remaining);
        }

        private static void AvoidSplitTagText(XElement xmlElement)
        {
            var wordNamespace = xmlElement.Name.Namespace;
            foreach (var paragraph in xmlElement.Descendants(wordNamespace + "p"))
            {
                var texts = paragraph.Descendants(wordNamespace + "t").ToList();
                if (texts.Count < 2)
                {
                    continue;
                }

                while (true)
                {
                    var combined = string.Concat(texts.Select(x => x.Value));
                    var boundaries = new List<int> { 0 };
                    foreach (var text in texts)
                    {
                        boundaries.Add(boundaries[boundaries.Count - 1] + text.Value.Length);
                    }

                    var blockTags = Regex.Matches(
                            combined,
                            @"{{foreach.*?endforeach}}|{{if\(.*?endif}}",
                            RegexOptions.Singleline)
                        .Cast<Match>()
                        .ToArray();
                    var valueTags = Regex.Matches(
                            combined,
                            @"{{(?!if(?:\(|$)|foreach)[^{}]*}}")
                        .Cast<Match>()
                        .Where(tag => !blockTags.Any(block =>
                            tag.Index >= block.Index &&
                            tag.Index + tag.Length <= block.Index + block.Length))
                        .ToArray();
                    var splitTag = blockTags.Concat(valueTags)
                        .OrderBy(tag => tag.Index)
                        .Select(match =>
                        {
                            var startIndex = -1;
                            var endIndex = -1;
                            for (var index = 0; index < texts.Count; index++)
                            {
                                if (startIndex < 0 &&
                                    match.Index < boundaries[index + 1])
                                {
                                    startIndex = index;
                                }

                                if (match.Index + match.Length <= boundaries[index + 1])
                                {
                                    endIndex = index;
                                    break;
                                }
                            }

                            return new
                            {
                                Match = match,
                                StartIndex = startIndex,
                                EndIndex = endIndex
                            };
                        })
                        .LastOrDefault(tag =>
                            tag.StartIndex >= 0 &&
                            tag.EndIndex > tag.StartIndex &&
                            // Keep the loop's run properties until the row data is available.
                            (!tag.Match.Value.StartsWith("{{foreach", StringComparison.Ordinal) ||
                             texts[tag.StartIndex].Parent == texts[tag.EndIndex].Parent));

                    if (splitTag == null)
                    {
                        break;
                    }

                    var startLocal =
                        splitTag.Match.Index - boundaries[splitTag.StartIndex];
                    var endLocal =
                        splitTag.Match.Index + splitTag.Match.Length -
                        boundaries[splitTag.EndIndex];
                    texts[splitTag.StartIndex].Value =
                        texts[splitTag.StartIndex].Value.Substring(0, startLocal) +
                        splitTag.Match.Value;
                    texts[splitTag.EndIndex].Value =
                        texts[splitTag.EndIndex].Value.Substring(endLocal);

                    for (var index = splitTag.StartIndex + 1;
                         index < splitTag.EndIndex;
                         index++)
                    {
                        texts[index].Value = string.Empty;
                    }
                }
            }
        }

        private static bool EvaluateStatement(
            string tagValue,
            string comparisonOperator,
            string value)
        {
            var evaluated = EvaluateValue(tagValue);
            var result = false;

            if (evaluated is double)
            {
                double number;
                if (double.TryParse(value, out number))
                {
                    result = Compare((double)evaluated, number, comparisonOperator);
                }
            }
            else if (evaluated is int)
            {
                int number;
                if (int.TryParse(value, out number))
                {
                    result = Compare((int)evaluated, number, comparisonOperator);
                }
            }
            else if (evaluated is DateTime)
            {
                DateTime date;
                if (DateTime.TryParse(value, out date))
                {
                    result = Compare((DateTime)evaluated, date, comparisonOperator);
                }
            }
            else if (evaluated is string)
            {
                var equal = bool.TryParse(tagValue, out var left) && bool.TryParse(value, out var right)
                    ? left == right
                    : tagValue == value;
                result = comparisonOperator == "==" ? equal : comparisonOperator == "!=" && !equal;
            }

            return result;
        }

        private static bool Compare<T>(
            T left,
            T right,
            string comparisonOperator)
            where T : IComparable<T>
        {
            var comparison = left.CompareTo(right);
            switch (comparisonOperator)
            {
                case "==": return comparison == 0;
                case "!=": return comparison != 0;
                case ">": return comparison > 0;
                case "<": return comparison < 0;
                case ">=": return comparison >= 0;
                case "<=": return comparison <= 0;
                default: return false;
            }
        }

        private static object EvaluateValue(string value)
        {
            double number;
            if (double.TryParse(value, out number))
            {
                return number;
            }

            int integer;
            if (int.TryParse(value, out integer))
            {
                return integer;
            }

            DateTime date;
            if (DateTime.TryParse(value, out date))
            {
                return date;
            }

            return value;
        }

        private static void ReplaceText(
            XElement xmlElement,
            MiniWordPackage package,
            MiniWordPart part,
            Dictionary<string, object> tags)
        {
            foreach (var paragraph in xmlElement
                         .Descendants(part.WordNamespace + "p")
                         .ToArray())
            {
                ReplaceTextParagraph(paragraph, package, part, tags);
            }
        }

        private static void ReplaceFormattedForeach(
            XElement paragraph,
            MiniWordPackage package,
            MiniWordPart part,
            Dictionary<string, object> tags)
        {
            var word = part.WordNamespace;
            var texts = paragraph.Descendants(word + "t").ToArray();
            var source = string.Concat(texts.Select(text => text.Value));
            if (texts.Length < 2 || !source.Contains("{{foreach"))
            {
                return;
            }

            // Match across run boundaries, then work backwards to preserve earlier offsets.
            var textAt = texts.SelectMany(text => Enumerable.Repeat(text, text.Value.Length)).ToArray();
            var loops = Regex.Matches(source, @"{{foreach(.*?)endforeach}}", RegexOptions.Singleline);
            foreach (var loop in loops.Cast<Match>().Reverse())
            {
                var first = textAt[loop.Index];
                var last = textAt[loop.Index + loop.Length - 1];
                if (first.Parent == last.Parent)
                {
                    continue;
                }

                var body = loop.Groups[1];
                var tag = tags.FirstOrDefault(pair => pair.Value is List<MiniWordForeach> &&
                    body.Value.Contains("{{" + pair.Key + "."));
                if (!(tag.Value is List<MiniWordForeach> items))
                {
                    continue;
                }

                var tokens = Regex.Matches(body.Value, @"{{if\((.*?)\)if|endif}}|{{([^{}]+)}}");
                var rendered = new XElement(paragraph.Name);
                string separator = null;
                foreach (var item in items)
                {
                    // Match single-run foreach conversion while keeping global tags available.
                    var fields = new Dictionary<string, object>(tags);
                    fields.Remove(tag.Key);
                    foreach (var entry in item.Value)
                    {
                        fields[tag.Key + "." + entry.Key] = entry.Value?.ToString();
                    }

                    var copy = RenderForeachItem(body, tokens, textAt, fields);
                    ReplaceTextParagraph(copy, package, part, fields);
                    if (GetInnerText(copy).Length == 0 && !copy.Descendants(word + "drawing").Any())
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(separator))
                    {
                        rendered.Add(FormattedRun(first.Parent, separator));
                    }
                    rendered.Add(copy.Elements());
                    separator = item.Separator;
                }

                // Keep uniformly formatted text in one run, as for a single-run template.
                var firstRun = rendered.Elements().FirstOrDefault();
                if (firstRun != null && rendered.Elements().All(run =>
                    run.Name == word + "r" &&
                    run.Elements().All(e => e.Name == word + "rPr" || e.Name == word + "t") &&
                    XNode.DeepEquals(run.Element(word + "rPr"), firstRun.Element(word + "rPr"))))
                {
                    last.Parent.AddBeforeSelf(FormattedRun(firstRun, GetInnerText(rendered)));
                }
                else
                {
                    last.Parent.AddBeforeSelf(rendered.Elements());
                }

                // Only remove the matched text. The prefix and suffix keep their original runs.
                var offset = loop.Index;
                var start = offset - Array.IndexOf(textAt, first);
                while (offset < loop.Index + loop.Length)
                {
                    var text = textAt[offset];
                    var run = text.Parent;
                    var count = Math.Min(text.Value.Length - start, loop.Index + loop.Length - offset);
                    text.Value = text.Value.Remove(start, count);
                    if (text.Value.Length == 0)
                    {
                        text.Remove();
                        if (run.Elements().All(element => element.Name == word + "rPr"))
                        {
                            run.Remove();
                        }
                    }
                    else
                    {
                        text.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                    }
                    offset += count;
                    start = 0;
                }
            }
        }

        private static XElement RenderForeachItem(
            Group body, MatchCollection tokens, XElement[] textAt, Dictionary<string, object> fields)
        {
            var paragraph = new XElement(textAt[body.Index].Name.Namespace + "p");
            var index = 0;
            var visible = true;
            foreach (Match token in tokens)
            {
                if (visible)
                {
                    AppendLiteral(paragraph, body, textAt, index, token.Index);
                }
                if (token.Groups[1].Success)
                {
                    var condition = token.Groups[1].Value;
                    foreach (var field in fields)
                    {
                        condition = condition.Replace("{{" + field.Key + "}}", field.Value?.ToString());
                    }
                    var statement = condition.Split(',');
                    visible = EvaluateStatement(statement[0], statement[1], statement[2]);
                }
                else if (token.Value == "endif}}")
                {
                    visible = true;
                }
                else if (visible)
                {
                    // The braces may be in a different run from the field name.
                    var run = textAt[body.Index + token.Groups[2].Index].Parent;
                    paragraph.Add(FormattedRun(run, token.Value));
                }
                index = token.Index + token.Length;
            }
            AppendLiteral(paragraph, body, textAt, index, body.Length);
            return paragraph;
        }

        private static void AppendLiteral(XElement paragraph, Group body, XElement[] textAt, int start, int end)
        {
            while (start < end)
            {
                var run = textAt[body.Index + start].Parent;
                var next = start + 1;
                while (next < end && textAt[body.Index + next].Parent == run)
                {
                    next++;
                }
                paragraph.Add(FormattedRun(run, body.Value.Substring(start, next - start)));
                start = next;
            }
        }

        private static XElement FormattedRun(XElement source, string text)
        {
            var word = source.Name.Namespace;
            return new XElement(source.Name, source.Attributes(), source.Element(word + "rPr"),
                new XElement(word + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text));
        }

        private static void ReplaceTextParagraph(
            XElement paragraph,
            MiniWordPackage package,
            MiniWordPart part,
            Dictionary<string, object> tags)
        {
            var wordNamespace = part.WordNamespace;
            var runs = paragraph.Descendants(wordNamespace + "r").ToArray();
            if (tags.Values.Any(value => value is List<MiniWordForeach>))
            {
                ReplaceFormattedForeach(paragraph, package, part, tags);
            }

            foreach (var run in runs)
            {
                var texts = run.Elements(wordNamespace + "t").ToArray();
                foreach (var text in texts)
                {
                    foreach (var tag in tags)
                    {
                        var fullMatch = text.Value.Contains("{{" + tag.Key + "}}");
                        var partialMatch = new Regex(
                            ".*{{(" + Regex.Escape(tag.Key) + "(\\.\\w+)+)}}.*")
                            .Match(text.Value);

                        if (!fullMatch &&
                            tag.Value is List<MiniWordForeach> foreachTags &&
                            foreachTags.Any(x => x.Value.Keys.Any(key =>
                                text.Value.Contains("{{" + tag.Key + "." + key + "}}"))))
                        {
                            fullMatch = true;
                        }

                        if (!fullMatch && !partialMatch.Success)
                        {
                            continue;
                        }

                        ReplaceValue(
                            text.Parent,
                            text,
                            fullMatch ? tag.Key : partialMatch.Groups[1].Value,
                            fullMatch ? tag.Value : GetObjVal(tags, partialMatch.Groups[1].Value),
                            package,
                            part);
                        if (text.Parent == null)
                        {
                            break;
                        }
                    }

                    if (text.Parent != null)
                    {
                        text.Value = EvaluateIfStatement(text.Value);
                        AddLineBreaks(text);
                    }
                }
            }
        }

        private static void ReplaceValue(
            XElement run,
            XElement text,
            string key,
            object value,
            MiniWordPackage package,
            MiniWordPart part)
        {
            var placeholder = "{{" + key + "}}";
            var strings = value as IEnumerable<string>;

            if (strings != null && !(value is string))
            {
                var first = true;
                foreach (var item in strings)
                {
                    if (!first)
                    {
                        text.AddBeforeSelf(new XElement(part.WordNamespace + "br"));
                    }

                    var clone = new XElement(text);
                    clone.Value = EvaluateIfStatement(
                        text.Value.Replace(placeholder, item));
                    text.AddBeforeSelf(clone);
                    first = false;
                }

                text.Remove();
            }
            else if (value is List<MiniWordForeach> foreachValues)
            {
                var generated = new XElement(part.WordNamespace + "t");
                text.Value = text.Value
                    .Replace("{{foreach", "")
                    .Replace("endforeach}}", "");

                var generatedItems = new List<Tuple<string, string>>();
                foreach (var item in foreachValues)
                {
                    var itemText = text.Value;
                    foreach (var entry in item.Value)
                    {
                        itemText = itemText.Replace(
                            "{{" + key + "." + entry.Key + "}}",
                            entry.Value?.ToString());
                    }

                    itemText = EvaluateIfStatement(itemText);
                    if (!string.IsNullOrEmpty(itemText))
                    {
                        generatedItems.Add(Tuple.Create(itemText, item.Separator));
                    }
                }

                generated.Value = string.Concat(generatedItems.Select((item, index) =>
                    index == generatedItems.Count - 1
                        ? item.Item1
                        : item.Item1 + item.Item2));
                text.AddBeforeSelf(generated);
                text.Remove();
            }
            else if (IsHyperLink(value))
            {
                AddHyperLink(package, part, run, value);
                text.Remove();
            }
            else if (value is MiniWordColorText || value is MiniWordColorText[])
            {
                SplitRunAfter(run, text);
                var colors = value as MiniWordColorText[] ?? new[] { (MiniWordColorText)value };
                AddColorText(run, colors);
                text.Remove();
            }
            else if (value is IEnumerable<MiniWordPicture>)
            {
                SplitRunAfter(run, text);
                foreach (var picture in (IEnumerable<MiniWordPicture>)value)
                {
                    AddPicture(package, part, run, picture);
                    run.Add(new XElement(part.WordNamespace + "t", " "));
                }

                text.Remove();
            }
            else if (value is MiniWordPicture)
            {
                SplitRunAfter(run, text);
                AddPicture(package, part, run, (MiniWordPicture)value);
                text.Remove();
            }
            else
            {
                var formatted = value is DateTime
                    ? ((DateTime)value).ToString("yyyy-MM-dd HH:mm:ss")
                    : value?.ToString();
                text.Value = text.Value.Replace(placeholder, formatted ?? string.Empty);
            }
        }

        private static void AddLineBreaks(XElement text)
        {
            if (text.Value.IndexOf('\n') < 0)
            {
                return;
            }

            var lines = Regex.Split(text.Value, "\r\n|\n");
            for (var i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    text.AddBeforeSelf(new XElement(text.Name.Namespace + "br"));
                }

                text.AddBeforeSelf(new XElement(text.Name, text.Attributes(), lines[i]));
            }

            text.Remove();
        }

        private static void ReplaceForeachStatements(
            XElement xmlElement,
            MiniWordPackage package,
            MiniWordPart part,
            Dictionary<string, object> data)
        {
            const string beginKey = "@foreach";
            const string endKey = "@endforeach";
            var between = GetBetweenElements(xmlElement, beginKey, endKey, false);

            while (between != null && between.Count > 0)
            {
                var begin = xmlElement.Descendants(part.WordNamespace + "p")
                    .FirstOrDefault(x => GetInnerText(x).Contains(beginKey));
                var end = xmlElement.Descendants(part.WordNamespace + "p")
                    .FirstOrDefault(x => GetInnerText(x).Contains(endKey));
                var match = Regex.Match(
                    GetInnerText(begin),
                    @".*{{(\w+(\.\w+)*)}}.*");

                if (!match.Success)
                {
                    throw new Exception("No matching data was found for the @foreach loop.");
                }

                var key = match.Groups[1].Value;
                begin.Remove();
                end.Remove();

                var insertionPoint = between.LastOrDefault();
                var templates = between.Select(x => new XElement(x)).ToList();
                var source = GetObjVal(data, key) as IList;

                if (source != null && source.Count > 0)
                {
                    var current = between;
                    for (var index = 0; index < source.Count; index++)
                    {
                        var values = source[index].ToDictionary();
                        foreach (var element in current)
                        {
                            if (element.Name == part.WordNamespace + "tbl")
                            {
                                GenerateTable(element, package, part, values);
                            }
                            else if (element.Name == part.WordNamespace + "p")
                            {
                                ReplaceTextParagraph(element, package, part, values);
                            }
                        }

                        ReplaceIfStatements(xmlElement, current, values);

                        if (index < source.Count - 1)
                        {
                            current = new List<XElement>();
                            foreach (var template in templates)
                            {
                                var copy = new XElement(template);
                                insertionPoint.AddAfterSelf(copy);
                                insertionPoint = copy;
                                current.Add(copy);
                            }
                        }
                    }
                }
                else
                {
                    foreach (var element in between)
                    {
                        element.Remove();
                    }
                }

                between = GetBetweenElements(xmlElement, beginKey, endKey, false);
            }
        }

        private static List<XElement> GetBetweenElements(
            XElement source,
            string beginKey,
            string endKey,
            bool copy)
        {
            var wordNamespace = source.Name.Namespace;
            var begin = source.Descendants(wordNamespace + "p")
                .FirstOrDefault(x => GetInnerText(x).Contains(beginKey));
            var container = begin?.Parent;

            if (container == null)
            {
                return null;
            }

            var result = new List<XElement>();
            foreach (var element in begin.ElementsAfterSelf())
            {
                result.Add(copy ? new XElement(element) : element);
                if (element.Name == wordNamespace + "p" &&
                    GetInnerText(element).Contains(endKey))
                {
                    result.RemoveAt(result.Count - 1);
                    return result;
                }
            }

            return result;
        }

        private static void ReplaceIfStatements(
            XElement root,
            List<XElement> elements,
            Dictionary<string, object> tags)
        {
            var wordNamespace = elements
                .Select(x => x.Name.Namespace)
                .FirstOrDefault(x => x != XNamespace.None) ??
                root.Name.Namespace;
            var paragraphs = elements
                .Where(x => x.Name == wordNamespace + "p")
                .ToList();

            while (paragraphs.Any(x => GetInnerText(x).Contains("@if")))
            {
                var begin = paragraphs.First(x => GetInnerText(x).Contains("@if"));
                var end = paragraphs.First(x => GetInnerText(x).Contains("@endif"));
                var statement = GetInnerText(begin).Split(' ');
                var firstValue = GetObjVal(tags, statement[1]) ?? "NULL";
                var secondValue = GetObjVal(tags, statement[3]) ?? statement[3];
                var result = statement.Length == 4
                    ? EvaluateStatement(
                        firstValue.ToString(),
                        statement[2],
                        secondValue.ToString())
                    : !bool.Parse(firstValue.ToString());

                if (!result)
                {
                    var beginIndex = elements.IndexOf(begin);
                    var endIndex = elements.IndexOf(end);
                    for (var index = beginIndex + 1; index < endIndex; index++)
                    {
                        elements[index].Remove();
                    }
                }

                paragraphs.Remove(begin);
                paragraphs.Remove(end);
                begin.Remove();
                end.Remove();
            }
        }

        private static void ReplaceIfStatements(
            XElement xmlElement,
            Dictionary<string, object> tags)
        {
            ReplaceIfStatements(xmlElement, xmlElement.Descendants().ToList(), tags);
        }

        private static string EvaluateIfStatement(string text)
        {
            const string start = "{{if(";
            const string end = ")if";
            const string close = "endif}}";

            while (text.Contains(start))
            {
                var startIndex = text.IndexOf(start, StringComparison.Ordinal);
                var expressionEnd = text.IndexOf(end, startIndex, StringComparison.Ordinal);
                var statement = text.Substring(
                        startIndex + start.Length,
                        expressionEnd - startIndex - start.Length)
                    .Split(',');
                var result = EvaluateStatement(statement[0], statement[1], statement[2]);

                if (result)
                {
                    text = text.Remove(
                        startIndex,
                        expressionEnd - startIndex + end.Length);
                    var closeIndex = text.IndexOf(close, StringComparison.Ordinal);
                    text = text.Remove(closeIndex, close.Length);
                }
                else
                {
                    var closeIndex = text.IndexOf(close, StringComparison.Ordinal);
                    text = text.Remove(
                        startIndex,
                        closeIndex - startIndex + close.Length);
                }
            }

            return text;
        }

        private static void SplitRunAfter(XElement run, XElement text)
        {
            if (text.NextNode == null)
            {
                return;
            }

            // Move the original nodes so the pending text replacements still target them.
            var tail = new XElement(run.Name, run.Attributes(), run.Element(run.Name.Namespace + "rPr"));
            while (text.NextNode != null)
            {
                var next = text.NextNode;
                next.Remove();
                tail.Add(next);
            }

            run.AddAfterSelf(tail);
        }

        private static bool IsHyperLink(object value)
        {
            return value is MiniWordHyperLink ||
                   value is IEnumerable<MiniWordHyperLink>;
        }

        private static void AddHyperLink(
            MiniWordPackage package,
            MiniWordPart part,
            XElement run,
            object value)
        {
            var links = value as IEnumerable<MiniWordHyperLink>;
            var hyperlinkValues = links == null
                ? new[] { (MiniWordHyperLink)value }
                : links.ToArray();
            var insertionPoint = run;

            foreach (var link in hyperlinkValues)
            {
                var relationshipId = package.AddHyperlink(part, link.Url);
                var hyperlink = new XElement(
                    part.WordNamespace + "hyperlink",
                    new XAttribute(part.WordNamespace + "tgtFrame", link.GetTargetFrame()),
                    new XAttribute(part.OfficeRelationshipNamespace + "id", relationshipId),
                    new XAttribute(part.WordNamespace + "docLocation", link.Url),
                    new XElement(
                        part.WordNamespace + "r",
                        new XElement(
                            part.WordNamespace + "rPr",
                            new XElement(
                                part.WordNamespace + "rStyle",
                                new XAttribute(part.WordNamespace + "val", "Hyperlink")),
                            new XElement(
                                part.WordNamespace + "color",
                                new XAttribute(
                                    part.WordNamespace + "val",
                                    "0000ff"),
                                new XAttribute(
                                    part.WordNamespace + "themeColor",
                                    "hyperlink")),
                            new XElement(
                                part.WordNamespace + "u",
                                new XAttribute(
                                    part.WordNamespace + "val",
                                    GetUnderlineValue(link.UnderLineValue)))),
                        new XElement(part.WordNamespace + "t", link.Text)));

                insertionPoint.AddAfterSelf(hyperlink);
                insertionPoint = hyperlink;
            }
        }

        private static void AddColorText(
            XElement run,
            MiniWordColorText[] values)
        {
            var insertionPoint = run;
            var wordNamespace = run.Name.Namespace;
            var template = run.Element(wordNamespace + "rPr");
            foreach (var value in values)
            {
                var properties = template == null
                    ? new XElement(wordNamespace + "rPr")
                    : new XElement(template);
                if (!string.IsNullOrEmpty(value.FontColor))
                {
                    SetRunProperty(properties, new XElement(
                        wordNamespace + "color",
                        new XAttribute(wordNamespace + "val", value.FontColor.Replace("#", ""))));
                }

                if (!string.IsNullOrEmpty(value.HighlightColor))
                {
                    // Highlighting takes precedence over shading in WordprocessingML.
                    properties.Element(wordNamespace + "highlight")?.Remove();
                    SetRunProperty(properties, new XElement(
                        wordNamespace + "shd",
                        new XAttribute(wordNamespace + "val", "clear"),
                        new XAttribute(wordNamespace + "fill", value.HighlightColor.Replace("#", ""))));
                }

                var newRun = new XElement(
                    run.Name,
                    run.Attributes(),
                    properties,
                    new XElement(wordNamespace + "t",
                        new XAttribute(XNamespace.Xml + "space", "preserve"),
                        value.Text ?? string.Empty));
                insertionPoint.AddAfterSelf(newRun);
                insertionPoint = newRun;
            }
        }

        // WordprocessingML requires run properties in schema order.
        private static void SetRunProperty(XElement properties, XElement property)
        {
            var existing = properties.Element(property.Name);
            if (existing != null)
            {
                existing.ReplaceWith(property);
                return;
            }

            var isColor = property.Name.LocalName == "color";
            foreach (var sibling in properties.Elements())
            {
                var name = sibling.Name.LocalName;
                if (name is "fitText" or "vertAlign" or "rtl" or "cs" or "em" or "lang" or
                    "eastAsianLayout" or "specVanish" or "oMath" or "rPrChange" ||
                    (isColor && name is "spacing" or "w" or "kern" or "position" or "sz" or
                        "szCs" or "highlight" or "u" or "effect" or "bdr" or "shd"))
                {
                    sibling.AddBeforeSelf(property);
                    return;
                }
            }

            properties.Add(property);
        }

        private static void AddPicture(
            MiniWordPackage package,
            MiniWordPart part,
            XElement run,
            MiniWordPicture picture)
        {
            var data = picture.Bytes;
            if (picture.Path != null)
            {
                data = File.ReadAllBytes(picture.Path);
            }

            if (data == null)
            {
                throw new InvalidDataException("The picture does not contain any data");
            }

            picture.GetExtent(data, out var cx, out var cy);
            var relationshipId = package.AddImage(part, picture, data);
            if (picture.WrappingType == MiniWordPictureWrappingType.Anchor)
            {
                AddPictureAnchor(package, part, run, relationshipId, picture, cx, cy);
            }
            else
            {
                AddPictureInline(package, part, run, relationshipId, picture, cx, cy);
            }
        }

        private static void AddPictureInline(
            MiniWordPackage package,
            MiniWordPart part,
            XElement run,
            string relationshipId,
            MiniWordPicture picture,
            long cx,
            long cy)
        {
            run.Add(new XElement(
                part.WordNamespace + "drawing",
                new XElement(
                    part.DrawingNamespace + "inline",
                    new XAttribute("distT", "0"),
                    new XAttribute("distB", "0"),
                    new XAttribute("distL", "0"),
                    new XAttribute("distR", "0"),
                    new XElement(
                        part.DrawingNamespace + "extent",
                        new XAttribute("cx", cx),
                        new XAttribute("cy", cy)),
                    new XElement(
                        part.DrawingNamespace + "effectExtent",
                        new XAttribute("l", "0"),
                        new XAttribute("t", "0"),
                        new XAttribute("r", "0"),
                        new XAttribute("b", "0")),
                    CreateDrawingProperties(package, part, picture),
                    new XElement(
                        part.DrawingNamespace + "cNvGraphicFramePr",
                        new XElement(
                            part.DrawingMainNamespace + "graphicFrameLocks",
                            new XAttribute("noChangeAspect", "1"))),
                    CreateGraphic(part, relationshipId, picture, cx, cy))));
        }

        private static void AddPictureAnchor(
            MiniWordPackage package,
            MiniWordPart part,
            XElement run,
            string relationshipId,
            MiniWordPicture picture,
            long cx,
            long cy)
        {
            run.Add(new XElement(
                part.WordNamespace + "drawing",
                new XElement(
                    part.DrawingNamespace + "anchor",
                    new XAttribute("distT", "0"),
                    new XAttribute("distB", "0"),
                    new XAttribute("distL", "114300"),
                    new XAttribute("distR", "114300"),
                    new XAttribute("simplePos", "0"),
                    new XAttribute("relativeHeight", "0"),
                    new XAttribute("behindDoc", picture.BehindDoc ? "1" : "0"),
                    new XAttribute("locked", "0"),
                    new XAttribute("layoutInCell", "1"),
                    new XAttribute("allowOverlap", picture.AllowOverlap ? "1" : "0"),
                    new XElement(
                        part.DrawingNamespace + "simplePos",
                        new XAttribute("x", "0"),
                        new XAttribute("y", "0")),
                    new XElement(
                        part.DrawingNamespace + "positionH",
                        new XAttribute("relativeFrom", "column"),
                        new XElement(
                            part.DrawingNamespace + "posOffset",
                            picture.HorizontalPositionOffset * 9525)),
                    new XElement(
                        part.DrawingNamespace + "positionV",
                        new XAttribute("relativeFrom", "paragraph"),
                        new XElement(
                            part.DrawingNamespace + "posOffset",
                            picture.VerticalPositionOffset * 9525)),
                    new XElement(
                        part.DrawingNamespace + "extent",
                        new XAttribute("cx", cx),
                        new XAttribute("cy", cy)),
                    new XElement(
                        part.DrawingNamespace + "effectExtent",
                        new XAttribute("l", "0"),
                        new XAttribute("t", "0"),
                        new XAttribute("r", "0"),
                        new XAttribute("b", "0")),
                    new XElement(part.DrawingNamespace + "wrapNone"),
                    CreateDrawingProperties(package, part, picture),
                    new XElement(part.DrawingNamespace + "cNvGraphicFramePr"),
                    CreateGraphic(part, relationshipId, picture, cx, cy))));
        }

        private static XElement CreateDrawingProperties(
            MiniWordPackage package,
            MiniWordPart part,
            MiniWordPicture picture)
        {
            return new XElement(
                part.DrawingNamespace + "docPr",
                new XAttribute("id", package.GetNextDrawingId(part)),
                new XAttribute("name", "Picture " + Guid.NewGuid().ToString("N")));
        }

        private static XElement CreateGraphic(
            MiniWordPart part,
            string relationshipId,
            MiniWordPicture picture,
            long cx,
            long cy)
        {
            return new XElement(
                part.DrawingMainNamespace + "graphic",
                new XElement(
                    part.DrawingMainNamespace + "graphicData",
                    new XAttribute(
                        "uri",
                        part.PictureNamespace.ToString()),
                    new XElement(
                        part.PictureNamespace + "pic",
                        new XElement(
                            part.PictureNamespace + "nvPicPr",
                            new XElement(
                                part.PictureNamespace + "cNvPr",
                                new XAttribute("id", "0"),
                                new XAttribute(
                                    "name",
                                    "Image " + Guid.NewGuid().ToString("N") + "." +
                                    picture.Extension)),
                            new XElement(part.PictureNamespace + "cNvPicPr")),
                        new XElement(
                            part.PictureNamespace + "blipFill",
                            new XElement(
                                part.DrawingMainNamespace + "blip",
                                new XAttribute(
                                    part.OfficeRelationshipNamespace + "embed",
                                    relationshipId),
                                new XAttribute("cstate", "print")),
                            new XElement(
                                part.DrawingMainNamespace + "stretch",
                                new XElement(part.DrawingMainNamespace + "fillRect"))),
                        new XElement(
                            part.PictureNamespace + "spPr",
                            new XElement(
                                part.DrawingMainNamespace + "xfrm",
                                new XElement(
                                    part.DrawingMainNamespace + "off",
                                    new XAttribute("x", "0"),
                                    new XAttribute("y", "0")),
                                new XElement(
                                    part.DrawingMainNamespace + "ext",
                                    new XAttribute("cx", cx),
                                    new XAttribute("cy", cy))),
                            new XElement(
                                part.DrawingMainNamespace + "prstGeom",
                                new XAttribute("prst", "rect"),
                                new XElement(part.DrawingMainNamespace + "avLst"))))));
        }

        private static string GetInnerText(XElement element)
        {
            return string.Concat(element.DescendantsAndSelf(element.Name.Namespace + "t")
                .Select(x => x.Value));
        }

        private static string GetUnderlineValue(UnderlineValues value)
        {
            switch (value)
            {
                case UnderlineValues.Words: return "words";
                case UnderlineValues.Double: return "double";
                case UnderlineValues.Thick: return "thick";
                case UnderlineValues.Dotted: return "dotted";
                case UnderlineValues.DottedHeavy: return "dottedHeavy";
                case UnderlineValues.Dash: return "dash";
                case UnderlineValues.DashedHeavy: return "dashedHeavy";
                case UnderlineValues.DashLong: return "dashLong";
                case UnderlineValues.DashLongHeavy: return "dashLongHeavy";
                case UnderlineValues.DotDash: return "dotDash";
                case UnderlineValues.DashDotHeavy: return "dashDotHeavy";
                case UnderlineValues.DotDotDash: return "dotDotDash";
                case UnderlineValues.DashDotDotHeavy: return "dashDotDotHeavy";
                case UnderlineValues.Wave: return "wave";
                case UnderlineValues.WavyHeavy: return "wavyHeavy";
                case UnderlineValues.WavyDouble: return "wavyDouble";
                case UnderlineValues.None: return "none";
                default: return "single";
            }
        }

        private static byte[] GetBytes(string path)
        {
            return GetByteAsync(path).GetAwaiter().GetResult();
        }

        private static async Task<byte[]> GetByteAsync(
            string path,
            CancellationToken token = default(CancellationToken))
        {
            using (var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite,
                4096,
                true))
            using (var output = new MemoryStream())
            {
                await stream.CopyToAsync(output, 81920, token).ConfigureAwait(false);
                return output.ToArray();
            }
        }
    }
}
