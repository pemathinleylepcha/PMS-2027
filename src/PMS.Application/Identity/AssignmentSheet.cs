using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace PMS.Application.Identity;

/// <summary>One row of a bulk assignment sheet: who to change and which form code they carry.</summary>
public sealed record AssignmentSheetRow(int Row, string Email, string MapperCode, string? FormKey);

/// <summary>Raised when a sheet cannot be read at all, as opposed to a single row being refused.</summary>
public sealed class AssignmentSheetException : Exception
{
    public AssignmentSheetException()
    {
    }

    public AssignmentSheetException(string message)
        : base(message)
    {
    }

    public AssignmentSheetException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Reads a bulk assignment sheet. CSV is parsed directly and XLSX is read from its zip parts with the
/// framework's own compression and XML support, so no spreadsheet package is needed. The first row is a
/// header naming the columns; <c>email</c> and <c>mapperCode</c> are required and <c>formKey</c> is
/// optional, falling back to the mapper code in lower case.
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

        var extension = Path.GetExtension(fileName);

        var rows = extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
            ? ReadXlsx(stream)
            : extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                ? ReadCsv(stream)
                : throw new AssignmentSheetException("The sheet must be a .csv or .xlsx file.");

        return ToRows(rows);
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
        if (grid.Count == 0)
        {
            throw new AssignmentSheetException("The sheet is empty.");
        }

        var header = grid[0]
            .Select((value, index) => (Name: value.Trim(), Index: index))
            .Where(item => item.Name.Length > 0)
            .ToDictionary(item => item.Name, item => item.Index, StringComparer.OrdinalIgnoreCase);

        if (!header.TryGetValue("email", out var emailColumn))
        {
            throw new AssignmentSheetException("The sheet has no 'email' column.");
        }

        if (!header.TryGetValue("mapperCode", out var codeColumn))
        {
            throw new AssignmentSheetException("The sheet has no 'mapperCode' column.");
        }

        header.TryGetValue("formKey", out var formKeyColumn);

        var rows = new List<AssignmentSheetRow>();

        for (var index = 1; index < grid.Count; index++)
        {
            var line = grid[index];
            var email = Cell(line, emailColumn).Trim();
            var code = Cell(line, codeColumn).Trim();

            if (email.Length == 0 && code.Length == 0)
            {
                continue;
            }

            var formKey = formKeyColumn > 0 ? Cell(line, formKeyColumn).Trim() : string.Empty;

            rows.Add(new AssignmentSheetRow(
                index + 1,
                email,
                code,
                formKey.Length > 0 ? formKey : code.ToLowerInvariant()));
        }

        return rows;
    }

    private static string Cell(IReadOnlyList<string> line, int column) =>
        column < line.Count ? line[column] : string.Empty;

    private static List<IReadOnlyList<string>> ReadCsv(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);

        var grid = new List<IReadOnlyList<string>>();
        var line = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var started = false;

        while (true)
        {
            var read = reader.Read();
            var finished = read < 0;

            if (finished && !started)
            {
                break;
            }

            started = true;
            var character = finished ? '\n' : (char)read;

            if (quoted)
            {
                if (character == '"')
                {
                    if (reader.Peek() == '"')
                    {
                        reader.Read();
                        field.Append('"');
                    }
                    else
                    {
                        quoted = false;
                    }
                }
                else
                {
                    field.Append(character);
                }

                if (finished)
                {
                    break;
                }

                continue;
            }

            switch (character)
            {
                case '"':
                    quoted = true;
                    break;
                case ',':
                    line.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    line.Add(field.ToString());
                    field.Clear();
                    grid.Add(line);
                    line = [];
                    break;
                default:
                    field.Append(character);
                    break;
            }

            if (finished)
            {
                break;
            }
        }

        if (field.Length > 0 || line.Count > 0)
        {
            line.Add(field.ToString());
            grid.Add(line);
        }

        return grid;
    }

    private static List<IReadOnlyList<string>> ReadXlsx(Stream stream)
    {
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

            var shared = ReadSharedStrings(archive);
            var sheet = archive.GetEntry("xl/worksheets/sheet1.xml")
                ?? throw new AssignmentSheetException("The workbook has no first worksheet.");

            using var sheetStream = sheet.Open();
            var document = XDocument.Load(sheetStream);
            XNamespace ns = document.Root?.Name.Namespace ?? XNamespace.None;

            var grid = new List<IReadOnlyList<string>>();

            foreach (var row in document.Descendants(ns + "row"))
            {
                var cells = new SortedDictionary<int, string>();

                foreach (var cell in row.Elements(ns + "c"))
                {
                    var reference = (string?)cell.Attribute("r") ?? string.Empty;
                    var column = ColumnIndex(reference);
                    var type = (string?)cell.Attribute("t");

                    var value = type switch
                    {
                        "s" => shared.TryGetValue(ParseInt(cell.Element(ns + "v")?.Value), out var text) ? text : string.Empty,
                        "inlineStr" => cell.Element(ns + "is")?.Value ?? string.Empty,
                        _ => cell.Element(ns + "v")?.Value ?? string.Empty
                    };

                    cells[column] = value;
                }

                if (cells.Count == 0)
                {
                    continue;
                }

                var width = cells.Keys.Max() + 1;
                var line = new string[width];

                for (var index = 0; index < width; index++)
                {
                    line[index] = cells.TryGetValue(index, out var value) ? value : string.Empty;
                }

                grid.Add(line);
            }

            return grid;
        }
        catch (InvalidDataException exception)
        {
            throw new AssignmentSheetException("The workbook could not be read as an .xlsx file.", exception);
        }
        catch (System.Xml.XmlException exception)
        {
            throw new AssignmentSheetException("The workbook's first worksheet is not valid XML.", exception);
        }
    }

    private static Dictionary<int, string> ReadSharedStrings(ZipArchive archive)
    {
        var shared = new Dictionary<int, string>();
        var entry = archive.GetEntry("xl/sharedStrings.xml");

        if (entry is null)
        {
            return shared;
        }

        using var stream = entry.Open();
        var document = XDocument.Load(stream);
        XNamespace ns = document.Root?.Name.Namespace ?? XNamespace.None;
        var index = 0;

        foreach (var item in document.Descendants(ns + "si"))
        {
            shared[index++] = string.Concat(item.Descendants(ns + "t").Select(text => text.Value));
        }

        return shared;
    }

    private static int ColumnIndex(string reference)
    {
        var index = 0;

        foreach (var character in reference)
        {
            if (!char.IsLetter(character))
            {
                break;
            }

            index = (index * 26) + (char.ToUpperInvariant(character) - 'A' + 1);
        }

        return index > 0 ? index - 1 : 0;
    }

    private static int ParseInt(string? value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : -1;
}
