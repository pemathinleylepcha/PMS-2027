using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace PMS.Application.Identity;

/// <summary>Raised when a sheet cannot be read at all, as opposed to a single row being refused.</summary>
public sealed class SheetException : Exception
{
    public SheetException()
    {
    }

    public SheetException(string message)
        : base(message)
    {
    }

    public SheetException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Reads a spreadsheet into rows of cells. CSV is parsed directly and XLSX is read from its zip parts
/// with the framework's own compression and XML support, so no spreadsheet package is needed. Both the
/// assignment sheet and the user importer read through here, so they accept the same two formats.
/// </summary>
internal static class SheetGrid
{
    /// <summary>Reads every row, choosing the parser from the file extension.</summary>
    public static List<IReadOnlyList<string>> Read(Stream stream, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(fileName);

        var extension = Path.GetExtension(fileName);

        return extension.ToUpperInvariant() switch
        {
            ".XLSX" => ReadXlsx(stream),
            ".CSV" => ReadCsv(stream),
            _ => throw new SheetException("The sheet must be a .csv or .xlsx file.")
        };
    }

    /// <summary>
    /// Maps the header row to column positions. Names are compared case-insensitively and blanks are
    /// ignored, so a trailing comma in the header does not shift every column.
    /// </summary>
    public static Dictionary<string, int> Header(IReadOnlyList<IReadOnlyList<string>> grid)
    {
        ArgumentNullException.ThrowIfNull(grid);

        if (grid.Count == 0)
        {
            throw new SheetException("The sheet is empty.");
        }

        return grid[0]
            .Select((value, index) => (Name: value.Trim(), Index: index))
            .Where(item => item.Name.Length > 0)
            .GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Index, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The cell at <paramref name="column"/>, or an empty string when the row is short.</summary>
    public static string Cell(IReadOnlyList<string> line, int column)
    {
        ArgumentNullException.ThrowIfNull(line);

        return column >= 0 && column < line.Count ? line[column] : string.Empty;
    }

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
                ?? throw new SheetException("The workbook has no first worksheet.");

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
            throw new SheetException("The workbook could not be read as an .xlsx file.", exception);
        }
        catch (System.Xml.XmlException exception)
        {
            throw new SheetException("The workbook's first worksheet is not valid XML.", exception);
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
