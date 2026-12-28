import type { FormSchema, FormSectionSchema } from '../api/client'

export interface SectionScore {
  id: string
  title: string
  weightage: number
  earned: number
  max: number
  weighted: number
}

export interface FormScore {
  sections: SectionScore[]
  total: number
  maxTotal: number
}

/**
 * Mirrors PMS.Domain.Forms.FormScoring: a section's earned marks are divided by the section's maximum
 * and multiplied by its weightage, so a form whose weightages sum to 100 always totals out of 100
 * however many marks each section carries. Answers arrive as input strings, so they are parsed here.
 */
export function scoreForm(schema: FormSchema, answers: Record<string, unknown>): FormScore {
  const sections = schema.sections.map((section) => scoreSection(section, answers))
  const total = sections.reduce((sum, section) => sum + section.weighted, 0)
  const maxTotal = sections.reduce((sum, section) => sum + section.weightage, 0)

  return { sections, total, maxTotal }
}

function scoreSection(section: FormSectionSchema, answers: Record<string, unknown>): SectionScore {
  let earned = 0
  let max = 0

  for (const field of section.fields) {
    if (field.maxMarks === undefined) {
      continue
    }

    max += field.maxMarks

    const value = toNumber(answers[field.name])

    if (value !== null && value > 0) {
      earned += Math.min(value, field.maxMarks)
    }
  }

  const weightage = section.weightage ?? 0
  const weighted = max > 0 ? (earned / max) * weightage : 0

  return { id: section.id, title: section.title, weightage, earned, max, weighted }
}

function toNumber(value: unknown): number | null {
  if (typeof value === 'number') {
    return Number.isFinite(value) ? value : null
  }

  if (typeof value === 'string' && value.trim() !== '') {
    const parsed = Number(value)

    return Number.isFinite(parsed) ? parsed : null
  }

  return null
}

/** Two decimals at most, so a score reads as 88.33 rather than 88.33333333. */
export function formatScore(value: number): string {
  return Number.isInteger(value) ? String(value) : value.toFixed(2)
}
