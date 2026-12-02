import { watchDebounced } from '@vueuse/core'
import type {
  AuthorListItemDto,
  IllustrationQueryParams,
  PagedResult,
  StorageRootStatDto,
  TagListItemDto,
} from '~/types/api'
import { normalizeQuery, readQueryArray, readQueryBoolean, readQueryNumber, readQueryString } from '~/utils/query'
import { formatTagDisplayName } from '~/utils/tagDisplay'

export type GalleryViewMode = 'timeline' | 'mosaic'
export type GalleryDensity = 'comfortable' | 'dense'
export type GalleryOrientation = '' | 'landscape' | 'portrait' | 'square'
export type GalleryResolutionPreset = '' | 'low' | 'hd' | '2k' | '4k'
export type GalleryRating = '' | 'general' | 'sensitive' | 'questionable' | 'explicit' | 'unrated'
export type GalleryPixivSyncStatus = '' | 'synced' | 'unsynced' | 'deleted_on_source' | 'failed' | 'not_matched'
export type GalleryTagSource = '' | 'manual' | 'pixiv' | 'ai'

export function useGalleryFilters(options: {
  onFilterChanged: () => void
  onCursorResetNeeded: (cursorTarget: { year: number; month: number }) => void
}) {
  const route = useRoute()
  const router = useRouter()
  const { t, locale } = useI18n()
  const { prefs } = useUserPrefs()

  const now = new Date()
  const allSourcesValue = '__all__'
  const allCategoriesValue = '__all__'
  const validViewModes = new Set<GalleryViewMode>(['timeline', 'mosaic'])
  const validDensity = new Set<GalleryDensity>(['comfortable', 'dense'])
  const validOrientations = new Set<GalleryOrientation>(['landscape', 'portrait', 'square'])
  const validRatings = new Set<GalleryRating>(['general', 'sensitive', 'questionable', 'explicit', 'unrated'])
  const validPixivStatuses = new Set<GalleryPixivSyncStatus>(['synced', 'unsynced', 'deleted_on_source', 'failed', 'not_matched'])
  const validTagSources = new Set<GalleryTagSource>(['manual', 'pixiv', 'ai'])
  const extensionOptions = ['png', 'jpg', 'jpeg', 'webp', 'gif']

  const cursor = ref(new Date(now.getFullYear(), now.getMonth(), 1))
  const viewMode = ref<GalleryViewMode>(prefs.value.defaultGalleryView)
  const density = ref<GalleryDensity>(prefs.value.defaultGalleryDensity)
  const cleanMode = ref(prefs.value.defaultCleanMode)
  const searchInput = ref('')
  const search = ref('')
  const selectedSource = ref(allSourcesValue)
  const selectedCategory = ref(allCategoriesValue)
  const selectedTags = ref<string[]>([])
  const excludedTags = ref<string[]>([])
  const tagMatchMode = ref<'all' | 'any'>('all')
  const selectedAuthors = ref<string[]>([])
  const selectedOrientation = ref<GalleryOrientation>('')
  const selectedResolution = ref<GalleryResolutionPreset>('')
  const minWidthInput = ref('')
  const minHeightInput = ref('')
  const minWidth = ref<number | undefined>(undefined)
  const minHeight = ref<number | undefined>(undefined)
  const selectedExtensions = ref<string[]>([])
  const showFavorites = ref(false)
  const showUntagged = ref(false)
  const showNotAutoTagged = ref(false)
  const showUnattributed = ref(false)
  const showMultiFile = ref(false)
  const showMissing = ref(false)
  const showDuplicates = ref(false)
  const selectedRating = ref<GalleryRating>('')
  const selectedPixivSyncStatus = ref<GalleryPixivSyncStatus>('')
  const selectedTagSource = ref<GalleryTagSource>('')

  const includeTagSearch = ref('')
  const debouncedIncludeTagSearch = ref('')
  const excludeTagSearch = ref('')
  const debouncedExcludeTagSearch = ref('')
  const authorSearch = ref('')
  const debouncedAuthorSearch = ref('')

  const tagRegistry = ref<Record<string, TagListItemDto>>({})
  const authorRegistry = ref<Record<string, AuthorListItemDto>>({})
  const requestedTagIds = new Set<string>()
  const requestedAuthorIds = new Set<string>()

  let isApplyingRouteQuery = false
  let isReplacingRoute = false
  let routeReplaceTimer: ReturnType<typeof setTimeout> | undefined

  const cursorYear = computed(() => cursor.value.getFullYear())
  const cursorMonth = computed(() => cursor.value.getMonth() + 1)
  const routeHasCursor = computed(() => route.query.fromYear !== undefined || route.query.fromMonth !== undefined)

  const orientationOptions = computed(() => [
    { value: 'landscape' as const, label: t('gallery.quick.landscape'), icon: 'i-heroicons-rectangle-group' },
    { value: 'portrait' as const, label: t('gallery.quick.portrait'), icon: 'i-heroicons-device-phone-mobile' },
    { value: 'square' as const, label: t('gallery.quick.square'), icon: 'i-heroicons-stop' },
  ])

  const resolutionPresets = computed(() => [
    { value: 'hd' as const, label: t('gallery.quick.hd'), minLongEdge: 1920, maxLongEdge: undefined },
    { value: '2k' as const, label: t('gallery.quick.res2k'), minLongEdge: 2560, maxLongEdge: undefined },
    { value: '4k' as const, label: t('gallery.quick.res4k'), minLongEdge: 3840, maxLongEdge: undefined },
    { value: 'low' as const, label: t('gallery.quick.low'), minLongEdge: undefined, maxLongEdge: 1199 },
  ])

  const ratingOptions = computed(() => [
    { value: 'general' as const, label: t('gallery.ratings.general') },
    { value: 'sensitive' as const, label: t('gallery.ratings.sensitive') },
    { value: 'questionable' as const, label: t('gallery.ratings.questionable') },
    { value: 'explicit' as const, label: t('gallery.ratings.explicit') },
    { value: 'unrated' as const, label: t('gallery.ratings.unrated') },
  ])

  const pixivSyncStatusOptions = computed(() => [
    { value: 'synced' as const, label: t('gallery.pixivStatuses.synced') },
    { value: 'unsynced' as const, label: t('gallery.pixivStatuses.unsynced') },
    { value: 'deleted_on_source' as const, label: t('gallery.pixivStatuses.deleted_on_source') },
    { value: 'not_matched' as const, label: t('gallery.pixivStatuses.not_matched') },
    { value: 'failed' as const, label: t('gallery.pixivStatuses.failed') },
  ])

  const tagSourceOptions = computed(() => [
    { value: 'manual' as const, label: t('tagSources.manualFull') },
    { value: 'pixiv' as const, label: t('tagSources.pixivFull') },
    { value: 'ai' as const, label: t('tagSources.aiFull') },
  ])

  const { data: roots } = useLazyFetch<StorageRootStatDto[]>('/api/storage-roots')
  const { data: categoriesData } = useLazyFetch<string[]>('/api/tags/categories')
  const { data: includeTagData, pending: includeTagPending } = useLazyFetch<PagedResult<TagListItemDto>>('/api/tags', {
    query: computed(() => ({
      page: 1,
      pageSize: 100,
      search: debouncedIncludeTagSearch.value || undefined,
      source: selectedTagSource.value || undefined,
      sortBy: 'usageCount',
      sortDirection: 'desc',
    })),
  })
  const { data: excludeTagData, pending: excludeTagPending } = useLazyFetch<PagedResult<TagListItemDto>>('/api/tags', {
    query: computed(() => ({
      page: 1,
      pageSize: 100,
      search: debouncedExcludeTagSearch.value || undefined,
      source: selectedTagSource.value || undefined,
      sortBy: 'usageCount',
      sortDirection: 'desc',
    })),
  })
  const { data: authorData, pending: authorPending } = useLazyFetch<PagedResult<AuthorListItemDto>>('/api/authors', {
    query: computed(() => ({
      page: 1,
      pageSize: 100,
      search: debouncedAuthorSearch.value || undefined,
      sortBy: 'illustrationCount',
      sortDirection: 'desc',
    })),
  })

  function mergeTagsIntoRegistry(items?: TagListItemDto[] | null) {
    if (!items?.length) return
    const next = { ...tagRegistry.value }
    let changed = false
    for (const tag of items) {
      const existing = next[tag.id]
      if (!existing || existing.name !== tag.name || existing.displayNamesJson !== tag.displayNamesJson) {
        next[tag.id] = tag
        changed = true
      }
    }
    if (changed) {
      tagRegistry.value = next
    }
  }

  function mergeAuthorsIntoRegistry(items?: AuthorListItemDto[] | null) {
    if (!items?.length) return
    const next = { ...authorRegistry.value }
    let changed = false
    for (const author of items) {
      const existing = next[author.id]
      if (!existing || existing.name !== author.name) {
        next[author.id] = author
        changed = true
      }
    }
    if (changed) {
      authorRegistry.value = next
    }
  }

  watch(() => includeTagData.value?.items, items => mergeTagsIntoRegistry(items), { immediate: true })
  watch(() => excludeTagData.value?.items, items => mergeTagsIntoRegistry(items), { immediate: true })
  watch(() => authorData.value?.items, items => mergeAuthorsIntoRegistry(items), { immediate: true })

  async function hydrateMissingTags(ids: string[]) {
    const missing = ids.filter(id => id && !tagRegistry.value[id] && !requestedTagIds.has(id))
    if (!missing.length) return
    missing.forEach(id => requestedTagIds.add(id))
    try {
      const res = await $fetch<PagedResult<TagListItemDto>>('/api/tags', {
        query: {
          ids: missing,
          page: 1,
          pageSize: Math.max(missing.length, 20),
        },
      })
      mergeTagsIntoRegistry(res?.items)
    } catch {
      missing.forEach(id => requestedTagIds.delete(id))
    }
  }

  async function hydrateMissingAuthors(ids: string[]) {
    const missing = ids.filter(id => id && !authorRegistry.value[id] && !requestedAuthorIds.has(id))
    if (!missing.length) return
    missing.forEach(id => requestedAuthorIds.add(id))
    try {
      const res = await $fetch<PagedResult<AuthorListItemDto>>('/api/authors', {
        query: {
          ids: missing,
          page: 1,
          pageSize: Math.max(missing.length, 20),
        },
      })
      mergeAuthorsIntoRegistry(res?.items)
    } catch {
      missing.forEach(id => requestedAuthorIds.delete(id))
    }
  }

  watch([selectedTags, excludedTags], ([inc, exc]) => {
    void hydrateMissingTags([...inc, ...exc])
  }, { immediate: true, deep: true })

  watch(selectedAuthors, (ids) => {
    void hydrateMissingAuthors(ids)
  }, { immediate: true, deep: true })

  const sourceOptions = computed(() => [
    { label: t('gallery.allLibraries'), value: allSourcesValue },
    ...((roots.value ?? []).map(root => ({
      label: root.name,
      value: root.name,
    }))),
  ])

  const categoryOptions = computed(() => [
    { label: t('gallery.allCategories'), value: allCategoriesValue },
    ...((categoriesData.value ?? []).map(category => ({
      label: category,
      value: category,
    }))),
  ])

  function toTagPickerOption(tag: TagListItemDto) {
    const displayName = formatTagDisplayName(tag, locale.value, prefs.value.tagDisplayFormat)
    return {
      value: tag.id,
      label: displayName,
      badge: tag.category || undefined,
      meta: typeof tag.usageCount === 'number' ? String(tag.usageCount) : undefined,
    }
  }

  const includeTagOptions = computed(() => (includeTagData.value?.items ?? []).map(toTagPickerOption))
  const excludeTagOptions = computed(() => (excludeTagData.value?.items ?? []).map(toTagPickerOption))

  const tagOptions = computed(() => {
    const seen = new Set<string>()
    const merged: Array<{ label: string; value: string }> = []
    for (const tag of includeTagData.value?.items ?? []) {
      seen.add(tag.id)
      const displayName = formatTagDisplayName(tag, locale.value, prefs.value.tagDisplayFormat)
      merged.push({
        label: tag.category ? `${displayName} · ${tag.category}` : displayName,
        value: tag.id,
      })
    }
    for (const tag of Object.values(tagRegistry.value)) {
      if (seen.has(tag.id)) continue
      const displayName = formatTagDisplayName(tag, locale.value, prefs.value.tagDisplayFormat)
      merged.push({
        label: tag.category ? `${displayName} · ${tag.category}` : displayName,
        value: tag.id,
      })
    }
    return merged
  })

  const authorPickerOptions = computed(() => (authorData.value?.items ?? []).map(author => ({
    value: author.id,
    label: author.name,
    meta: typeof author.illustrationCount === 'number' ? String(author.illustrationCount) : undefined,
  })))

  const authorOptions = computed(() => {
    const seen = new Set<string>()
    const merged: Array<{ label: string; value: string }> = []
    for (const author of authorData.value?.items ?? []) {
      seen.add(author.id)
      merged.push({ label: author.name, value: author.id })
    }
    for (const author of Object.values(authorRegistry.value)) {
      if (seen.has(author.id)) continue
      merged.push({ label: author.name, value: author.id })
    }
    return merged
  })

  const activeResolutionPreset = computed(() =>
    resolutionPresets.value.find(preset => preset.value === selectedResolution.value),
  )

  const activeFilterCount = computed(() =>
    [
      Boolean(search.value),
      selectedSource.value !== allSourcesValue,
      selectedCategory.value !== allCategoriesValue,
      selectedTags.value.length > 0,
      excludedTags.value.length > 0,
      selectedAuthors.value.length > 0,
      Boolean(selectedOrientation.value),
      Boolean(selectedResolution.value),
      Boolean(minWidth.value),
      Boolean(minHeight.value),
      selectedExtensions.value.length > 0,
      showFavorites.value,
      showUntagged.value,
      showNotAutoTagged.value,
      showUnattributed.value,
      showMultiFile.value,
      showMissing.value,
      showDuplicates.value,
      Boolean(selectedRating.value),
      Boolean(selectedPixivSyncStatus.value),
      Boolean(selectedTagSource.value),
    ].filter(Boolean).length,
  )

  const filterParams = computed<IllustrationQueryParams>(() => ({
    search: search.value || undefined,
    source: selectedSource.value !== allSourcesValue ? selectedSource.value : undefined,
    category: selectedCategory.value !== allCategoriesValue ? selectedCategory.value : undefined,
    isFavorite: showFavorites.value || undefined,
    tagIds: selectedTags.value.length ? selectedTags.value : undefined,
    tagMatchMode: selectedTags.value.length > 1 ? tagMatchMode.value : undefined,
    tagSource: selectedTagSource.value || undefined,
    excludeTagIds: excludedTags.value.length ? excludedTags.value : undefined,
    authorIds: selectedAuthors.value.length ? selectedAuthors.value : undefined,
    orientation: selectedOrientation.value || undefined,
    minLongEdge: activeResolutionPreset.value?.minLongEdge,
    maxLongEdge: activeResolutionPreset.value?.maxLongEdge,
    minWidth: minWidth.value || undefined,
    minHeight: minHeight.value || undefined,
    extensions: selectedExtensions.value.length ? selectedExtensions.value : undefined,
    untagged: showUntagged.value || undefined,
    autoTagged: showNotAutoTagged.value ? false : undefined,
    rating: selectedRating.value || undefined,
    excludeExplicit: prefs.value.hideExplicitByDefault && selectedRating.value !== 'explicit' ? true : undefined,
    pixivSyncStatus: selectedPixivSyncStatus.value || undefined,
    unattributed: showUnattributed.value || undefined,
    hasMultipleFiles: showMultiFile.value || undefined,
    hasMissingFiles: showMissing.value || undefined,
    hasDuplicates: showDuplicates.value || undefined,
  }))

  function resolveTagPickerOption(id: string) {
    const tag = tagRegistry.value[id]
    if (!tag) {
      return { value: id, label: id }
    }
    return toTagPickerOption(tag)
  }

  function resolveAuthorPickerOption(id: string) {
    const author = authorRegistry.value[id]
    if (!author) {
      return { value: id, label: id }
    }
    return {
      value: author.id,
      label: author.name,
      meta: typeof author.illustrationCount === 'number' ? String(author.illustrationCount) : undefined,
    }
  }

  function tagLabel(id: string) {
    const tag = tagRegistry.value[id]
    if (!tag) return id
    const displayName = formatTagDisplayName(tag, locale.value, prefs.value.tagDisplayFormat)
    return tag.category ? `${displayName} · ${tag.category}` : displayName
  }

  function authorLabel(id: string) {
    return authorRegistry.value[id]?.name || id
  }

  function orientationLabel(value: GalleryOrientation) {
    return orientationOptions.value.find(opt => opt.value === value)?.label || value
  }

  function resolutionLabel(value: GalleryResolutionPreset) {
    return resolutionPresets.value.find(preset => preset.value === value)?.label || value
  }

  function ratingLabel(value: GalleryRating) {
    return ratingOptions.value.find(opt => opt.value === value)?.label || value
  }

  function pixivSyncLabel(value: GalleryPixivSyncStatus) {
    return pixivSyncStatusOptions.value.find(opt => opt.value === value)?.label || value
  }

  function tagSourceLabel(value: GalleryTagSource) {
    return tagSourceOptions.value.find(opt => opt.value === value)?.label || value
  }

  function toggleTagSource(value: Exclude<GalleryTagSource, ''>) {
    selectedTagSource.value = selectedTagSource.value === value ? '' : value
  }

  function toggleRating(value: Exclude<GalleryRating, ''>) {
    selectedRating.value = selectedRating.value === value ? '' : value
  }

  function togglePixivSyncStatus(value: Exclude<GalleryPixivSyncStatus, ''>) {
    selectedPixivSyncStatus.value = selectedPixivSyncStatus.value === value ? '' : value
  }

  function toggleOrientation(value: Exclude<GalleryOrientation, ''>) {
    selectedOrientation.value = selectedOrientation.value === value ? '' : value
  }

  function toggleResolution(value: Exclude<GalleryResolutionPreset, ''>) {
    selectedResolution.value = selectedResolution.value === value ? '' : value
  }

  function toggleExtension(ext: string) {
    selectedExtensions.value = selectedExtensions.value.includes(ext)
      ? selectedExtensions.value.filter(item => item !== ext)
      : [...selectedExtensions.value, ext]
  }

  function addTagFilter(tagId: string, tagMeta?: { id?: string; name: string; category?: string; displayNamesJson?: string }) {
    if (tagMeta && !tagRegistry.value[tagId]) {
      tagRegistry.value = {
        ...tagRegistry.value,
        [tagId]: {
          id: tagId,
          name: tagMeta.name,
          category: tagMeta.category,
          displayNamesJson: tagMeta.displayNamesJson,
          usageCount: 0,
          aiUsageCount: 0,
          pixivUsageCount: 0,
          manualUsageCount: 0,
        },
      }
    }
    if (!selectedTags.value.includes(tagId)) {
      selectedTags.value = [...selectedTags.value, tagId]
    }
  }

  function removeTag(id: string) {
    selectedTags.value = selectedTags.value.filter(tagId => tagId !== id)
  }

  function removeExcludedTag(id: string) {
    excludedTags.value = excludedTags.value.filter(tagId => tagId !== id)
  }

  function removeAuthor(id: string) {
    selectedAuthors.value = selectedAuthors.value.filter(authorId => authorId !== id)
  }

  function clearFilters() {
    searchInput.value = ''
    search.value = ''
    selectedSource.value = allSourcesValue
    selectedCategory.value = allCategoriesValue
    selectedTags.value = []
    excludedTags.value = []
    tagMatchMode.value = 'all'
    selectedAuthors.value = []
    selectedOrientation.value = ''
    selectedResolution.value = ''
    minWidthInput.value = ''
    minHeightInput.value = ''
    minWidth.value = undefined
    minHeight.value = undefined
    selectedExtensions.value = []
    showFavorites.value = false
    showUntagged.value = false
    showNotAutoTagged.value = false
    showUnattributed.value = false
    showMultiFile.value = false
    showMissing.value = false
    showDuplicates.value = false
    selectedRating.value = ''
    selectedPixivSyncStatus.value = ''
    selectedTagSource.value = ''
  }

  function buildRouteQuery() {
    return {
      fromYear: String(cursorYear.value),
      fromMonth: String(cursorMonth.value),
      ...(search.value ? { search: search.value } : {}),
      ...(selectedSource.value !== allSourcesValue ? { source: selectedSource.value } : {}),
      ...(selectedCategory.value !== allCategoriesValue ? { category: selectedCategory.value } : {}),
      ...(selectedTags.value.length ? { tagIds: selectedTags.value } : {}),
      ...(selectedTags.value.length > 1 && tagMatchMode.value !== 'all' ? { tagMatchMode: tagMatchMode.value } : {}),
      ...(excludedTags.value.length ? { excludeTagIds: excludedTags.value } : {}),
      ...(selectedAuthors.value.length ? { authorIds: selectedAuthors.value } : {}),
      ...(selectedOrientation.value ? { orientation: selectedOrientation.value } : {}),
      ...(activeResolutionPreset.value?.minLongEdge ? { minLongEdge: String(activeResolutionPreset.value.minLongEdge) } : {}),
      ...(activeResolutionPreset.value?.maxLongEdge ? { maxLongEdge: String(activeResolutionPreset.value.maxLongEdge) } : {}),
      ...(minWidth.value ? { minWidth: String(minWidth.value) } : {}),
      ...(minHeight.value ? { minHeight: String(minHeight.value) } : {}),
      ...(selectedExtensions.value.length ? { extensions: selectedExtensions.value } : {}),
      ...(showFavorites.value ? { isFavorite: 'true' } : {}),
      ...(showUntagged.value ? { untagged: 'true' } : {}),
      ...(showNotAutoTagged.value ? { autoTagged: 'false' } : {}),
      ...(selectedRating.value ? { rating: selectedRating.value } : {}),
      ...(selectedPixivSyncStatus.value ? { pixivSyncStatus: selectedPixivSyncStatus.value } : {}),
      ...(selectedTagSource.value ? { tagSource: selectedTagSource.value } : {}),
      ...(showUnattributed.value ? { unattributed: 'true' } : {}),
      ...(showMultiFile.value ? { hasMultipleFiles: 'true' } : {}),
      ...(showMissing.value ? { hasMissingFiles: 'true' } : {}),
      ...(showDuplicates.value ? { hasDuplicates: 'true' } : {}),
      ...(viewMode.value !== prefs.value.defaultGalleryView ? { view: viewMode.value } : {}),
      ...(density.value !== prefs.value.defaultGalleryDensity ? { density: density.value } : {}),
      ...(cleanMode.value !== prefs.value.defaultCleanMode ? { clean: String(cleanMode.value) } : {}),
    }
  }

  async function replaceRouteQuery() {
    const nextQuery = buildRouteQuery()
    if (normalizeQuery(route.query) === normalizeQuery(nextQuery)) return
    isReplacingRoute = true
    try {
      await router.replace({ query: nextQuery })
      await nextTick()
    } finally {
      isReplacingRoute = false
    }
  }

  function scheduleRouteReplace() {
    if (isApplyingRouteQuery) return
    if (routeReplaceTimer) clearTimeout(routeReplaceTimer)
    routeReplaceTimer = setTimeout(() => {
      void replaceRouteQuery()
    }, 160)
  }

  function applyRouteQuery() {
    isApplyingRouteQuery = true
    const previousMonthKey = `${cursorYear.value}-${String(cursorMonth.value).padStart(2, '0')}`

    cursor.value = new Date(
      readQueryNumber(route.query.fromYear, now.getFullYear()),
      readQueryNumber(route.query.fromMonth, now.getMonth() + 1, 1) - 1,
      1,
    )
    search.value = readQueryString(route.query.search)
    searchInput.value = search.value
    selectedSource.value = readQueryString(route.query.source, allSourcesValue)
    selectedCategory.value = readQueryString(route.query.category, allCategoriesValue)
    selectedTags.value = readQueryArray(route.query.tagIds)
    excludedTags.value = readQueryArray(route.query.excludeTagIds)
    const nextTagMatchMode = readQueryString(route.query.tagMatchMode, 'all')
    tagMatchMode.value = nextTagMatchMode === 'any' ? 'any' : 'all'
    selectedAuthors.value = readQueryArray(route.query.authorIds)

    const nextOrientation = readQueryString(route.query.orientation, '') as GalleryOrientation
    selectedOrientation.value = validOrientations.has(nextOrientation) ? nextOrientation : ''

    const minLongEdgeQuery = readQueryNumber(route.query.minLongEdge, 0, 1)
    const maxLongEdgeQuery = readQueryNumber(route.query.maxLongEdge, 0, 1)
    if (minLongEdgeQuery >= 3840) selectedResolution.value = '4k'
    else if (minLongEdgeQuery >= 2560) selectedResolution.value = '2k'
    else if (minLongEdgeQuery >= 1920) selectedResolution.value = 'hd'
    else if (maxLongEdgeQuery > 0 && maxLongEdgeQuery <= 1200) selectedResolution.value = 'low'
    else selectedResolution.value = ''

    const parsedMinWidth = readQueryNumber(route.query.minWidth, 0, 1)
    minWidth.value = parsedMinWidth > 0 ? parsedMinWidth : undefined
    minWidthInput.value = minWidth.value ? String(minWidth.value) : ''

    const parsedMinHeight = readQueryNumber(route.query.minHeight, 0, 1)
    minHeight.value = parsedMinHeight > 0 ? parsedMinHeight : undefined
    minHeightInput.value = minHeight.value ? String(minHeight.value) : ''

    selectedExtensions.value = readQueryArray(route.query.extensions)
    showFavorites.value = readQueryBoolean(route.query.isFavorite)
    showUntagged.value = readQueryBoolean(route.query.untagged)
    showNotAutoTagged.value = readQueryString(route.query.autoTagged) === 'false'
    const nextRating = readQueryString(route.query.rating, '') as GalleryRating
    selectedRating.value = validRatings.has(nextRating) ? nextRating : ''
    const nextPixivStatus = readQueryString(route.query.pixivSyncStatus, '') as GalleryPixivSyncStatus
    selectedPixivSyncStatus.value = validPixivStatuses.has(nextPixivStatus) ? nextPixivStatus : ''
    const nextTagSource = readQueryString(route.query.tagSource, '') as GalleryTagSource
    selectedTagSource.value = validTagSources.has(nextTagSource) ? nextTagSource : ''
    showUnattributed.value = readQueryBoolean(route.query.unattributed)
    showMultiFile.value = readQueryBoolean(route.query.hasMultipleFiles)
    showMissing.value = readQueryBoolean(route.query.hasMissingFiles)
    showDuplicates.value = readQueryBoolean(route.query.hasDuplicates)

    const nextView = readQueryString(route.query.view, prefs.value.defaultGalleryView) as GalleryViewMode
    viewMode.value = validViewModes.has(nextView) ? nextView : prefs.value.defaultGalleryView

    const nextDensity = readQueryString(route.query.density, prefs.value.defaultGalleryDensity) as GalleryDensity
    density.value = validDensity.has(nextDensity) ? nextDensity : prefs.value.defaultGalleryDensity
    cleanMode.value = route.query.clean !== undefined ? readQueryBoolean(route.query.clean) : prefs.value.defaultCleanMode

    const nextMonthKey = `${cursorYear.value}-${String(cursorMonth.value).padStart(2, '0')}`
    if (!isReplacingRoute && previousMonthKey !== nextMonthKey) {
      options.onCursorResetNeeded({ year: cursorYear.value, month: cursorMonth.value })
    }

    void nextTick(() => {
      isApplyingRouteQuery = false
    })
  }

  watch(() => route.query, applyRouteQuery, { immediate: true })

  watchDebounced(searchInput, (value) => {
    if (isApplyingRouteQuery) return
    search.value = value.trim()
  }, { debounce: 300 })

  watchDebounced(includeTagSearch, (value) => {
    debouncedIncludeTagSearch.value = value.trim()
  }, { debounce: 250 })

  watchDebounced(excludeTagSearch, (value) => {
    debouncedExcludeTagSearch.value = value.trim()
  }, { debounce: 250 })

  watchDebounced(authorSearch, (value) => {
    debouncedAuthorSearch.value = value.trim()
  }, { debounce: 250 })

  watchDebounced([minWidthInput, minHeightInput], ([w, h]) => {
    if (isApplyingRouteQuery) return
    const parsedW = Number(w)
    const parsedH = Number(h)
    minWidth.value = Number.isFinite(parsedW) && parsedW > 0 ? Math.floor(parsedW) : undefined
    minHeight.value = Number.isFinite(parsedH) && parsedH > 0 ? Math.floor(parsedH) : undefined
  }, { debounce: 350 })

  watch([
    search,
    selectedSource,
    selectedCategory,
    selectedTags,
    excludedTags,
    tagMatchMode,
    selectedAuthors,
    selectedOrientation,
    selectedResolution,
    minWidth,
    minHeight,
    selectedExtensions,
    showFavorites,
    showUntagged,
    showNotAutoTagged,
    showUnattributed,
    showMultiFile,
    showMissing,
    showDuplicates,
    selectedRating,
    selectedPixivSyncStatus,
    selectedTagSource,
  ], () => {
    if (isApplyingRouteQuery) return
    options.onFilterChanged()
    void replaceRouteQuery()
  }, { deep: true })

  watch([viewMode, density, cleanMode], () => {
    if (isApplyingRouteQuery) return
    void replaceRouteQuery()
  })

  watch(() => prefs.value.hideExplicitByDefault, () => {
    if (isApplyingRouteQuery) return
    options.onFilterChanged()
  })

  onBeforeUnmount(() => {
    if (routeReplaceTimer) clearTimeout(routeReplaceTimer)
  })

  return {
    allSourcesValue,
    allCategoriesValue,
    extensionOptions,
    cursor,
    cursorYear,
    cursorMonth,
    routeHasCursor,
    viewMode,
    density,
    cleanMode,
    searchInput,
    search,
    selectedSource,
    selectedCategory,
    selectedTags,
    excludedTags,
    tagMatchMode,
    selectedAuthors,
    selectedOrientation,
    selectedResolution,
    minWidthInput,
    minHeightInput,
    minWidth,
    minHeight,
    selectedExtensions,
    showFavorites,
    showUntagged,
    showNotAutoTagged,
    showUnattributed,
    showMultiFile,
    showMissing,
    showDuplicates,
    selectedRating,
    selectedPixivSyncStatus,
    selectedTagSource,
    includeTagSearch,
    excludeTagSearch,
    authorSearch,
    includeTagPending,
    excludeTagPending,
    authorPending,
    orientationOptions,
    resolutionPresets,
    ratingOptions,
    pixivSyncStatusOptions,
    tagSourceOptions,
    sourceOptions,
    categoryOptions,
    includeTagOptions,
    excludeTagOptions,
    authorPickerOptions,
    tagOptions,
    authorOptions,
    resolveTagPickerOption,
    resolveAuthorPickerOption,
    activeFilterCount,
    filterParams,
    tagLabel,
    authorLabel,
    orientationLabel,
    resolutionLabel,
    ratingLabel,
    pixivSyncLabel,
    tagSourceLabel,
    toggleOrientation,
    toggleResolution,
    toggleRating,
    togglePixivSyncStatus,
    toggleTagSource,
    toggleExtension,
    addTagFilter,
    removeTag,
    removeExcludedTag,
    removeAuthor,
    clearFilters,
    scheduleRouteReplace,
  }
}
