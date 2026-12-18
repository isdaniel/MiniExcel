namespace MiniExcelLib.OpenXml.Templates;

// A row of a collection is compiled into a tree of nodes, and each item is rendered by walking it: a node appends to the output what it stands for.
// The nodes that have nodes of their own are the parts of the row that are decided from what was rendered in them: a value that holds nothing is
// left out, a comment has to stay valid, the images that a text holds are anchored at its cell. Such a node reads where it starts in its own Render,
// so nothing has to be kept from the start of a part to its end, and a part cannot be started without being ended.
internal partial class OpenXmlTemplate
{
    // What the nodes of a row render into and read, for one item
    private struct RenderContext(OpenXmlTemplate template, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem)
    {
        internal OpenXmlTemplate Template { get; } = template;
        internal CollectionBinding Binding { get; } = binding;
        internal StringBuilder Output { get; } = output;
        internal int RowIndex { get; } = rowIndex;
        internal bool IsNullItem { get; } = isNullItem;

        // What the tag of the cell that was rendered last says of its type (t="str"): the value of a cell whose type comes from a placeholder reads it.
        internal bool CellIsString { get; set; }
    }

    private void RenderRow(CompiledRow row, CollectionBinding binding, StringBuilder output, int rowIndex, bool isNullItem)
    {
        var context = new RenderContext(this, binding, output, rowIndex, isNullItem);
        RowNode.RenderAll(row.Nodes, ref context);
    }

    private abstract class RowNode
    {
        internal abstract void Render(ref RenderContext context);

        internal static void RenderAll(RowNode[] nodes, ref RenderContext context)
        {
            foreach (var node in nodes)
            {
                node.Render(ref context);
            }
        }
    }

    private sealed class LiteralNode(string text) : RowNode
    {
        internal override void Render(ref RenderContext context) => context.Output.Append(text);
    }

    // {{$rowindex}}
    private sealed class RowIndexNode : RowNode
    {
        internal override void Render(ref RenderContext context) => context.Output.Append(context.RowIndex);
    }

    // {{items.Name}}: the member is its slot in the binding
    private sealed class MemberNode(int slot) : RowNode
    {
        internal override void Render(ref RenderContext context) => context.Output.Append(context.Binding.GetValue(slot));
    }

    // @header{{items.Name}}: the marker itself when the member has no value
    private sealed class HeaderMemberNode(int slot) : RowNode
    {
        internal override void Render(ref RenderContext context) => context.Output.Append(context.Binding.GetDeclared(slot) ?? HeaderMarker);
    }

    // {{items.Address.City}}: the key is what the placeholder says, the slot the one of the member that it starts with
    private sealed class NestedMemberNode(int slot, string key) : RowNode
    {
        internal override void Render(ref RenderContext context) => context.Output.Append(context.Binding.GetNested(slot, key));
    }

    // The start tag of a cell whose tag has a placeholder: the type of the cell is what the tag says once it is rendered.
    private sealed class CellTagNode(RowNode[] tag) : RowNode
    {
        internal override void Render(ref RenderContext context)
        {
            var output = context.Output;
            var start = output.Length;
            RenderAll(tag, ref context);
            context.CellIsString = output.ToString(start, output.Length - start).Contains(" t=\"" + ExcelDataTypes.CalculatedString + "\"");
        }
    }

    // When the <v> of a cell is left out
    private enum CellValueMode : byte
    {
        WhiteSpaceIsNothing,    // a value of white space only is left out
        OnlyEmptyIsNothing,     // in a cell with t="str" the value keeps the white space that it has: only an empty one is left out
        ByRenderedCellTag       // the type of the cell comes from a placeholder in its tag: which of the two applies is read from the tag as it was rendered
    }

    // The <v> of a cell: its start tag, what it holds and its end tag. The <v> of a cell that holds nothing is left out, all of it.
    private sealed class CellValueNode(string startTag, RowNode[] content, string endTag, CellValueMode mode) : RowNode
    {
        internal override void Render(ref RenderContext context)
        {
            var output = context.Output;
            var isString = mode == CellValueMode.OnlyEmptyIsNothing || (mode == CellValueMode.ByRenderedCellTag && context.CellIsString);
            var start = output.Length;
            output.Append(startTag);
            var contentStart = output.Length;
            RenderAll(content, ref context);

            // A null item has nothing to leave out: its placeholders are replaced by empty text only.
            if (!context.IsNullItem)
            {
                var length = output.Length - contentStart;
                if (isString ? length == 0 : IsBlank(output, contentStart, length))
                {
                    output.Length = start;
                    return;
                }
            }

            output.Append(endTag);
        }
    }

