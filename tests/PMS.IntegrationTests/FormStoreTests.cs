using Microsoft.EntityFrameworkCore;
using PMS.Domain.Forms;
using PMS.Infrastructure.Forms;

namespace PMS.IntegrationTests;

/// <summary>
/// Exercises the EF Core form stores on a real relational provider: the mapping, the unique index on
/// key plus version, and the submitter filter used to scope a faculty member's own submissions.
/// </summary>
public sealed class FormStoreTests
{
    private const string SchemaJson = """
        {
          "sections": [
            {
              "title": "Section",
              "fields": [
                { "name": "rating", "type": "number", "label": "Rating", "required": true }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task Sql_stores_round_trip_a_template_and_submission()
    {
        await using var fixture = await SqlitePmsFixture.CreateAsync();

        var templates = new EfFormTemplateStore(fixture.Db);
        var submissions = new EfFormSubmissionStore(fixture.Db);
        var submitterId = Guid.CreateVersion7();

        var template = NewTemplate();

        await templates.AddAsync(template, CancellationToken.None);
        fixture.Db.ChangeTracker.Clear();

        var stored = await templates.FindByIdAsync(template.Id, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal("employee-review", stored.Key);
        Assert.Equal(FormTemplateStatus.Draft, stored.Status);

        stored.UpdateDraft("Employee Review", "Updated", SchemaJson, DateTimeOffset.UnixEpoch.AddDays(1), "admin@pms.local");
        stored.Publish(DateTimeOffset.UnixEpoch.AddDays(1), "admin@pms.local");

        await templates.UpdateAsync(stored, CancellationToken.None);
        fixture.Db.ChangeTracker.Clear();

        var published = await templates.ListAsync(false, CancellationToken.None);

        Assert.Single(published);
        Assert.Equal(FormTemplateStatus.Published, published[0].Status);
        Assert.NotNull(published[0].PublishedAt);

        var submission = new FormSubmission
        {
            TemplateId = template.Id,
            TemplateKey = template.Key,
            TemplateVersion = template.Version,
            SubmittedByUserId = submitterId,
            SubmittedByEmail = "faculty@pms.local",
            DataJson = """{ "rating": 4 }""",
            SubmittedAt = DateTimeOffset.UnixEpoch.AddDays(2)
        };

        await submissions.AddAsync(submission, CancellationToken.None);
        fixture.Db.ChangeTracker.Clear();

        var own = await submissions.ListAsync([submitterId], CancellationToken.None);

        Assert.Single(own);
        Assert.Equal("faculty@pms.local", own[0].SubmittedByEmail);

        Assert.Empty(await submissions.ListAsync([Guid.CreateVersion7()], CancellationToken.None));
        Assert.Single(await submissions.ListAsync(null, CancellationToken.None));
    }

    [Fact]
    public async Task Sql_store_rejects_a_duplicate_key_and_version()
    {
        await using var fixture = await SqlitePmsFixture.CreateAsync();

        var templates = new EfFormTemplateStore(fixture.Db);

        await templates.AddAsync(NewTemplate(), CancellationToken.None);
        fixture.Db.ChangeTracker.Clear();

        await Assert.ThrowsAsync<DbUpdateException>(
            () => templates.AddAsync(NewTemplate(), CancellationToken.None));
    }

    private static FormTemplate NewTemplate() => new()
    {
        Key = "employee-review",
        Title = "Employee Review",
        Description = "Annual review",
        Version = 1,
        Status = FormTemplateStatus.Draft,
        SchemaJson = SchemaJson,
        CreatedAt = DateTimeOffset.UnixEpoch,
        CreatedBy = "admin@pms.local"
    };
}
