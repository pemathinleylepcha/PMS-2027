namespace PMS.Domain.Forms;

/// <summary>
/// Lifecycle of a form template. A draft can be edited; publishing freezes the schema so submissions
/// always point at a configuration that cannot change underneath them.
/// </summary>
public enum FormTemplateStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}
