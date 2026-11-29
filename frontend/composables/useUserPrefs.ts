import type { GalleryDensity, GalleryViewMode } from '~/composables/useGalleryFilters'
import type { TagDisplayFormat } from '~/utils/tagDisplay'

export interface UserPrefs {
  tagDisplayFormat: TagDisplayFormat
  showAiConfidence: boolean
  minAiConfidence: number
  defaultGalleryView: GalleryViewMode
  defaultGalleryDensity: GalleryDensity
  defaultCleanMode: boolean
  tileMaxTags: number
  hideExplicitByDefault: boolean
}

const STORAGE_KEY = 'kuraia:user-prefs:v1'

export const DEFAULT_USER_PREFS: UserPrefs = {
  tagDisplayFormat: 'bilingual',
  showAiConfidence: true,
  minAiConfidence: 0,
  defaultGalleryView: 'timeline',
  defaultGalleryDensity: 'comfortable',
  defaultCleanMode: false,
  tileMaxTags: 2,
  hideExplicitByDefault: false,
}

function sanitizePrefs(raw?: Partial<UserPrefs> | null): UserPrefs {
  if (!raw || typeof raw !== 'object') {
    return { ...DEFAULT_USER_PREFS }
  }

  const tagDisplayFormat: TagDisplayFormat =
    raw.tagDisplayFormat === 'translated' || raw.tagDisplayFormat === 'original' || raw.tagDisplayFormat === 'bilingual'
      ? raw.tagDisplayFormat
      : DEFAULT_USER_PREFS.tagDisplayFormat

  const defaultGalleryView: GalleryViewMode =
    raw.defaultGalleryView === 'mosaic' || raw.defaultGalleryView === 'timeline'
      ? raw.defaultGalleryView
      : DEFAULT_USER_PREFS.defaultGalleryView

  const defaultGalleryDensity: GalleryDensity =
    raw.defaultGalleryDensity === 'dense' || raw.defaultGalleryDensity === 'comfortable'
      ? raw.defaultGalleryDensity
      : DEFAULT_USER_PREFS.defaultGalleryDensity

  const minAiConfidence = typeof raw.minAiConfidence === 'number' && Number.isFinite(raw.minAiConfidence)
    ? Math.min(0.95, Math.max(0, Number(raw.minAiConfidence.toFixed(2))))
    : DEFAULT_USER_PREFS.minAiConfidence

  const tileMaxTags = typeof raw.tileMaxTags === 'number' && Number.isFinite(raw.tileMaxTags)
    ? Math.min(5, Math.max(1, Math.round(raw.tileMaxTags)))
    : DEFAULT_USER_PREFS.tileMaxTags

  return {
    tagDisplayFormat,
    showAiConfidence: typeof raw.showAiConfidence === 'boolean' ? raw.showAiConfidence : DEFAULT_USER_PREFS.showAiConfidence,
    minAiConfidence,
    defaultGalleryView,
    defaultGalleryDensity,
    defaultCleanMode: typeof raw.defaultCleanMode === 'boolean' ? raw.defaultCleanMode : DEFAULT_USER_PREFS.defaultCleanMode,
    tileMaxTags,
    hideExplicitByDefault: typeof raw.hideExplicitByDefault === 'boolean' ? raw.hideExplicitByDefault : DEFAULT_USER_PREFS.hideExplicitByDefault,
  }
}

function readStoredUserPrefs(): UserPrefs | null {
  if (!import.meta.client) return null
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    return sanitizePrefs(JSON.parse(raw) as Partial<UserPrefs>)
  } catch {
    return null
  }
}

function persistUserPrefs(prefs: UserPrefs) {
  if (!import.meta.client) return
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(prefs))
  } catch {
    // Ignore storage quota or private mode failures
  }
}

export function useUserPrefs() {
  const prefs = useState<UserPrefs>('user-prefs', () => ({ ...DEFAULT_USER_PREFS }))
  const hydrated = useState<boolean>('user-prefs-hydrated', () => false)

  if (import.meta.client && !hydrated.value) {
    hydrated.value = true
    const stored = readStoredUserPrefs()
    if (stored) {
      prefs.value = stored
    }
  }

  function updatePref<K extends keyof UserPrefs>(key: K, value: UserPrefs[K]) {
    const next = sanitizePrefs({
      ...prefs.value,
      [key]: value,
    })
    prefs.value = next
    persistUserPrefs(next)
  }

  function resetPrefs() {
    const next = { ...DEFAULT_USER_PREFS }
    prefs.value = next
    persistUserPrefs(next)
  }

  return {
    prefs,
    updatePref,
    resetPrefs,
  }
}
