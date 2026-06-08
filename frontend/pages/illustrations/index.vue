<template>
  <div class="workbench-page">
    <PageHeader
      title="Illustrations"
      eyebrow="Library workbench"
      description="Browse, triage, and organize the archive without leaving the image grid."
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${(data?.totalItems ?? 0).toLocaleString()} results`" />
        <UBadge v-if="selectedIds.length" variant="soft" color="primary" :label="`${selectedIds.length} selected`" />
        <UBadge v-if="activeFilterCount" variant="soft" color="neutral" :label="`${activeFilterCount} filters`" />
      </template>
      <template #actions>
        <UButton to="/import" label="Import" icon="i-heroicons-arrow-up-tray" color="neutral" variant="outline" />
        <UButton to="/duplicates" label="Review duplicates" icon="i-heroicons-document-duplicate" color="neutral" variant="outline" />
      </template>
    </PageHeader>

    <section class="flat-panel-strong p-3">
      <div class="flex flex-col gap-3 xl:flex-row xl:items-center">
        <div class="grid flex-1 gap-2 md:grid-cols-[minmax(16rem,1.3fr)_minmax(10rem,0.8fr)_minmax(10rem,0.8fr)]">
          <UInput
            v-model="search"
            placeholder="Search title or description"
            icon="i-heroicons-magnifying-glass"
          />
          <USelectMenu
            v-model="selectedTags"
            v-model:search-term="tagSearch"
            :items="tagOptions"
            value-key="value"
            multiple
            :search-input="{ placeholder: 'Search tags...' }"
            placeholder="Tags"
          />
          <USelectMenu
            v-model="selectedAuthors"
            v-model:search-term="authorSearch"
            :items="authorOptions"
            value-key="value"
            multiple
            :search-input="{ placeholder: 'Search authors...' }"
            placeholder="Authors"
          />
        </div>

        <div class="flex flex-wrap items-center gap-2">
          <button type="button" class="filter-toggle" :class="{ 'filter-toggle-on': showFavorites }" @click="showFavorites = !showFavorites">
            <UIcon name="i-heroicons-star" class="h-4 w-4" /> Favorites
          </button>
          <button type="button" class="filter-toggle" :class="{ 'filter-toggle-on': showMissing }" @click="showMissing = !showMissing">
            <UIcon name="i-heroicons-exclamation-triangle" class="h-4 w-4" /> Missing
          </button>
          <button type="button" class="filter-toggle" :class="{ 'filter-toggle-on': showDuplicates }" @click="showDuplicates = !showDuplicates">
            <UIcon name="i-heroicons-document-duplicate" class="h-4 w-4" /> Dupes
          </button>
        </div>
      </div>

      <div class="mt-3 flex flex-col gap-3 xl:flex-row xl:items-center xl:justify-between">
        <div v-if="activeFilterCount" class="flex flex-wrap items-center gap-1.5">
          <span class="flat-kicker mr-1">Active</span>
          <button v-if="search" type="button" class="filter-chip" @click="search = ''">
            "{{ search }}" <span class="filter-chip-x">x</span>
          </button>
          <button v-for="tagId in selectedTags" :key="tagId" type="button" class="filter-chip" @click="removeTag(tagId)">
            {{ tagLabel(tagId) }} <span class="filter-chip-x">x</span>
          </button>
          <button v-for="authorId in selectedAuthors" :key="authorId" type="button" class="filter-chip" @click="removeAuthor(authorId)">
            {{ authorLabel(authorId) }} <span class="filter-chip-x">x</span>
          </button>
          <button v-if="showFavorites" type="button" class="filter-chip" @click="showFavorites = false">Favorites <span class="filter-chip-x">x</span></button>
          <button v-if="showMissing" type="button" class="filter-chip" @click="showMissing = false">Missing <span class="filter-chip-x">x</span></button>
          <button v-if="showDuplicates" type="button" class="filter-chip" @click="showDuplicates = false">Duplicates <span class="filter-chip-x">x</span></button>
          <button type="button" class="text-[12px] underline" style="color: var(--app-muted);" @click="clearFilters">Clear all</button>
        </div>
        <div v-else class="text-[12px]" style="color: var(--app-muted);">
          Tip: combine tags, authors, favorites, missing files, and duplicates.
        </div>

        <div class="flex flex-wrap items-center gap-2">
          <USelect v-model="sortBy" :items="sortOptions" class="w-40" />
          <UButton
            :icon="sortDir === 'asc' ? 'i-heroicons-arrow-up' : 'i-heroicons-arrow-down'"
            color="neutral"
            variant="outline"
            aria-label="Toggle sort direction"
            @click="sortDir = sortDir === 'asc' ? 'desc' : 'asc'"
          />
          <div class="flex rounded-md border bg-white p-0.5" style="border-color: var(--app-border);">
            <button
              v-for="mode in viewModes"
              :key="mode.value"
              type="button"
              class="flex h-8 w-8 items-center justify-center rounded"
              :class="viewMode === mode.value ? 'bg-neutral-950 text-white' : 'text-neutral-500 hover:bg-neutral-100'"
              :aria-label="mode.label"
              @click="viewMode = mode.value"
            >
              <UIcon :name="mode.icon" class="h-4 w-4" />
            </button>
          </div>
        </div>
      </div>
    </section>

    <section
      v-if="selectedIds.length"
      class="flat-panel-strong sticky top-2 z-20 p-3 shadow-sm"
    >
      <div class="flex flex-col gap-3 xl:flex-row xl:items-center xl:justify-between">
        <div class="flex flex-wrap items-center gap-2">
          <UBadge color="primary" variant="solid" :label="`${selectedIds.length} selected`" />
          <UButton label="Select page" color="neutral" variant="outline" icon="i-heroicons-check-circle" @click="selectCurrentPage" />
          <UButton label="Clear" color="neutral" variant="ghost" @click="selectedIds = []" />
        </div>

        <div class="flex flex-wrap items-center gap-2">
          <USelectMenu
            v-model="bulkTagIds"
            :items="tagOptions"
            value-key="value"
            multiple
            :search-input="{ placeholder: 'Search tags...' }"
            placeholder="Bulk tags"
            class="w-40"
          />
          <UButton label="Add tags" color="neutral" variant="outline" :disabled="!bulkTagIds.length || bulkBusy" @click="runBulk('add-tags')" />
          <USelectMenu
            v-model="bulkAuthorIds"
            :items="authorOptions"
            value-key="value"
            multiple
            :search-input="{ placeholder: 'Search authors...' }"
            placeholder="Bulk authors"
            class="w-44"
          />
          <UButton label="Add authors" color="neutral" variant="outline" :disabled="!bulkAuthorIds.length || bulkBusy" @click="runBulk('add-authors')" />
          <UButton icon="i-heroicons-star" label="Favorite" color="neutral" variant="outline" :loading="bulkBusy" @click="runBulk('favorite')" />
          <UButton icon="i-heroicons-trash" label="Trash" color="error" variant="outline" :loading="bulkBusy" @click="runBulk('trash')" />
        </div>
      </div>
    </section>

    <Panel :title="resultTitle" eyebrow="Results">
      <div v-if="pending">
        <div v-if="viewMode !== 'table'" :class="gridClass">
          <USkeleton v-for="n in 16" :key="n" class="aspect-[4/5] rounded-lg" />
        </div>
        <div v-else class="space-y-2">
          <USkeleton v-for="n in 10" :key="n" class="h-14 rounded-lg" />
        </div>
      </div>

      <EmptyState
        v-else-if="!items.length"
        icon="i-heroicons-photo"
        title="No illustrations found"
        description="Adjust filters, review storage, or import more files into the archive."
      >
        <template #actions>
          <UButton to="/import" label="Go to import" color="primary" />
        </template>
      </EmptyState>

      <div v-else-if="viewMode !== 'table'" :class="gridClass">
        <IllustrationCard
          v-for="item in items"
          :key="item.id"
          :illustration="item"
          selectable
          :compact="viewMode === 'compact'"
          :selected="selectedSet.has(item.id)"
          @select="openQuickView"
          @toggle-select="toggleSelected(item.id)"
          @toggle-favorite="toggleFavorite(item)"
        />
      </div>

      <UTable
        v-else
        :data="tableRows"
        :columns="tableCols"
        :ui="{ root: 'overflow-x-auto', th: 'text-xs', td: 'align-middle' }"
      >
        <template #selected-cell="{ row }">
          <UCheckbox :model-value="selectedSet.has(row.original.id)" @update:model-value="toggleSelected(row.original.id)" />
        </template>
        <template #title-cell="{ row }">
          <button type="button" class="flex items-center gap-3 text-left" @click="openQuickView(row.original)">
            <span class="image-tile h-12 w-12 shrink-0 overflow-hidden rounded border" style="border-color: var(--app-border);">
              <img v-if="row.original.mainFile" :src="`/api/images/${row.original.mainFile.id}/thumbnail`" :alt="row.original.title || ''" class="h-full w-full object-cover" loading="lazy">
            </span>
            <span class="min-w-0">
              <span class="block truncate text-sm font-semibold" style="color: var(--app-ink);">{{ row.original.title || row.original.mainFile?.fileName || '(untitled)' }}</span>
              <span class="block truncate font-mono text-[11px]" style="color: var(--app-muted);">{{ row.original.mainFile?.filePath || 'No file' }}</span>
            </span>
          </button>
        </template>
        <template #favorite-cell="{ row }">
          <UButton
            :icon="row.original.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'"
            :color="row.original.isFavorite ? 'warning' : 'neutral'"
            variant="ghost"
            aria-label="Toggle favorite"
            @click="toggleFavorite(row.original)"
          />
        </template>
        <template #tags-cell="{ row }">
          <div class="flex flex-wrap gap-1">
            <UBadge v-for="tag in row.original.tags.slice(0, 3)" :key="tag.id" :label="tag.name" size="xs" color="neutral" variant="soft" />
            <UBadge v-if="row.original.tags.length > 3" :label="`+${row.original.tags.length - 3}`" size="xs" color="neutral" variant="soft" />
          </div>
        </template>
      </UTable>

      <div v-if="data && data.totalPages > 1" class="mt-5 flex flex-col gap-2 md:flex-row md:items-center md:justify-between">
        <p class="text-[12px]" style="color: var(--app-muted);">
          Page {{ data.page }} of {{ data.totalPages }} · {{ data.totalItems.toLocaleString() }} items
        </p>
        <UPagination v-model:page="page" :total="data.totalItems" :items-per-page="pageSize" show-edges />
      </div>
    </Panel>

    <QuickView
      v-model:open="quickViewOpen"
      :items="items"
      :current-index="quickViewIndex"
      @navigate="quickViewIndex = $event"
      @toggle-favorite="handleQuickViewFavorite"
      @trash="trashOne"
    />
  </div>
</template>

<script setup lang="ts">
import type { IllustrationListItemDto, IllustrationQueryParams, TagListItemDto, AuthorListItemDto, BulkIllustrationRequest, BulkIllustrationResult } from '~/types/api'
import { formatDate, formatFileSize } from '~/utils/format'
import { normalizeQuery, readQueryArray, readQueryBoolean, readQueryNumber, readQueryString } from '~/utils/query'

type ViewMode = 'grid' | 'compact' | 'table'
type BulkAction = 'favorite' | 'unfavorite' | 'add-tags' | 'remove-tags' | 'add-authors' | 'remove-authors' | 'trash' | 'restore'

const { viewMode } = storeToRefs(useAppStore())
const route = useRoute()
const router = useRouter()
const toast = useToast()
const { put, post, del } = useApi()

const pageSize = 40
const defaultSortBy = 'createdAt'
const defaultSortDir = 'desc'
const validSortKeys = new Set(['createdAt', 'updatedAt', 'title', 'isFavorite'])
const validViewModes = new Set<ViewMode>(['grid', 'compact', 'table'])

const page = ref(1)
const sortBy = ref(defaultSortBy)
const sortDir = ref<'asc' | 'desc'>(defaultSortDir)
const search = ref('')
const selectedTags = ref<string[]>([])
const selectedAuthors = ref<string[]>([])
const showFavorites = ref(false)
const showMissing = ref(false)
const showDuplicates = ref(false)
const tagSearch = ref('')
const authorSearch = ref('')
const selectedIds = ref<string[]>([])
const bulkTagIds = ref<string[]>([])
const bulkAuthorIds = ref<string[]>([])
const bulkBusy = ref(false)
const quickViewOpen = ref(false)
const quickViewIndex = ref(0)
let isApplyingRouteQuery = false

const { data: tagData } = useLazyFetch<{ items: TagListItemDto[] }>('/api/tags', {
  query: computed(() => ({ page: 1, pageSize: 80, search: tagSearch.value || undefined })),
})

const { data: authorData } = useLazyFetch<{ items: AuthorListItemDto[] }>('/api/authors', {
  query: computed(() => ({ page: 1, pageSize: 80, search: authorSearch.value || undefined })),
})

const tagOptions = computed(() => (tagData.value?.items ?? []).map(tag => ({
  label: tag.category ? `${tag.name} · ${tag.category}` : tag.name,
  value: tag.id,
})))

const authorOptions = computed(() => (authorData.value?.items ?? []).map(author => ({
  label: author.name,
  value: author.id,
})))

const activeFilterCount = computed(() =>
  [
    Boolean(search.value),
    selectedTags.value.length > 0,
    selectedAuthors.value.length > 0,
    showFavorites.value,
    showMissing.value,
    showDuplicates.value,
  ].filter(Boolean).length,
)

const queryParams = computed<IllustrationQueryParams>(() => ({
  page: page.value,
  pageSize,
  sortBy: sortBy.value,
  sortDirection: sortDir.value,
  search: search.value || undefined,
  isFavorite: showFavorites.value || undefined,
  tagIds: selectedTags.value.length ? selectedTags.value : undefined,
  authorIds: selectedAuthors.value.length ? selectedAuthors.value : undefined,
  hasMissingFiles: showMissing.value || undefined,
  hasDuplicates: showDuplicates.value || undefined,
}))

const { data, pending, refresh } = useLazyFetch<{ items: IllustrationListItemDto[]; totalItems: number; totalPages: number; page: number }>(
  '/api/illustrations',
  {
    query: queryParams,
    watch: [queryParams],
  },
)

const items = computed(() => data.value?.items ?? [])
const selectedSet = computed(() => new Set(selectedIds.value))
const resultTitle = computed(() => viewMode.value === 'table' ? 'Table' : viewMode.value === 'compact' ? 'Compact grid' : 'Image grid')
const gridClass = computed(() => viewMode.value === 'compact'
  ? 'grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-5 2xl:grid-cols-7'
  : 'grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-5')

const viewModes = [
  { value: 'grid' as const, label: 'Image grid', icon: 'i-heroicons-squares-2x2' },
  { value: 'compact' as const, label: 'Compact grid', icon: 'i-heroicons-view-columns' },
  { value: 'table' as const, label: 'Table', icon: 'i-heroicons-list-bullet' },
]

const sortOptions = [
  { label: 'Created', value: 'createdAt' },
  { label: 'Updated', value: 'updatedAt' },
  { label: 'Title', value: 'title' },
  { label: 'Favorites', value: 'isFavorite' },
]

function tagLabel(id: string) {
  return tagOptions.value.find(t => t.value === id)?.label || id
}

function authorLabel(id: string) {
  return authorOptions.value.find(a => a.value === id)?.label || id
}

function removeTag(id: string) {
  selectedTags.value = selectedTags.value.filter(t => t !== id)
}

function removeAuthor(id: string) {
  selectedAuthors.value = selectedAuthors.value.filter(a => a !== id)
}

function clearFilters() {
  search.value = ''
  selectedTags.value = []
  selectedAuthors.value = []
  showFavorites.value = false
  showMissing.value = false
  showDuplicates.value = false
  page.value = 1
}

function toggleSelected(id: string) {
  selectedIds.value = selectedSet.value.has(id)
    ? selectedIds.value.filter(item => item !== id)
    : [...selectedIds.value, id]
}

function selectCurrentPage() {
  selectedIds.value = Array.from(new Set([...selectedIds.value, ...items.value.map(item => item.id)]))
}

function openQuickView(item: IllustrationListItemDto) {
  const idx = items.value.findIndex(i => i.id === item.id)
  quickViewIndex.value = idx >= 0 ? idx : 0
  quickViewOpen.value = true
}

async function toggleFavorite(item: IllustrationListItemDto) {
  await put(`/api/illustrations/${item.id}`, { isFavorite: !item.isFavorite })
  item.isFavorite = !item.isFavorite
  refresh()
}

async function handleQuickViewFavorite(item: IllustrationListItemDto) {
  await toggleFavorite(item)
}

async function trashOne(item: IllustrationListItemDto) {
  await del(`/api/illustrations/${item.id}`)
  toast.add({ title: 'Moved to trash', color: 'success' })
  quickViewOpen.value = false
  selectedIds.value = selectedIds.value.filter(id => id !== item.id)
  refresh()
}

async function runBulk(action: BulkAction) {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    const body: BulkIllustrationRequest = {
      illustrationIds: selectedIds.value,
      action,
      tagIds: action.includes('tags') ? bulkTagIds.value : undefined,
      authorIds: action.includes('authors') ? bulkAuthorIds.value : undefined,
    }
    const result = await post<BulkIllustrationResult>('/api/illustrations/bulk', body)
    toast.add({ title: 'Bulk update complete', description: `${result.affected} of ${result.requested} records changed`, color: 'success' })
    selectedIds.value = []
    bulkTagIds.value = []
    bulkAuthorIds.value = []
    refresh()
  } finally {
    bulkBusy.value = false
  }
}

function applyRouteQuery() {
  isApplyingRouteQuery = true
  page.value = readQueryNumber(route.query.page, 1, 1)

  const nextSortBy = readQueryString(route.query.sortBy, defaultSortBy)
  sortBy.value = validSortKeys.has(nextSortBy) ? nextSortBy : defaultSortBy

  const nextSortDir = readQueryString(route.query.sortDirection, defaultSortDir)
  sortDir.value = nextSortDir === 'asc' ? 'asc' : 'desc'

  search.value = readQueryString(route.query.search)
  selectedTags.value = readQueryArray(route.query.tagIds)
  selectedAuthors.value = readQueryArray(route.query.authorIds)
  showFavorites.value = readQueryBoolean(route.query.isFavorite)
  showMissing.value = readQueryBoolean(route.query.hasMissingFiles)
  showDuplicates.value = readQueryBoolean(route.query.hasDuplicates)

  const nextViewMode = readQueryString(route.query.view, 'grid') as ViewMode
  viewMode.value = validViewModes.has(nextViewMode) ? nextViewMode : 'grid'
  void nextTick(() => { isApplyingRouteQuery = false })
}

function buildRouteQuery() {
  return {
    ...(page.value > 1 ? { page: String(page.value) } : {}),
    ...(search.value ? { search: search.value } : {}),
    ...(selectedTags.value.length ? { tagIds: selectedTags.value } : {}),
    ...(selectedAuthors.value.length ? { authorIds: selectedAuthors.value } : {}),
    ...(showFavorites.value ? { isFavorite: 'true' } : {}),
    ...(showMissing.value ? { hasMissingFiles: 'true' } : {}),
    ...(showDuplicates.value ? { hasDuplicates: 'true' } : {}),
    ...(sortBy.value !== defaultSortBy ? { sortBy: sortBy.value } : {}),
    ...(sortDir.value !== defaultSortDir ? { sortDirection: sortDir.value } : {}),
    ...(viewMode.value !== 'grid' ? { view: viewMode.value } : {}),
  }
}

watch(() => route.query, applyRouteQuery, { immediate: true })

watch([search, selectedTags, selectedAuthors, showFavorites, showMissing, showDuplicates, sortBy, sortDir], () => {
  if (isApplyingRouteQuery) return
  page.value = 1
}, { deep: true })

watch([search, selectedTags, selectedAuthors, showFavorites, showMissing, showDuplicates, sortBy, sortDir, page, viewMode], () => {
  if (isApplyingRouteQuery) return
  const nextQuery = buildRouteQuery()
  if (normalizeQuery(route.query) === normalizeQuery(nextQuery)) return
  router.replace({ query: nextQuery })
}, { deep: true })

watch(items, () => {
  const currentIds = new Set(items.value.map(item => item.id))
  selectedIds.value = selectedIds.value.filter(id => currentIds.has(id))
})

const tableCols = [
  { accessorKey: 'selected', header: '', cell: 'selected-cell' },
  { accessorKey: 'title', header: 'Illustration', cell: 'title-cell' },
  { accessorKey: 'favorite', header: '', cell: 'favorite-cell' },
  { accessorKey: 'createdAtLabel', header: 'Created' },
  { accessorKey: 'authorsLabel', header: 'Authors' },
  { accessorKey: 'fileLabel', header: 'File' },
  { accessorKey: 'tags', header: 'Tags', cell: 'tags-cell' },
]

const tableRows = computed(() => items.value.map(item => ({
  ...item,
  createdAtLabel: formatDate(item.createdAt),
  authorsLabel: item.authors.map(author => author.name).join(', ') || '-',
  fileLabel: item.mainFile ? `${formatFileSize(item.mainFile.fileSizeBytes)} · ${item.mainFile.fileExtension}` : '-',
})))
</script>
