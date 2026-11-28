export function formatTagDisplayName(
  tag: { name: string; displayNamesJson?: string },
  locale: string,
): string {
  if (!tag.displayNamesJson) {
    return tag.name
  }

  try {
    const parsed = JSON.parse(tag.displayNamesJson) as Record<string, string>
    const normalizedLocale = locale.toLowerCase()
    const translated = parsed[locale]
      ?? (normalizedLocale.startsWith('zh') ? parsed['zh-CN'] : undefined)
      ?? parsed.en
      ?? Object.values(parsed)[0]

    if (translated && translated.trim() && translated.trim().toLowerCase() !== tag.name.trim().toLowerCase()) {
      return `${translated.trim()} (${tag.name})`
    }
  } catch {
    // Ignore malformed JSON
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
