using DatabaseGuardian.Core.Interfaces;
using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;
using System.Net;
using System.Text;

namespace DatabaseGuardian.Core.Comparison;

internal sealed class TextDefinitionDiffer : IDefinitionDiffer
{
    private static readonly SideBySideDiffBuilder SideBySideBuilder = new(new Differ());

    public string CreateDiff(string expectedDefinition, string actualDefinition)
    {
        ArgumentNullException.ThrowIfNull(expectedDefinition);
        ArgumentNullException.ThrowIfNull(actualDefinition);

        var model = SideBySideBuilder.BuildDiffModel(expectedDefinition, actualDefinition);
        return BuildHtmlTable(model);
    }

    private static string BuildHtmlTable(SideBySideDiffModel model)
    {
        var rowCount = Math.Max(model.OldText.Lines.Count, model.NewText.Lines.Count);

        if (rowCount is 0)
            return "<div style='font-family:Consolas, Courier New, monospace;'>No differences.</div>";

        var builder = new StringBuilder();
        builder.Append("<table role='presentation' cellpadding='0' cellspacing='0' style='border-collapse:collapse;width:100%;min-width:640px;font-family:Consolas, Courier New, monospace;font-size:12px;'>");
        builder.Append("<tr>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;width:40px;'>#</th>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;'>Expected</th>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;width:40px;'>#</th>");
        builder.Append("<th align='left' style='padding:6px;border:1px solid #d1d5db;background:#f3f4f6;'>Actual</th>");
        builder.Append("</tr>");

        for (var index = 0; index < rowCount; index++)
        {
            var left = index < model.OldText.Lines.Count ? model.OldText.Lines[index] : new DiffPiece(string.Empty, ChangeType.Imaginary);
            var right = index < model.NewText.Lines.Count ? model.NewText.Lines[index] : new DiffPiece(string.Empty, ChangeType.Imaginary);

            builder.Append("<tr>");
            builder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineNumberBackground(left.Type)};color:#6b7280;vertical-align:top;'>{FormatLineNumber(left.Position)}</td>");
            builder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineBackground(left.Type, true)};white-space:pre-wrap;word-break:break-word;vertical-align:top;'>{FormatLine(left)}</td>");
            builder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineNumberBackground(right.Type)};color:#6b7280;vertical-align:top;'>{FormatLineNumber(right.Position)}</td>");
            builder.Append($"<td style='padding:4px 6px;border:1px solid #e5e7eb;background:{GetLineBackground(right.Type, false)};white-space:pre-wrap;word-break:break-word;vertical-align:top;'>{FormatLine(right)}</td>");
            builder.Append("</tr>");
        }

        builder.Append("</table>");
        return builder.ToString();
    }

    private static string GetLineBackground(ChangeType changeType, bool isLeftSide) =>
        changeType switch
        {
            ChangeType.Inserted when !isLeftSide => "#ecfdf3",
            ChangeType.Deleted when isLeftSide => "#fef2f2",
            ChangeType.Modified => "#fff7ed",
            ChangeType.Imaginary => "#f9fafb",
            _ => "#ffffff"
        };

    private static string GetLineNumberBackground(ChangeType changeType) =>
        changeType switch
        {
            ChangeType.Inserted => "#dcfce7",
            ChangeType.Deleted => "#fee2e2",
            ChangeType.Modified => "#ffedd5",
            ChangeType.Imaginary => "#f3f4f6",
            _ => "#f9fafb"
        };

    private static string FormatLineNumber(int? position) =>
        position is null or <= 0 ? "&nbsp;" : position.Value.ToString();

    private static string FormatLine(DiffPiece piece)
    {
        if (piece.Type is ChangeType.Imaginary)
            return "&nbsp;";

        if (piece.Type is ChangeType.Modified && piece.SubPieces is { Count: > 0 })
            return string.Concat(piece.SubPieces.Select(FormatSubPiece));

        var encoded = WebUtility.HtmlEncode(piece.Text ?? string.Empty);
        return string.IsNullOrEmpty(encoded) ? "&nbsp;" : encoded;
    }

    private static string FormatSubPiece(DiffPiece piece)
    {
        var encoded = WebUtility.HtmlEncode(piece.Text ?? string.Empty);
        if (string.IsNullOrEmpty(encoded))
            encoded = "&nbsp;";

        return piece.Type switch
        {
            ChangeType.Inserted => $"<span style='background:#bbf7d0;'>{encoded}</span>",
            ChangeType.Deleted => $"<span style='background:#fecaca;text-decoration:line-through;'>{encoded}</span>",
            _ => encoded
        };
    }
}