    // The text of an XML comment: what the placeholders put in it must not end the comment
    private sealed class XmlCommentNode(RowNode[] text) : RowNode
    {
        internal override void Render(ref RenderContext context)
        {
            var start = context.Output.Length;
            RenderAll(text, ref context);
            if (HasInvalidCommentText(context.Output, start))
                throw new XmlException("A template replacement produced an invalid XML comment.");
        }
    }

    // The text of a CDATA section that has placeholders: it is written as text, so the section is only put back around a text that is white space.
    private sealed class CdataNode(RowNode[] text) : RowNode
    {
        internal override void Render(ref RenderContext context)
        {
            var output = context.Output;
            var start = output.Length;
            RenderAll(text, ref context);

            // Readers that skip whitespace would lose a whitespace-only value outside CDATA.
            if (output.Length > start && IsBlank(output, start, output.Length - start))
            {
                output.Insert(start, "<![CDATA[");
                output.Append("]]>");
            }
        }
    }

    // The text of a cell that has a hole (a placeholder or an @if) or the marker of an image: what it holds is not known until it is rendered, and it
    // can be an image. The node renders the nodes of the text and then, when the template holds images (pending or already captured), looks in what
    // was rendered for image markers and anchors those images at the column of the cell. A text that is as the template has it has no such node.
    private sealed class CellTextNode(RowNode[] text, int column, double rowHeight) : RowNode
    {
        internal override void Render(ref RenderContext context) => RenderCellText(text, column, rowHeight, ref context);
    }

    private static void RenderCellText(RowNode[] text, int column, double rowHeight, ref RenderContext context)
    {
        var start = context.Output.Length;
        RowNode.RenderAll(text, ref context);

        var template = context.Template;
        if (template._pendingImages.Count != 0 || template._capturedImages.Count != 0)
            template.CaptureImagesOfText(context.Output, start, column, context.RowIndex, rowHeight);
    }

    // A line of "@if(Name > 3)", with the line that follows it; a null Condition is "@else".
    private sealed class ConditionalBranch(string[]? condition, RowNode[] nodes, bool isEmpty, bool hasLine)
    {
        internal string[]? Condition { get; } = condition;
        internal RowNode[] Nodes { get; } = nodes;
        // an empty line does not replace the block
        internal bool IsEmpty { get; } = isEmpty;
        // the last line of a block has no line after it: the branch that holds there fails
        internal bool HasLine { get; } = hasLine;
    }

    // @if ... @endif: the first branch whose condition holds replaces the block; when none does, or the line is empty, the block stays as it is.
    private sealed class ConditionalNode(ConditionalBranch[] branches, RowNode[] unmatched) : RowNode
    {
        internal override void Render(ref RenderContext context)
        {
            foreach (var branch in branches)
            {
                if (branch.Condition is { } condition && !EvaluateStatement(context.Binding.GetConditionValue(condition[0]), condition[1], condition[2]))
                    continue;

                if (!branch.IsEmpty)
                {
                    if (!branch.HasLine)
                        throw new IndexOutOfRangeException("The last line of an @if block has no line after it.");

                    RenderAll(branch.Nodes, ref context);
                    return;
                }

                break;
            }

            RenderAll(unmatched, ref context);
        }
    }

    // The images that the text of a cell holds, which is what was rendered since the start of it, are anchored at the cell.
    private void CaptureImagesOfText(StringBuilder output, int start, int column, int rowIndex, double rowHeightPoints)
    {
        var text = output.ToString(start, output.Length - start);
        if (!text.Contains(ImageMarkerPrefix))
            return;

        output.Length = start;
        output.Append(CaptureImages(text, column, rowIndex, rowHeightPoints));
    }

    private static bool IsBlank(StringBuilder text, int start, int length)
    {
        for (var i = start; i < start + length; i++)
        {
            if (!char.IsWhiteSpace(text[i]))
                return false;
        }

        return true;
    }

    // a comment cannot hold "--" or end with "-"
    private static bool HasInvalidCommentText(StringBuilder text, int start)
    {
        for (var i = start; i < text.Length; i++)
        {
            if (text[i] == '-' && (i + 1 == text.Length || text[i + 1] == '-'))
                return true;
        }

        return false;
    }
}
