using System.Text;

namespace PMS.Application.Identity;

/// <summary>
/// One row of a user import sheet. Links are named by email rather than by id, because a sheet is
/// written by hand and an id is not something a person knows.
/// </summary>
public sealed record UserImportRow(
    int Row,
    string Email,
    string FirstName,
    string MiddleName,
    string LastName,
    string EmployeeNumber,
    string Department,
    string Designation,
    string Phone,
    IReadOnlyList<string> Roles,
    string? MapperCode,
    string? AssignedFormKey,
    string? AppraiserEmail,
    string? ReviewerEmail,
    string? ReportsToEmail,
    bool IsActive);

/// <summary>
/// Reads a user import sheet. Every column but <c>email</c>, <c>firstName</c> and <c>lastName</c> is
/// optional, so a minimal sheet of three columns still imports. Roles are separated by a semicolon or a
/// pipe and default to Faculty; links name the other person by email.
/// </summary>
public static class UserImportSheet
{
    /// <summary>The columns a sheet may carry, in the order the downloadable template writes them.</summary>
    public static IReadOnlyList<string> Columns { get; } =
    [
        "email",
        "firstName",
        "middleName",
        "lastName",
        "employeeNumber",
        "department",
        "designation",
        "phone",
        "roles",
        "mapperCode",
        "assignedFormKey",
        "appraiserEmail",
        "reviewerEmail",
        "reportsToEmail",
        "isActive"
    ];

    /// <summary>Reads a sheet from a stream, choosing the parser from the file extension.</summary>
    public static IReadOnlyList<UserImportRow> Parse(Stream stream, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(fileName);

        return ToRows(SheetGrid.Read(stream, fileName));
    }

    /// <summary>The template a client downloads: a header row and one example line.</summary>
    public static string Template()
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', Columns));
        builder.AppendLine(
            "faculty1@pms.local,Asha,B,Sharma,SMU-FA001,Anatomy,Assistant Professor,+91 9000000001," +
            "Faculty,NCAP001,ncap001,appraiser1@pms.local,dean@pms.local,appraiser1@pms.local,true");

        return builder.ToString();
    }

    private static List<UserImportRow> ToRows(List<IReadOnlyList<string>> grid)
    {
        var header = SheetGrid.Header(grid);

        foreach (var required in new[] { "email", "firstName", "lastName" })
        {
            if (!header.ContainsKey(required))
            {
                throw new SheetException($"The sheet has no '{required}' column.");
            }
        }

        var rows = new List<UserImportRow>();

        for (var index = 1; index < grid.Count; index++)
        {
            var line = grid[index];
            var email = Value(line, header, "email");

            if (email.Length == 0)
            {
                continue;
            }

            rows.Add(new UserImportRow(
                index + 1,
                email,
                Value(line, header, "firstName"),
                Value(line, header, "middleName"),
                Value(line, header, "lastName"),
                Value(line, header, "employeeNumber"),
                Value(line, header, "department"),
                Value(line, header, "designation"),
                Value(line, header, "phone"),
                Roles(Value(line, header, "roles")),
                Optional(line, header, "mapperCode"),
                Optional(line, header, "assignedFormKey"),
                Optional(line, header, "appraiserEmail"),
                Optional(line, header, "reviewerEmail"),
                Optional(line, header, "reportsToEmail"),
                Active(Value(line, header, "isActive"))));
        }

        return rows;
    }

    private static string Value(IReadOnlyList<string> line, Dictionary<string, int> header, string column) =>
        header.TryGetValue(column, out var index) ? SheetGrid.Cell(line, index).Trim() : string.Empty;

    private static string? Optional(IReadOnlyList<string> line, Dictionary<string, int> header, string column)
    {
        var value = Value(line, header, column);

        return value.Length > 0 ? value : null;
    }

    /// <summary>Roles are separated by a semicolon or a pipe; a blank cell means Faculty.</summary>
    private static string[] Roles(string value)
    {
        if (value.Length == 0)
        {
            return ["Faculty"];
        }

        var roles = value
            .Split([';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return roles.Length > 0 ? roles : ["Faculty"];
    }

    /// <summary>A blank cell means active; only an explicit false, no or 0 deactivates the person.</summary>
    private static bool Active(string value) =>
        value.Length == 0
        || !(value.Equals("false", StringComparison.OrdinalIgnoreCase)
            || value.Equals("no", StringComparison.OrdinalIgnoreCase)
            || value.Equals("0", StringComparison.Ordinal));
}
