using System.Text;

namespace PMS.Application.Identity;

/// <summary>One row of a bulk assignment sheet: who to change and which form code they carry.</summary>
public sealed record AssignmentSheetRow(int Row, string Email, string MapperCode, string? FormKey);

/// <summary>
/// Reads a bulk assignment sheet. The first row is a header naming the columns; <c>email</c> and
/// <c>mapperCode</c> are required and <c>formKey</c> is optional, falling back to the mapper code in
/// lower case.
/// </summary>
public static class AssignmentSheet
{
    /// <summary>The columns a sheet may carry, in the order the downloadable template writes them.</summary>
    public static IReadOnlyList<string> Columns { get; } = ["email", "mapperCode", "formKey"];

    /// <summary>Reads a sheet from a stream, choosing the parser from the file extension.</summary>
    public static IReadOnlyList<AssignmentSheetRow> Parse(Stream stream, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(fileName);

        return ToRows(SheetGrid.Read(stream, fileName));
    }

    /// <summary>The template a client downloads: a header row and one example line per column.</summary>
    public static string Template()
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', Columns));
        builder.AppendLine("faculty1@pms.local,NCAP001,ncap001");
        builder.AppendLine("faculty2@pms.local,CAP002,cap002");

        return builder.ToString();
    }

    private static List<AssignmentSheetRow> ToRows(List<IReadOnlyList<string>> grid)
    {
        var header = SheetGrid.Header(grid);

        if (!header.TryGetValue("email", out var emailColumn))
        {
            throw new SheetException("The sheet has no 'email' column.");
        }

        if (!header.TryGetValue("mapperCode", out var codeColumn))
        {
            throw new SheetException("The sheet has no 'mapperCode' column.");
        }

        header.TryGetValue("formKey", out var formKeyColumn);

        var rows = new List<AssignmentSheetRow>();

        for (var index = 1; index < grid.Count; index++)
        {
            var line = grid[index];
            var email = SheetGrid.Cell(line, emailColumn).Trim();
            var code = SheetGrid.Cell(line, codeColumn).Trim();

            if (email.Length == 0 && code.Length == 0)
            {
                continue;
            }

            var formKey = SheetGrid.Cell(line, formKeyColumn).Trim();

            rows.Add(new AssignmentSheetRow(
                index + 1,
                email,
                code,
                formKey.Length > 0 ? formKey : code.ToLowerInvariant()));
        }

        return rows;
    }
}
