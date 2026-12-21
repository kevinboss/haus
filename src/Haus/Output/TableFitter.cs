using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Haus.Output;

/// <summary>
/// Fits every table to the console width by cutting long lines in cells with an ellipsis
/// instead of wrapping them. The widest columns give up width first, and no column gets
/// narrower than its header. When that would leave a column too narrow to read, the table
/// is shown as a list of its rows instead.
/// </summary>
public sealed class TableFitter : IRenderHook
{
    private const int MinColumnWidth = 3;

    // A value cut to fewer characters than this is no longer readable, so the table becomes a list.
    internal const int MinReadableWidth = 12;
    private const int DefaultPadding = 2;
    private const string Ellipsis = "…";

    public IEnumerable<IRenderable> Process(
        RenderOptions options,
        IEnumerable<IRenderable> renderables
    ) => renderables.Select(r => r is Table table ? Fit(table, options) : r);

    internal static IRenderable Fit(Table table, RenderOptions options)
    {
        if (table.Columns.Count == 0 || table.Width is not null)
            return table;

        var natural = table.Columns.Select((_, c) => ColumnWidth(table, c, options)).ToArray();
        var available = options.ConsoleSize.Width - Overhead(table);
        if (natural.Sum() <= available)
            return table;

        var lower = table
            .Columns.Select(
                (column, c) =>
                    Math.Min(natural[c], Math.Max(MinColumnWidth, Width(column.Header, options)))
            )
            .ToArray();
        var widths = Shrink(natural, lower, available);
        if (widths.Where((w, c) => w < natural[c]).Any(w => w < MinReadableWidth))
            return AsList(table);

        Truncate(table, widths, options);
        return table;
    }

    // Values wrap here instead of being cut.
    private static Rows AsList(Table table)
    {
        var columns = table.Columns.ToList();
        var blocks = new List<IRenderable>();
        foreach (var row in table.Rows)
        {
            if (blocks.Count > 0)
                blocks.Add(Text.Empty);
            blocks.Add(row[0]);
            var grid = new Grid().AddColumn(new GridColumn().NoWrap()).AddColumn();
            for (var c = 1; c < columns.Count && c < row.Count; c++)
                grid.AddRow(new Padder(columns[c].Header, new Padding(2, 0, 1, 0)), row[c]);
            blocks.Add(grid);
        }
        return new Rows(blocks);
    }

    internal static int[] Shrink(int[] natural, int[] lower, int available)
    {
        int[] WidthsFor(int cap) =>
            natural.Select((n, c) => Math.Max(lower[c], Math.Min(n, cap))).ToArray();

        var (low, high) = (0, natural.Max());
        while (low < high)
        {
            var cap = (low + high + 1) / 2;
            if (WidthsFor(cap).Sum() <= available)
                low = cap;
            else
                high = cap - 1;
        }

        var widths = WidthsFor(low);
        var cut = Enumerable
            .Range(0, widths.Length)
            .Where(c => widths[c] < natural[c])
            .OrderByDescending(c => natural[c] - widths[c])
            .ToList();
        var spare = available - widths.Sum();
        foreach (var c in cut.Take(spare))
            widths[c]++;
        return widths;
    }

    private static void Truncate(Table table, int[] widths, RenderOptions options)
    {
        var rows = table.Rows.ToList();
        for (var r = 0; r < rows.Count; r++)
        for (var c = 0; c < widths.Length && c < rows[r].Count; c++)
        {
            if (Width(rows[r][c], options) > widths[c])
                table.UpdateCell(r, c, TruncateCell(rows[r][c], widths[c], options));
        }
    }

    private static Paragraph TruncateCell(IRenderable cell, int width, RenderOptions options)
    {
        var lines = Segment.SplitLines(cell.Render(options, int.MaxValue));
        var paragraph = new Paragraph();
        for (var i = 0; i < lines.Count; i++)
        {
            if (i > 0)
                paragraph.Append(Environment.NewLine);
            AppendLine(paragraph, lines[i], width);
        }
        return paragraph;
    }

    private static void AppendLine(Paragraph paragraph, SegmentLine line, int width)
    {
        var fits = line.CellCount() <= width;
        var segments = fits ? line : Cut(line, width - Ellipsis.Length);
        Style? last = null;
        foreach (var segment in segments.Where(s => !s.IsControlCode && !s.IsLineBreak))
        {
            paragraph.Append(segment.Text, segment.Style);
            last = segment.Style;
        }
        if (!fits)
            paragraph.Append(Ellipsis, last);
    }

    // Segment.Truncate drops a segment that does not fit whole, which can leave most of the
    // column empty. This cuts inside the segment instead.
    private static IEnumerable<Segment> Cut(SegmentLine line, int width)
    {
        var used = 0;
        foreach (var segment in line)
        {
            var segmentWidth = segment.CellCount();
            if (used + segmentWidth <= width)
            {
                used += segmentWidth;
                yield return segment;
                continue;
            }

            var text = new StringBuilder();
            foreach (var rune in segment.Text.EnumerateRunes())
            {
                var runeWidth = new Segment(rune.ToString()).CellCount();
                if (used + runeWidth > width)
                    break;
                used += runeWidth;
                text.Append(rune);
            }
            if (text.Length > 0)
                yield return new Segment(text.ToString(), segment.Style);
            yield break;
        }
    }

    private static int ColumnWidth(Table table, int column, RenderOptions options) =>
        table
            .Rows.Where(row => column < row.Count)
            .Select(row => Width(row[column], options))
            .Append(Width(table.Columns[column].Header, options))
            .Max();

    private static int Width(IRenderable renderable, RenderOptions options) =>
        renderable.Measure(options, int.MaxValue).Max;

    private static int Overhead(Table table)
    {
        var borders = table.Border == TableBorder.None ? 0 : table.Columns.Count + 1;
        var padding = table.Columns.Sum(c =>
            c.Padding is { } p ? p.Left + p.Right : DefaultPadding
        );
        return borders + padding;
    }
}
