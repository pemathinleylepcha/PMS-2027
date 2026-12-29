using PMS.Application.Common.Abstractions;
using PMS.Application.Identity.Abstractions;
using PMS.Domain.Identity;

namespace PMS.Application.Identity;

/// <summary>
/// The people directory. Profile fields are validated here rather than in the controller, and the
/// reporting hierarchy is checked for cycles on every write so the tree can always be walked.
/// </summary>
public sealed class UserDirectory(IUserStore users, IClock clock) : IUserDirectory
{
    public async Task<IReadOnlyList<UserProfile>> ListAsync(CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        return [.. all.Select(ToProfile)];
    }

    public async Task<UserResult<UserProfile>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        return user is null
            ? new UserResult<UserProfile>(UserFailureReason.NotFound, "No user with that id exists.")
            : new UserResult<UserProfile>(ToProfile(user));
    }

    public async Task<UserResult<UserProfile>> CreateAsync(
        CreateUserCommand command,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var errors = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var normalizedEmail = Normalize(command.Email);

        if (string.IsNullOrWhiteSpace(command.Email) || !command.Email.Contains('@', StringComparison.Ordinal))
        {
            AddError(errors, nameof(command.Email), "A valid email address is required.");
        }
        else if (await users.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken).ConfigureAwait(false) is not null)
        {
            return new UserResult<UserProfile>(
                UserFailureReason.Conflict,
                $"A user with the address {command.Email.Trim()} already exists.");
        }

        ValidateProfile(
            command.FirstName,
            command.LastName,
            command.EmployeeNumber,
            command.AssignedFormKey,
            command.Roles,
            errors);

        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        ValidateEmployeeNumber(command.EmployeeNumber, null, all, errors);
        ValidateLinks(command.ReportsToUserId, command.AppraiserUserId, command.ReviewerUserId, null, all, errors);

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var now = clock.UtcNow;
        var user = new User
        {
            Email = command.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            FirstName = command.FirstName.Trim(),
            MiddleName = command.MiddleName.Trim(),
            LastName = command.LastName.Trim(),
            DisplayName = Compose(command.FirstName, command.MiddleName, command.LastName),
            EmployeeNumber = command.EmployeeNumber.Trim(),
            Department = command.Department.Trim(),
            Designation = command.Designation.Trim(),
            Phone = command.Phone.Trim(),
            PhotoPath = Blank(command.PhotoPath),
            ReportsToUserId = command.ReportsToUserId,
            AppraiserUserId = command.AppraiserUserId,
            ReviewerUserId = command.ReviewerUserId,
            AssignedFormKey = Blank(command.AssignedFormKey),
            AssignedFormTemplateId = command.AssignedFormTemplateId,
            MapperCode = Blank(command.MapperCode),
            MarkingDataPath = Blank(command.MarkingDataPath),
            IsActive = command.IsActive,
            Roles = [.. command.Roles],
            CreatedAt = now,
            CreatedBy = actor
        };

        await users.AddAsync(user, cancellationToken).ConfigureAwait(false);

        return new UserResult<UserProfile>(ToProfile(user));
    }

    public async Task<UserResult<UserProfile>> UpdateAsync(
        Guid userId,
        UpdateUserCommand command,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = await users.FindByIdAsync(userId, cancellationToken).ConfigureAwait(false);

        if (user is null)
        {
            return new UserResult<UserProfile>(UserFailureReason.NotFound, "No user with that id exists.");
        }

        var errors = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);

        ValidateProfile(
            command.FirstName,
            command.LastName,
            command.EmployeeNumber,
            command.AssignedFormKey,
            command.Roles,
            errors);

        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        ValidateEmployeeNumber(command.EmployeeNumber, userId, all, errors);
        ValidateLinks(command.ReportsToUserId, command.AppraiserUserId, command.ReviewerUserId, userId, all, errors);

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        user.FirstName = command.FirstName.Trim();
        user.MiddleName = command.MiddleName.Trim();
        user.LastName = command.LastName.Trim();
        user.DisplayName = Compose(command.FirstName, command.MiddleName, command.LastName);
        user.EmployeeNumber = command.EmployeeNumber.Trim();
        user.Department = command.Department.Trim();
        user.Designation = command.Designation.Trim();
        user.Phone = command.Phone.Trim();
        user.PhotoPath = Blank(command.PhotoPath);
        user.ReportsToUserId = command.ReportsToUserId;
        user.AppraiserUserId = command.AppraiserUserId;
        user.ReviewerUserId = command.ReviewerUserId;
        user.AssignedFormKey = Blank(command.AssignedFormKey);
        user.AssignedFormTemplateId = command.AssignedFormTemplateId;
        user.MapperCode = Blank(command.MapperCode);
        user.MarkingDataPath = Blank(command.MarkingDataPath);
        user.IsActive = command.IsActive;
        user.Roles = [.. command.Roles];
        user.ModifiedAt = clock.UtcNow;
        user.ModifiedBy = actor;

        await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

        return new UserResult<UserProfile>(ToProfile(user));
    }

    public Task<bool> DeleteAsync(Guid userId, CancellationToken cancellationToken) =>
        users.DeleteAsync(userId, cancellationToken);

    public async Task<AssignFormResult> AssignFormAsync(
        AssignFormCommand command,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        var selected = all.Where(user => Matches(user, command)).ToArray();
        var now = clock.UtcNow;
        var assigned = 0;
        var unchanged = 0;

        foreach (var user in selected)
        {
            if (user.AssignedFormTemplateId == command.TemplateId
                && string.Equals(user.AssignedFormKey, Blank(command.FormKey), StringComparison.Ordinal))
            {
                unchanged++;
                continue;
            }

            user.AssignedFormTemplateId = command.TemplateId;
            user.AssignedFormKey = Blank(command.FormKey);
            user.ModifiedAt = now;
            user.ModifiedBy = actor;

            await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

            assigned++;
        }

        return new AssignFormResult(assigned, unchanged, selected.Length);
    }

    private static bool Matches(User user, AssignFormCommand command)
    {
        if (command.UserIds is { Count: > 0 } ids && !ids.Contains(user.Id))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(command.MapperCode)
            && !string.Equals(user.MapperCode, command.MapperCode.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(command.Department)
            || string.Equals(user.Department, command.Department.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public async Task<BulkAssignResult> AssignFromSheetAsync(
        IReadOnlyList<AssignmentSheetRow> rows,
        IReadOnlyDictionary<string, Guid> templateIdsByKey,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(templateIdsByKey);

        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        var byEmail = all
            .GroupBy(user => user.NormalizedEmail, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var now = clock.UtcNow;
        var assigned = 0;
        var unchanged = 0;
        var matched = 0;
        var failures = new List<BulkAssignFailure>();

        foreach (var row in rows)
        {
            if (row.Email.Length == 0)
            {
                failures.Add(new BulkAssignFailure(row.Row, row.Email, "The row has no email address."));
                continue;
            }

            if (!byEmail.TryGetValue(Normalize(row.Email), out var user))
            {
                failures.Add(new BulkAssignFailure(row.Row, row.Email, "No person with that address exists."));
                continue;
            }

            if (row.FormKey is null || !templateIdsByKey.TryGetValue(row.FormKey, out var templateId))
            {
                failures.Add(new BulkAssignFailure(row.Row, row.Email, $"No form with the key '{row.FormKey}' exists."));
                continue;
            }

            matched++;

            if (user.AssignedFormTemplateId == templateId
                && string.Equals(user.AssignedFormKey, row.FormKey, StringComparison.Ordinal)
                && string.Equals(user.MapperCode, row.MapperCode, StringComparison.OrdinalIgnoreCase))
            {
                unchanged++;
                continue;
            }

            user.AssignedFormTemplateId = templateId;
            user.AssignedFormKey = row.FormKey;
            user.MapperCode = row.MapperCode.Length > 0 ? row.MapperCode : null;
            user.ModifiedAt = now;
            user.ModifiedBy = actor;

            await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

            assigned++;
        }

        return new BulkAssignResult(assigned, unchanged, matched, failures);
    }

    public async Task<UserImportResult> ImportFromSheetAsync(
        IReadOnlyList<UserImportRow> rows,
        string? actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var all = (await users.ListAsync(cancellationToken).ConfigureAwait(false)).ToList();

        var byEmail = all
            .GroupBy(user => user.NormalizedEmail, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        var numbers = all
            .Where(user => user.EmployeeNumber.Length > 0)
            .GroupBy(user => user.EmployeeNumber, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Id, StringComparer.OrdinalIgnoreCase);

        var now = clock.UtcNow;
        var created = 0;
        var updated = 0;
        var unchanged = 0;
        var failures = new List<ImportFailure>();
        var applied = new List<(UserImportRow Row, User User)>();

        foreach (var row in rows)
        {
            var refusal = Refuse(row, numbers, byEmail);

            if (refusal is not null)
            {
                failures.Add(new ImportFailure(row.Row, row.Email, refusal));
                continue;
            }

            var normalized = Normalize(row.Email);
            byEmail.TryGetValue(normalized, out var user);

            if (user is null)
            {
                user = new User
                {
                    Email = row.Email.Trim(),
                    NormalizedEmail = normalized,
                    CreatedAt = now,
                    CreatedBy = actor
                };

                Apply(user, row, now, actor);
                user.DisplayName = Compose(row.FirstName, row.MiddleName, row.LastName);

                await users.AddAsync(user, cancellationToken).ConfigureAwait(false);

                all.Add(user);
                byEmail[normalized] = user;
                created++;
            }
            else
            {
                var before = Snapshot(user);

                Apply(user, row, now, actor);

                if (Snapshot(user) == before)
                {
                    unchanged++;
                }
                else
                {
                    user.ModifiedAt = now;
                    user.ModifiedBy = actor;

                    await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);

                    updated++;
                }
            }

            if (row.EmployeeNumber.Length > 0)
            {
                numbers[row.EmployeeNumber] = user.Id;
            }

            applied.Add((row, user));
        }

        foreach (var (row, user) in applied)
        {
            var errors = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            var reportsTo = Resolve(row.ReportsToEmail, byEmail, "manager", row, failures);
            var appraiser = Resolve(row.AppraiserEmail, byEmail, "appraiser", row, failures);
            var reviewer = Resolve(row.ReviewerEmail, byEmail, "reviewer", row, failures);

            if (reportsTo is null && appraiser is null && reviewer is null)
            {
                continue;
            }

            ValidateLinks(reportsTo, appraiser, reviewer, user.Id, all, errors);

            if (errors.Count > 0)
            {
                failures.Add(new ImportFailure(
                    row.Row,
                    row.Email,
                    $"Imported, but the links were left unset: {string.Join(" ", errors.Values.SelectMany(value => value))}"));

                continue;
            }

            user.ReportsToUserId = reportsTo;
            user.AppraiserUserId = appraiser;
            user.ReviewerUserId = reviewer;
            user.ModifiedAt = now;
            user.ModifiedBy = actor;

            await users.UpdateAsync(user, cancellationToken).ConfigureAwait(false);
        }

        return new UserImportResult(created, updated, unchanged, failures);
    }

    /// <summary>
    /// Why a row cannot be imported, or null when it can. The checks mirror the single-person create
    /// path, so a sheet cannot store a profile the form would refuse.
    /// </summary>
    private static string? Refuse(
        UserImportRow row,
        Dictionary<string, Guid> numbers,
        Dictionary<string, User> byEmail)
    {
        if (!row.Email.Contains('@', StringComparison.Ordinal))
        {
            return "The email address is not valid.";
        }

        if (row.FirstName.Length == 0)
        {
            return "A first name is required.";
        }

        if (row.LastName.Length == 0)
        {
            return "A last name is required.";
        }

        if (row.EmployeeNumber.Length > 40)
        {
            return "An employee number cannot be longer than 40 characters.";
        }

        var unknown = row.Roles.Where(role => !PmsRoles.IsKnown(role)).ToArray();

        if (unknown.Length > 0)
        {
            return $"Unknown role(s): {string.Join(", ", unknown)}.";
        }

        if (row.EmployeeNumber.Length > 0
            && numbers.TryGetValue(row.EmployeeNumber, out var owner)
            && byEmail.TryGetValue(Normalize(row.Email), out var existing)
            && existing.Id != owner)
        {
            return $"Employee number {row.EmployeeNumber} is already used by another person.";
        }

        if (row.EmployeeNumber.Length > 0
            && numbers.ContainsKey(row.EmployeeNumber)
            && !byEmail.ContainsKey(Normalize(row.Email)))
        {
            return $"Employee number {row.EmployeeNumber} is already used by another person.";
        }

        return null;
    }

    private static void Apply(User user, UserImportRow row, DateTimeOffset now, string? actor)
    {
        user.FirstName = row.FirstName;
        user.MiddleName = row.MiddleName;
        user.LastName = row.LastName;
        user.DisplayName = Compose(row.FirstName, row.MiddleName, row.LastName);
        user.EmployeeNumber = row.EmployeeNumber;
        user.Department = row.Department;
        user.Designation = row.Designation;
        user.Phone = row.Phone;
        user.MapperCode = row.MapperCode;
        user.AssignedFormKey = row.AssignedFormKey;
        user.IsActive = row.IsActive;
        user.Roles = [.. row.Roles];
        user.ModifiedAt = now;
        user.ModifiedBy = actor;
    }

    /// <summary>The editable fields as one string, so an unchanged row is not written again.</summary>
    private static string Snapshot(User user) =>
        string.Join(
            '\u001f',
            user.FirstName,
            user.MiddleName,
            user.LastName,
            user.EmployeeNumber,
            user.Department,
            user.Designation,
            user.Phone,
            user.MapperCode ?? string.Empty,
            user.AssignedFormKey ?? string.Empty,
            user.IsActive ? "1" : "0",
            string.Join(';', user.Roles));

    private static Guid? Resolve(
        string? email,
        Dictionary<string, User> byEmail,
        string role,
        UserImportRow row,
        List<ImportFailure> failures)
    {
        if (email is null)
        {
            return null;
        }

        if (byEmail.TryGetValue(Normalize(email), out var user))
        {
            return user.Id;
        }

        failures.Add(new ImportFailure(
            row.Row,
            row.Email,
            $"Imported, but the {role} email {email} is not in the directory, so that link was left unset."));

        return null;
    }

    public async Task<IReadOnlyList<OrgNode>> OrgTreeAsync(CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        return BuildTree(all);
    }

    public async Task<IReadOnlyList<UserProfile>> DirectReportsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        return
        [
            .. all
                .Where(user => user.ReportsToUserId == userId)
                .OrderBy(user => user.FullName, StringComparer.OrdinalIgnoreCase)
                .Select(ToProfile)
        ];
    }

    /// <summary>
    /// Walks down from one person and returns every descendant. The visited set keeps a legacy cycle from
    /// looping forever, matching the guard the tree builder uses.
    /// </summary>
    public async Task<IReadOnlyList<UserProfile>> SubtreeAsync(Guid userId, CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        var byManager = all
            .Where(user => user.ReportsToUserId is not null)
            .GroupBy(user => user.ReportsToUserId!.Value)
            .ToDictionary(group => group.Key, group => group.ToArray());

        var found = new List<User>();
        var seen = new HashSet<Guid> { userId };
        var queue = new Queue<Guid>();
        queue.Enqueue(userId);

        while (queue.Count > 0)
        {
            if (!byManager.TryGetValue(queue.Dequeue(), out var reports))
            {
                continue;
            }

            foreach (var report in reports)
            {
                if (!seen.Add(report.Id))
                {
                    continue;
                }

                found.Add(report);
                queue.Enqueue(report.Id);
            }
        }

        return [.. found.OrderBy(user => user.FullName, StringComparer.OrdinalIgnoreCase).Select(ToProfile)];
    }

    public async Task<UserStats> StatsAsync(CancellationToken cancellationToken)
    {
        var all = await users.ListAsync(cancellationToken).ConfigureAwait(false);

        var byRole = PmsRoles.All.ToDictionary(
            role => role,
            role => all.Count(user => user.HasRole(role)),
            StringComparer.Ordinal);

        var byDepartment = all
            .GroupBy(user => string.IsNullOrWhiteSpace(user.Department) ? "Unassigned" : user.Department, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        return new UserStats(
            all.Count,
            all.Count(user => user.IsActive),
            all.Count(user => !user.IsActive),
            all.Count(user => user.ReportsToUserId is not null),
            all.Count(user => user.ReportsToUserId is null),
            all.Count(user => user.EmailVerifiedAt is not null),
            all.Count(user => user.LastLoginAt is null),
            byRole,
            byDepartment);
    }

    /// <summary>
    /// Builds the tree from a flat list. A user whose manager is missing becomes a root, so a deleted
    /// manager cannot make a subtree disappear from the report.
    /// </summary>
    private static IReadOnlyList<OrgNode> BuildTree(IReadOnlyList<User> all)
    {
        var byManager = all
            .Where(user => user.ReportsToUserId is not null)
            .GroupBy(user => user.ReportsToUserId!.Value)
            .ToDictionary(group => group.Key, group => group.ToArray());

        var ids = all.Select(user => user.Id).ToHashSet();

        OrgNode Build(User user, HashSet<Guid> path)
        {
            // A stored cycle would recurse forever; the write path prevents one, and this guard keeps a
            // legacy row from taking the whole report down.
            if (!path.Add(user.Id))
            {
                return ToNode(user, []);
            }

            var children = byManager.TryGetValue(user.Id, out var reports)
                ? reports
                    .OrderBy(child => child.FullName, StringComparer.OrdinalIgnoreCase)
                    .Select(child => Build(child, [.. path]))
                    .ToArray()
                : [];

            return ToNode(user, children);
        }

        return
        [
            .. all
                .Where(user => user.ReportsToUserId is null || !ids.Contains(user.ReportsToUserId.Value))
                .OrderBy(user => user.FullName, StringComparer.OrdinalIgnoreCase)
                .Select(user => Build(user, []))
        ];
    }

    private static OrgNode ToNode(User user, IReadOnlyList<OrgNode> reports) =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.Designation,
            user.Department,
            [.. user.Roles],
            reports);

    private static void ValidateProfile(
        string firstName,
        string lastName,
        string employeeNumber,
        string? assignedFormKey,
        IReadOnlyList<string> roles,
        IDictionary<string, List<string>> errors)
    {
        if (string.IsNullOrWhiteSpace(firstName))
        {
            AddError(errors, "FirstName", "A first name is required.");
        }

        if (string.IsNullOrWhiteSpace(lastName))
        {
            AddError(errors, "LastName", "A last name is required.");
        }

        if (employeeNumber.Length > 40)
        {
            AddError(errors, "EmployeeNumber", "An employee number cannot be longer than 40 characters.");
        }

        if (assignedFormKey is { Length: > 100 })
        {
            AddError(errors, "AssignedFormKey", "A form code cannot be longer than 100 characters.");
        }

        if (roles.Count == 0)
        {
            AddError(errors, "Roles", "At least one role is required.");
        }

        var unknown = roles.Where(role => !PmsRoles.IsKnown(role)).ToArray();

        if (unknown.Length > 0)
        {
            AddError(errors, "Roles", $"Unknown role(s): {string.Join(", ", unknown)}.");
        }
    }

    private static void ValidateEmployeeNumber(
        string employeeNumber,
        Guid? selfId,
        IReadOnlyList<User> all,
        IDictionary<string, List<string>> errors)
    {
        if (string.IsNullOrWhiteSpace(employeeNumber))
        {
            return;
        }

        var clash = all.FirstOrDefault(user =>
            user.Id != selfId
            && string.Equals(user.EmployeeNumber, employeeNumber.Trim(), StringComparison.OrdinalIgnoreCase));

        if (clash is not null)
        {
            AddError(errors, "EmployeeNumber", $"Employee number {employeeNumber.Trim()} is already used by {clash.Email}.");
        }
    }

    /// <summary>
    /// Checks the three self-referencing links. A manager link must not close a loop, and nobody may be
    /// their own manager, appraiser or reviewer.
    /// </summary>
    private static void ValidateLinks(
        Guid? reportsToUserId,
        Guid? appraiserUserId,
        Guid? reviewerUserId,
        Guid? selfId,
        IReadOnlyList<User> all,
        IDictionary<string, List<string>> errors)
    {
        var byId = all.ToDictionary(user => user.Id);

        if (reportsToUserId is { } managerId)
        {
            if (managerId == selfId)
            {
                AddError(errors, "ReportsToUserId", "A person cannot report to themselves.");
            }
            else if (!byId.ContainsKey(managerId))
            {
                AddError(errors, "ReportsToUserId", "The selected manager does not exist.");
            }
            else if (selfId is { } id && CreatesCycle(id, managerId, byId))
            {
                AddError(errors, "ReportsToUserId", "That manager already reports to this person, directly or indirectly.");
            }
        }

        if (appraiserUserId is { } appraiserId)
        {
            if (appraiserId == selfId)
            {
                AddError(errors, "AppraiserUserId", "A person cannot appraise themselves.");
            }
            else if (!byId.ContainsKey(appraiserId))
            {
                AddError(errors, "AppraiserUserId", "The selected appraiser does not exist.");
            }
        }

        if (reviewerUserId is { } reviewerId)
        {
            if (reviewerId == selfId)
            {
                AddError(errors, "ReviewerUserId", "A person cannot review themselves.");
            }
            else if (!byId.ContainsKey(reviewerId))
            {
                AddError(errors, "ReviewerUserId", "The selected reviewer does not exist.");
            }
        }
    }

    /// <summary>Walks up from the proposed manager; reaching the person means the link would close a loop.</summary>
    private static bool CreatesCycle(Guid selfId, Guid managerId, Dictionary<Guid, User> byId)
    {
        var seen = new HashSet<Guid>();
        var current = managerId;

        while (seen.Add(current))
        {
            if (current == selfId)
            {
                return true;
            }

            if (!byId.TryGetValue(current, out var user) || user.ReportsToUserId is not { } next)
            {
                return false;
            }

            current = next;
        }

        // A pre-existing loop that does not include this person is not made worse by this link.
        return false;
    }

    private static UserResult<UserProfile> Invalid(IDictionary<string, List<string>> errors) =>
        new(
            UserFailureReason.InvalidProfile,
            "The profile could not be saved.",
            errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal));

    private static void AddError(IDictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors[key] = messages;
        }

        messages.Add(message);
    }

    private static string Compose(string firstName, string middleName, string lastName) =>
        string.Join(
            ' ',
            new[] { firstName, middleName, lastName }
                .Select(part => part?.Trim())
                .Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Normalize(string email) => email.Trim().ToUpperInvariant();

    private static UserProfile ToProfile(User user) =>
        new(
            user.Id,
            user.Email,
            user.DisplayName,
            user.FirstName,
            user.MiddleName,
            user.LastName,
            user.FullName,
            InitialsOf(user),
            user.EmployeeNumber,
            user.Department,
            user.Designation,
            user.Phone,
            user.PhotoPath,
            user.ReportsToUserId,
            user.AppraiserUserId,
            user.ReviewerUserId,
            user.AssignedFormKey,
            user.AssignedFormTemplateId,
            user.MapperCode,
            user.MarkingDataPath,
            user.IsActive,
            [.. user.Roles],
            user.EmailVerifiedAt,
            user.LastLoginAt,
            user.CreatedAt,
            user.ModifiedAt);

    /// <summary>
    /// Up to two letters for an avatar: the first letter of the first and last name, or of the first
    /// two words when the split name is empty. Falls back to the email so a tile is never blank.
    /// </summary>
    private static string InitialsOf(User user)
    {
        var first = user.FirstName.Trim();
        var last = user.LastName.Trim();

        if (first.Length > 0 && last.Length > 0)
        {
            return string.Concat(char.ToUpperInvariant(first[0]), char.ToUpperInvariant(last[0]));
        }

        var words = user.FullName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (words.Length >= 2)
        {
            return string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[^1][0]));
        }

        var single = words.Length == 1 ? words[0] : user.Email.Split('@')[0];

        return single.Length == 0 ? "?" : char.ToUpperInvariant(single[0]).ToString();
    }
}
