export type TagSourceKey = 'manual' | 'pixiv' | 'ai'

export const TAG_SOURCE_ORDER: TagSourceKey[] = ['manual', 'pixiv', 'ai']

export const TAG_SOURCE_META: Record<TagSourceKey, { icon: string; token: TagSourceKey }> = {
  manual: {
    icon: 'i-heroicons-tag',
    token: 'manual',
  },
  pixiv: {
    icon: 'i-heroicons-globe-alt',
    token: 'pixiv',
  },
  ai: {
    icon: 'i-heroicons-sparkles',
    token: 'ai',
  },
}

const STORAGE_KEY = 'kuraia:tag-display-sources:v1'

const TAG_CATEGORY_ORDER: Record<string, number> = {
  character: 0,
  copyright: 1,
  style: 2,
  general: 3,
  meta: 4,
}

export function getTagCategoryRank(category?: string | null): number {
  return TAG_CATEGORY_ORDER[category?.trim().toLowerCase() ?? ''] ?? 99
}

export function sortTagsByPriority<T extends { category?: string | null; confidence?: number | null; name: string }>(
  tags: readonly T[],
): T[] {
  return [...tags].sort((a, b) => {
    const catA = getTagCategoryRank(a.category)
    const catB = getTagCategoryRank(b.category)
    if (catA !== catB) return catA - catB
    const confA = typeof a.confidence === 'number' ? a.confidence : -1
    const confB = typeof b.confidence === 'number' ? b.confidence : -1
    if (confA !== confB) return confB - confA
    return a.name.localeCompare(b.name)
  })
}

export function normalizeTagSource(source?: string | null): TagSourceKey {
  const normalized = source?.trim().toLowerCase()
  if (normalized === 'ai' || normalized === 'pixiv' || normalized === 'manual') {
    return normalized
  }
  return 'manual'
}

function readStoredPrefs(): Record<TagSourceKey, boolean> | null {
  if (!import.meta.client) return null
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as Partial<Record<TagSourceKey, unknown>>
    return {
      manual: typeof parsed.manual === 'boolean' ? parsed.manual : true,
      pixiv: typeof parsed.pixiv === 'boolean' ? parsed.pixiv : true,
      ai: typeof parsed.ai === 'boolean' ? parsed.ai : true,
    }
  } catch {
    return null
  }
}

function persistPrefs(prefs: Record<TagSourceKey, boolean>) {
  if (!import.meta.client) return
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(prefs))
  } catch {
    // Ignore storage quota or private mode failures
  }
}

export function useTagDisplayPrefs() {
  const visibleSources = useState<Record<TagSourceKey, boolean>>('tag-display-sources', () => ({
    manual: true,
    pixiv: true,
    ai: true,
  }))
  const hydrated = useState<boolean>('tag-display-sources-hydrated', () => false)

  if (import.meta.client && !hydrated.value) {
    hydrated.value = true
    const stored = readStoredPrefs()
    if (stored) {
      visibleSources.value = stored
    }
  }

  const visibleSourceList = computed<TagSourceKey[]>(() =>
    TAG_SOURCE_ORDER.filter(source => visibleSources.value[source]),
  )

  const allSourcesVisible = computed(() =>
    TAG_SOURCE_ORDER.every(source => visibleSources.value[source]),
  )

  const noSourcesVisible = computed(() =>
    TAG_SOURCE_ORDER.every(source => !visibleSources.value[source]),
  )

  function isSourceVisible(source?: string | null): boolean {
    return visibleSources.value[normalizeTagSource(source)]
  }

  function toggleSource(source: TagSourceKey) {
    const next = {
      ...visibleSources.value,
      [source]: !visibleSources.value[source],
    }
    visibleSources.value = next
    persistPrefs(next)
  }

  function showAllSources() {
    const next: Record<TagSourceKey, boolean> = {
      manual: true,
      pixiv: true,
      ai: true,
    }
    visibleSources.value = next
    persistPrefs(next)
  }

  function filterVisibleTags<T extends { source?: string | null; category?: string | null; confidence?: number | null; name: string }>(
    tags?: T[] | null,
  ): T[] {
    if (!tags?.length) return []
    const visible = tags.filter(tag => visibleSources.value[normalizeTagSource(tag.source)])
    const sourceRank: Record<TagSourceKey, number> = { manual: 0, pixiv: 1, ai: 2 }

    return [...visible].sort((a, b) => {
      const catA = getTagCategoryRank(a.category)
      const catB = getTagCategoryRank(b.category)
      const isTopA = catA <= 1
      const isTopB = catB <= 1
      // Place character (0) and copyright (1) at the very top across all sources
      if (isTopA !== isTopB) return isTopA ? -1 : 1
      if (isTopA && isTopB && catA !== catB) return catA - catB

      if (isTopA && isTopB) {
        const confA = typeof a.confidence === 'number' ? a.confidence : -1
        const confB = typeof b.confidence === 'number' ? b.confidence : -1
        if (confA !== confB) return confB - confA
        const srcA = sourceRank[normalizeTagSource(a.source)]
        const srcB = sourceRank[normalizeTagSource(b.source)]
        if (srcA !== srcB) return srcA - srcB
        return a.name.localeCompare(b.name)
      }

      const srcA = sourceRank[normalizeTagSource(a.source)]
      const srcB = sourceRank[normalizeTagSource(b.source)]
      if (srcA !== srcB) return srcA - srcB
      if (catA !== catB) return catA - catB
      const confA = typeof a.confidence === 'number' ? a.confidence : -1
      const confB = typeof b.confidence === 'number' ? b.confidence : -1
      if (confA !== confB) return confB - confA
      return a.name.localeCompare(b.name)
    })
  }

  function countTagsBySource<T extends { source?: string | null }>(tags?: T[] | null): Record<TagSourceKey, number> {
    const counts: Record<TagSourceKey, number> = {
      manual: 0,
      pixiv: 0,
      ai: 0,
    }
    if (!tags?.length) return counts
    for (const tag of tags) {
      counts[normalizeTagSource(tag.source)]++
    }
    return counts
  }

  function groupTagsBySource<T extends { source?: string | null; category?: string | null; confidence?: number | null; name: string }>(
    tags?: T[] | null,
    options?: { includeHidden?: boolean },
  ): Array<{ source: TagSourceKey; tags: T[] }> {
    if (!tags?.length) return []
    const buckets: Record<TagSourceKey, T[]> = {
      manual: [],
      pixiv: [],
      ai: [],
    }

    for (const tag of tags) {
      const key = normalizeTagSource(tag.source)
      if (!options?.includeHidden && !visibleSources.value[key]) continue
      buckets[key].push(tag)
    }

    return TAG_SOURCE_ORDER
      .filter(source => buckets[source].length > 0)
      .map(source => ({
        source,
        tags: sortTagsByPriority(buckets[source]),
      }))
  }

  return {
    visibleSources,
    visibleSourceList,
    allSourcesVisible,
    noSourcesVisible,
    isSourceVisible,
    toggleSource,
    showAllSources,
    filterVisibleTags,
    countTagsBySource,
    groupTagsBySource,
  }
}
