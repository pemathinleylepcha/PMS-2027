using PMS.Application.Forms;
using PMS.Domain.Forms;

namespace PMS.Api.Models;

/// <summary>
/// A stored submission shown back to its owner. <see cref="Schema"/> is the template configuration the
/// answers were validated against, or <see langword="null"/> when the template can no longer be read.
/// </summary>
public sealed record FormSubmissionView(FormSubmissionDetail Submission, FormSchema? Schema);
