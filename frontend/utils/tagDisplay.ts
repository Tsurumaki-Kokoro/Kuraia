export interface ParsedTagDisplayNames {
  zhCN: string
  ja: string
  en: string
  aliases: string[]
  isManual: boolean
  locales: Record<string, string>
}

export function parseTagDisplayNames(displayNamesJson?: string | null): ParsedTagDisplayNames {
  const result: ParsedTagDisplayNames = {
    zhCN: '',
    ja: '',
    en: '',
    aliases: [],
    isManual: false,
    locales: {},
  }

  if (!displayNamesJson) {
    return result
  }

  try {
    const raw = JSON.parse(displayNamesJson) as Record<string, unknown>
    if (!raw || typeof raw !== 'object') {
      return result
    }

    for (const [key, value] of Object.entries(raw)) {
      if (key === '_manual' && typeof value === 'boolean') {
        result.isManual = value
        continue
      }
      if (key === '_aliases' && Array.isArray(value)) {
        result.aliases = value.filter((item): item is string => typeof item === 'string' && item.trim().length > 0)
        continue
      }
      if (key.startsWith('_') || typeof value !== 'string') {
        continue
      }
      const trimmed = value.trim()
      if (!trimmed) continue
      result.locales[key] = trimmed
    }

    result.zhCN = result.locales['zh-CN'] || result.locales.zh || ''
    result.ja = result.locales.ja || ''
    result.en = result.locales.en || ''
  } catch {
    // Ignore malformed JSON
  }

  return result
}

export function buildTagDisplayNamesJson(input: {
  zhCN?: string
  ja?: string
  en?: string
  aliasesText?: string
  isManual?: boolean
}): string | null {
  const output: Record<string, unknown> = {}
  const zh = input.zhCN?.trim()
  const ja = input.ja?.trim()
  const en = input.en?.trim()

  if (zh) output['zh-CN'] = zh
  if (ja) output.ja = ja
  if (en) output.en = en

  const aliases = (input.aliasesText || '')
    .split(/[,，、;|；]/g)
    .map(s => s.trim())
    .filter(Boolean)

  if (aliases.length > 0) {
    output._aliases = Array.from(new Set(aliases))
  }

  if (Object.keys(output).length === 0) {
    return null
  }

  if (input.isManual) {
    output._manual = true
  }

  return JSON.stringify(output)
}

export type TagDisplayFormat = 'bilingual' | 'translated' | 'original'

export function formatTagDisplayName(
  tag: { name: string; displayNamesJson?: string },
  locale: string,
  format: TagDisplayFormat = 'bilingual',
): string {
  if (format === 'original' || !tag.displayNamesJson) {
    return tag.name
  }

  const parsed = parseTagDisplayNames(tag.displayNamesJson)
  const normalizedLocale = locale.toLowerCase()

  let translated: string | undefined
  if (normalizedLocale.startsWith('zh')) {
    translated = parsed.locales['zh-CN'] || parsed.locales.zh
  } else if (normalizedLocale.startsWith('ja')) {
    translated = parsed.locales.ja
  } else if (normalizedLocale.startsWith('en')) {
    translated = parsed.locales.en
  }

  const cleanTranslated = translated?.trim()
  if (!cleanTranslated) {
    return tag.name
  }

  if (format === 'translated') {
    return cleanTranslated
  }

  if (cleanTranslated.toLowerCase() !== tag.name.trim().toLowerCase()) {
    return `${cleanTranslated} (${tag.name})`
  }

  return tag.name
}

export function stripHtmlCaption(html?: string | null): string {
  if (!html) return ''
  return html
    .replace(/<br\s*\/?>/gi, '\n')
    .replace(/<\/p>/gi, '\n')
    .replace(/<[^>]+>/g, '')
    .replace(/&amp;/g, '&')
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&quot;/g, '"')
    .replace(/&#39;/g, "'")
    .trim()
}
