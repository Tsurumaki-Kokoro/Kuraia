import type { LocationQuery, LocationQueryRaw, LocationQueryValue, LocationQueryValueRaw } from 'vue-router'

/**
 * Build a query string compatible with ASP.NET Core model binding.
 * ASP.NET Core expects `?tagIds=a&tagIds=b` (repeated key) for List<Guid>,
 * NOT bracket notation like `?tagIds[]=a&tagIds[]=b`.
 */
export function buildQuery(params: Record<string, unknown>): string {
  const sp = new URLSearchParams()
  for (const [key, val] of Object.entries(params)) {
    if (val === undefined || val === null) continue
    if (Array.isArray(val)) {
      for (const v of val) {
        sp.append(key, String(v))
      }
    } else if (typeof val === 'boolean') {
      sp.append(key, val ? 'true' : 'false')
    } else {
      sp.append(key, String(val))
    }
  }
  const qs = sp.toString()
  return qs ? `?${qs}` : ''
}

function getFirstQueryValue(value: LocationQueryValue | LocationQueryValue[] | undefined): string | undefined {
  if (Array.isArray(value)) {
    return value.find((entry): entry is string => typeof entry === 'string')
  }

  return typeof value === 'string' ? value : undefined
}

export function readQueryString(value: LocationQueryValue | LocationQueryValue[] | undefined, fallback = ''): string {
  return getFirstQueryValue(value) ?? fallback
}

export function readQueryNumber(
  value: LocationQueryValue | LocationQueryValue[] | undefined,
  fallback: number,
  minimum = Number.NEGATIVE_INFINITY,
): number {
  const parsed = Number(getFirstQueryValue(value))
  return Number.isFinite(parsed) && parsed >= minimum ? parsed : fallback
}

export function readQueryBoolean(value: LocationQueryValue | LocationQueryValue[] | undefined, fallback = false): boolean {
  const parsed = getFirstQueryValue(value)

  if (parsed === 'true') return true
  if (parsed === 'false') return false

  return fallback
}

export function readQueryArray(value: LocationQueryValue | LocationQueryValue[] | undefined): string[] {
  if (Array.isArray(value)) {
    return value.flatMap(entry => (entry ?? '').split(',')).filter(Boolean)
  }

  return (getFirstQueryValue(value) ?? '').split(',').filter(Boolean)
}

export function normalizeQuery(query: LocationQuery | LocationQueryRaw): string {
  const normalized = Object.entries(query)
    .flatMap(([key, value]) => {
      if (value === undefined || value === null) return []

      const values = Array.isArray(value) ? value : [value]

      return values
        .filter((entry): entry is LocationQueryValueRaw => entry !== undefined && entry !== null)
        .map(entry => [key, String(entry)] as const)
    })
    .sort(([leftKey, leftValue], [rightKey, rightValue]) =>
      leftKey === rightKey ? leftValue.localeCompare(rightValue) : leftKey.localeCompare(rightKey),
    )

  return JSON.stringify(normalized)
}
